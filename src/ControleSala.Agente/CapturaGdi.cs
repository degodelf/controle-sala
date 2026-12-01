using System.Diagnostics;
using System.Runtime.InteropServices;
using FFmpeg.AutoGen;
using ControleSala.Comum;

namespace ControleSala.Agente;

/// <summary>
/// Plano B da captura, para PCs antigos cuja placa de vídeo não deixa usar a <see cref="CapturaDxgi"/> (o Windows responde
/// "não suportado"): copia a tela pelo jeito mais simples do Windows (GDI) e converte no processador. É mais pesado, então
/// olha a tela no máximo 10 vezes por segundo e só avisa que há imagem nova quando a tela mudou de verdade.
/// </summary>
sealed unsafe partial class CapturaGdi : Captura
{
    const int IntervaloMs = 100; // 10 quadros por segundo no máximo
    const uint Copiar = 0x00CC0020; // SRCCOPY

    readonly nint _dcTela, _dcMemoria, _bitmap, _bitmapAntigo;
    readonly byte[] _anterior;
    long _proxima;

    /// <summary>A imagem da tela (BGRA, de cima para baixo).</summary>
    internal byte* Bits { get; }
    internal int LarguraTela { get; }
    internal int AlturaTela { get; }

    public override int Largura { get; }
    public override int Altura { get; }
    public override string Adaptador { get; }

    public CapturaGdi()
    {
        // Sem isto, com o zoom do Windows em 125%, a tela viria menor (o Windows "finge" outro tamanho para o programa).
        SetThreadDpiAwarenessContext(-4); // DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2
        LarguraTela = GetSystemMetrics(0);
        AlturaTela = GetSystemMetrics(1);
        if (LarguraTela < 2 || AlturaTela < 2) throw new InvalidOperationException("Não foi possível saber o tamanho da tela.");
        Largura = LarguraTela & ~1;
        Altura = AlturaTela & ~1;
        Adaptador = $"{PlacaDeVideo() ?? "placa de vídeo"} (captura simples)";

        _dcTela = GetDC(0);
        _dcMemoria = CreateCompatibleDC(_dcTela);
        var info = new InfoBitmap
        {
            Tamanho = (uint)sizeof(InfoBitmap),
            Largura = LarguraTela,
            Altura = -AlturaTela, // negativo = linhas de cima para baixo (como o FFmpeg espera)
            Planos = 1,
            Bits = 32,
        };
        _bitmap = CreateDIBSection(_dcTela, ref info, 0, out nint bits, 0, 0);
        if (_bitmap == 0 || bits == 0)
        {
            Liberar();
            throw new InvalidOperationException("Não foi possível preparar a captura simples da tela.");
        }
        Bits = (byte*)bits;
        _bitmapAntigo = SelectObject(_dcMemoria, _bitmap);
        _anterior = new byte[LarguraTela * AlturaTela * 4];
    }

    public override bool Capturar(int timeoutMs)
    {
        long agora = Stopwatch.GetTimestamp();
        long faltaMs = (_proxima - agora) * 1000 / Stopwatch.Frequency;
        if (faltaMs > 0)
        {
            if (faltaMs > timeoutMs)
            {
                if (timeoutMs > 0) Thread.Sleep(timeoutMs);
                return false;
            }
            Thread.Sleep((int)faltaMs);
        }
        _proxima = Stopwatch.GetTimestamp() + Stopwatch.Frequency * IntervaloMs / 1000;

        // Mudou a resolução (ou o monitor): recomeça, como na captura rápida.
        if (GetSystemMetrics(0) != LarguraTela || GetSystemMetrics(1) != AlturaTela)
            throw new AcessoPerdidoException();
        // Falha ao copiar = a tela de bloqueio ou o UAC está na frente: recomeça daqui a pouco.
        if (!BitBlt(_dcMemoria, 0, 0, LarguraTela, AlturaTela, _dcTela, 0, 0, Copiar))
            throw new AcessoPerdidoException();
        GdiFlush();

        var atual = new ReadOnlySpan<byte>(Bits, _anterior.Length);
        if (TemImagem && atual.SequenceEqual(_anterior)) return false;
        atual.CopyTo(_anterior);
        TemImagem = true;
        MomentoCaptura = Stopwatch.GetTimestamp();
        return true;
    }

    public override SaidaVideo CriarSaida(int largura, int altura, bool qualidade) => new SaidaGdi(this, largura, altura, qualidade);

    public override void Dispose() => Liberar();

    void Liberar()
    {
        if (_bitmapAntigo != 0) SelectObject(_dcMemoria, _bitmapAntigo);
        if (_bitmap != 0) DeleteObject(_bitmap);
        if (_dcMemoria != 0) DeleteDC(_dcMemoria);
        if (_dcTela != 0) ReleaseDC(0, _dcTela);
    }

    /// <summary>Nome da placa de vídeo principal, para o log (ex.: "Intel(R) HD Graphics").</summary>
    internal static string? PlacaDeVideo() => PlacasDeVideo().FirstOrDefault(p => p.Principal).Nome;

    /// <summary>As placas de vídeo que o Windows conhece (nome e se é a do monitor principal).</summary>
    internal static List<(string Nome, bool Principal, bool Ativa)> PlacasDeVideo()
    {
        var lista = new List<(string, bool, bool)>();
        for (uint i = 0; i < 16; i++)
        {
            var d = new DispositivoTela { Tamanho = (uint)Marshal.SizeOf<DispositivoTela>() };
            if (!EnumDisplayDevicesW(null, i, ref d, 0)) break;
            const uint Ligada = 0x1, Principal = 0x4;
            if (lista.Any(x => x.Item1 == d.Descricao)) continue;
            lista.Add((d.Descricao, (d.Estado & Principal) != 0, (d.Estado & Ligada) != 0));
        }
        return lista;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct InfoBitmap
    {
        public uint Tamanho;
        public int Largura, Altura;
        public ushort Planos, Bits;
        public uint Compressao, TamanhoImagem;
        public int PixelsPorMetroX, PixelsPorMetroY;
        public uint CoresUsadas, CoresImportantes;
        public uint Cor0; // bmiColors[1] (não usado com 32 bits)
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct DispositivoTela
    {
        public uint Tamanho;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Nome;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Descricao;
        public uint Estado;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Id;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Chave;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern bool EnumDisplayDevicesW(string? dispositivo, uint indice, ref DispositivoTela info, uint flags);

    [LibraryImport("user32.dll")] private static partial int GetSystemMetrics(int indice);
    [LibraryImport("user32.dll")] private static partial nint SetThreadDpiAwarenessContext(nint contexto);
    [LibraryImport("user32.dll")] private static partial nint GetDC(nint janela);
    [LibraryImport("user32.dll")] private static partial int ReleaseDC(nint janela, nint dc);
    [LibraryImport("gdi32.dll")] private static partial nint CreateCompatibleDC(nint dc);
    [LibraryImport("gdi32.dll")] private static partial nint CreateDIBSection(nint dc, ref InfoBitmap info, uint uso, out nint bits, nint secao, uint deslocamento);
    [LibraryImport("gdi32.dll")] private static partial nint SelectObject(nint dc, nint objeto);
    [LibraryImport("gdi32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool DeleteObject(nint objeto);
    [LibraryImport("gdi32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool DeleteDC(nint dc);
    [LibraryImport("gdi32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool GdiFlush();
    [LibraryImport("gdi32.dll")] [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool BitBlt(nint destino, int x, int y, int largura, int altura, nint origem, int xOrigem, int yOrigem, uint operacao);
}

/// <summary>Converte (e reduz, para a miniatura) a imagem da <see cref="CapturaGdi"/> para NV12, no processador.</summary>
sealed unsafe class SaidaGdi : SaidaVideo
{
    readonly CapturaGdi _dono;
    readonly SwsContext* _sws;

    public override int Largura { get; }
    public override int Altura { get; }

    internal SaidaGdi(CapturaGdi dono, int largura, int altura, bool qualidade)
    {
        _dono = dono;
        Largura = largura & ~1;
        Altura = altura & ~1;
        _sws = ffmpeg.sws_getContext(dono.LarguraTela, dono.AlturaTela, AVPixelFormat.AV_PIX_FMT_BGRA,
            Largura, Altura, AVPixelFormat.AV_PIX_FMT_NV12,
            (int)(qualidade ? SwsFlags.SWS_BILINEAR : SwsFlags.SWS_FAST_BILINEAR), null, null, null);
        if (_sws == null) throw new InvalidOperationException("Não foi possível preparar a conversão da imagem.");
    }

    public override void Atualizar() { } // a conversão acontece direto no quadro do encoder

    public override void CopiarPara(AVFrame* quadro)
    {
        byte*[] origem = [_dono.Bits, null, null, null];
        int[] passo = [_dono.LarguraTela * 4, 0, 0, 0];
        int linhas = ffmpeg.sws_scale(_sws, origem, passo, 0, _dono.AlturaTela, quadro->data.ToArray(), quadro->linesize.ToArray());
        if (linhas <= 0) FFmpegNativo.Verificar(linhas < 0 ? linhas : -1, "sws_scale");
    }

    public override void Dispose() => ffmpeg.sws_freeContext(_sws);
}
