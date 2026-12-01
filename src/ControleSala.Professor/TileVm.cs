using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ControleSala.Comum;

namespace ControleSala.Professor;

/// <summary>O que a grade mostra de um computador: miniatura, nome e situação da conexão.</summary>
sealed class TileVm : INotifyPropertyChanged
{
    static readonly Brush Verde = Pincel(0x4C, 0xAF, 0x50);
    static readonly Brush Ambar = Pincel(0xFF, 0xC1, 0x07);
    static readonly Brush Vermelho = Pincel(0xE5, 0x39, 0x35);
    static readonly Brush Cinza = Pincel(0x9A, 0x9A, 0x9A);
    static readonly Brush BordaNormal = Pincel(0x3C, 0x3C, 0x3C);
    static readonly Brush BordaOffline = Pincel(0x5A, 0x2B, 0x2B);

    static Brush Pincel(byte r, byte g, byte b)
    {
        var p = new SolidColorBrush(Color.FromRgb(r, g, b));
        p.Freeze();
        return p;
    }

    double _largura = 300;
    WriteableBitmap? _imagem;
    string _mensagem = "Conectando...";
    Brush _corEstado = Ambar, _corBorda = BordaNormal;
    double _opacidade = 1;
    bool _selecionado;
    EstadoConexao? _ultimoEstado;
    Desligamento _ultimoDesligamento;
    string _ultimoDetalhe = "";

    public ConexaoComputador Conexao { get; }
    public string Nome => Conexao.Dados.Nome;
    public string Endereco => $"{Conexao.Dados.Endereco}:{Conexao.Dados.Porta}";

    string _dica = "";

    /// <summary>Dica ao parar o mouse no PC: nome, IP, versão e como estão os jogos e a internet dele.</summary>
    public string Dica { get => _dica; private set { if (_dica == value) return; _dica = value; Mudou(); } }

    string MontarDica()
    {
        var partes = new List<string> { Nome, $"IP {Conexao.Dados.Endereco}" };
        if (Conexao.VersaoAgente is { } versao) partes.Add($"versão {versao}");
        if (Conexao.Jogos is { } jogos && EstadoJogos.Descrever(jogos.Situacao, jogos.AteUtc, DateTime.UtcNow) is { Length: > 0 } j) partes.Add(j);
        if (Conexao.Internet is { } internet && EstadoInternet.Descrever(internet) is { Length: > 0 } i) partes.Add(i);
        return string.Join(" — ", partes);
    }

    /// <summary>Avisa a grade que o nome ou o endereço do computador mudou, sem recriar a conexão.</summary>
    public void AtualizarDados()
    {
        Mudou(nameof(Nome));
        Mudou(nameof(Endereco));
        Dica = MontarDica();
    }

    public TileVm(ConexaoComputador conexao)
    {
        Conexao = conexao;
        _dica = MontarDica();
    }

    /// <summary>Se este computador está marcado na grade (contorno azul + selo). A seleção vale para os comandos.</summary>
    public bool Selecionado
    {
        get => _selecionado;
        set { if (_selecionado == value) return; _selecionado = value; Mudou(); }
    }

    public double Largura
    {
        get => _largura;
        set
        {
            if (_largura == value) return;
            _largura = value;
            Mudou();
            Mudou(nameof(AlturaImagem));
        }
    }

    /// <summary>A área da imagem é sempre 16:9 (telas 4:3 ficam com faixas nas laterais).</summary>
    public double AlturaImagem => Math.Round(_largura * 9 / 16);

    public WriteableBitmap? Imagem { get => _imagem; private set { _imagem = value; Mudou(); } }
    public string Mensagem { get => _mensagem; private set { if (_mensagem == value) return; _mensagem = value; Mudou(); } }
    public Brush CorEstado { get => _corEstado; private set { _corEstado = value; Mudou(); } }
    public Brush CorBorda { get => _corBorda; private set { _corBorda = value; Mudou(); } }
    public double Opacidade { get => _opacidade; private set { if (_opacidade == value) return; _opacidade = value; Mudou(); } }

    static readonly Brush SeloVerde = Pincel(0x5B, 0xD1, 0x5F);
    static readonly Brush SeloVermelho = Pincel(0xFF, 0x5A, 0x50);
    bool _mostrarJogos, _mostrarInternet;
    Brush _corJogos = SeloVerde, _corInternet = SeloVerde;
    long _proximaDica;

    /// <summary>Selos no canto da imagem: controle (jogos) e globo (internet), verdes se liberados e vermelhos se bloqueados.</summary>
    public bool MostrarJogos { get => _mostrarJogos; private set { if (_mostrarJogos == value) return; _mostrarJogos = value; Mudou(); } }
    public bool MostrarInternet { get => _mostrarInternet; private set { if (_mostrarInternet == value) return; _mostrarInternet = value; Mudou(); } }
    public Brush CorJogos { get => _corJogos; private set { if (_corJogos == value) return; _corJogos = value; Mudou(); } }
    public Brush CorInternet { get => _corInternet; private set { if (_corInternet == value) return; _corInternet = value; Mudou(); } }

    /// <summary>Atualiza os selos (chamado a cada quadro da tela; só muda a tela quando algo mudou) e, a cada segundo, a dica.</summary>
    public void AtualizarSelos()
    {
        bool online = Conexao.EstadoVisivel == EstadoConexao.Online && Conexao.DesligamentoAtual == Desligamento.Nenhum;
        var jogos = Conexao.Jogos;
        var internet = Conexao.Internet;
        // Aparece assim que o PC conecta: sem nada bloqueado ainda, é verde (liberado). Agente antigo não informa: sem selo.
        MostrarJogos = online && jogos != null;
        MostrarInternet = online && internet != null;
        CorJogos = jogos?.Situacao == SituacaoJogos.Bloqueados ? SeloVermelho : SeloVerde;
        CorInternet = internet is SituacaoInternet.Toda or SituacaoInternet.Sites ? SeloVermelho : SeloVerde;

        long agora = Environment.TickCount64;
        if (agora < _proximaDica) return;
        _proximaDica = agora + 1000;
        Dica = MontarDica();
    }

    /// <summary>Atualiza cor, texto e transparência quando a situação da conexão muda (chamado a cada quadro da tela).</summary>
    public void AtualizarEstado()
    {
        var estado = Conexao.EstadoVisivel;
        var desligamento = Conexao.DesligamentoAtual;
        string detalhe = Conexao.Detalhe;
        if (estado == _ultimoEstado && detalhe == _ultimoDetalhe && desligamento == _ultimoDesligamento) return;
        _ultimoEstado = estado;
        _ultimoDetalhe = detalhe;
        _ultimoDesligamento = desligamento;

        // Desligado/reiniciado pelo professor: some a última imagem (ela não é mais a tela do aluno).
        if (desligamento != Desligamento.Nenhum)
        {
            Imagem = null;
            CorBorda = BordaNormal;
            Opacidade = 1;
            bool reiniciando = desligamento == Desligamento.Reiniciando;
            CorEstado = reiniciando ? Ambar : Cinza;
            Mensagem = reiniciando ? "Reiniciando..." : estado == EstadoConexao.Online ? "Desligando..." : "Desligado";
            return;
        }

        switch (estado)
        {
            case EstadoConexao.Online:
                CorEstado = Verde;
                CorBorda = BordaNormal;
                Opacidade = 1;
                Mensagem = Imagem == null ? "Aguardando imagem..." : "";
                break;
            case EstadoConexao.Conectando:
                CorEstado = Ambar;
                CorBorda = BordaNormal;
                Opacidade = Imagem == null ? 1 : 0.4;
                Mensagem = "Conectando...";
                break;
            default:
                // Sem conexão: a última imagem já não diz nada (o PC pode estar desligado).
                Imagem = null;
                CorEstado = Vermelho;
                CorBorda = BordaOffline;
                Opacidade = 1;
                Mensagem = detalhe.Length == 0 ? "Offline" : $"Offline — {detalhe}";
                break;
        }
    }

    /// <summary>Pega o quadro novo (se houver) e desenha na miniatura. Retorna true se desenhou.</summary>
    public bool AtualizarImagem() =>
        Conexao.DesligamentoAtual == Desligamento.Nenhum ? Conexao.PegarQuadroNovo(Desenhar) : Conexao.PegarQuadroNovo(Descartar);

    static void Descartar(IntPtr bgra, int largura, int altura, int stride, long momentoRecebido, int usAgente) { }

    void Desenhar(IntPtr bgra, int largura, int altura, int stride, long momentoRecebido, int usAgente)
    {
        if (_imagem == null || _imagem.PixelWidth != largura || _imagem.PixelHeight != altura)
            Imagem = new WriteableBitmap(largura, altura, 96, 96, PixelFormats.Bgr32, null);
        _imagem!.WritePixels(new Int32Rect(0, 0, largura, altura), bgra, stride * altura, stride);
        if (_mensagem.Length != 0 && Conexao.Estado == EstadoConexao.Online)
            Mensagem = "";
        if (_opacidade != 1 && Conexao.Estado == EstadoConexao.Online)
            Opacidade = 1;
    }

    /// <summary>Só para a ferramenta de captura: mostra o computador online, com uma tela inventada (nunca a de um aluno).</summary>
    internal void MostrarExemplo(int numero)
    {
        Imagem = TelaDeExemplo(numero);
        CorEstado = Verde;
        CorBorda = BordaNormal;
        Opacidade = 1;
        Mensagem = "";
        // Selos em alguns PCs, para conferir o visual: jogos liberados (verde) ou bloqueados (vermelho), internet idem.
        MostrarJogos = numero is 1 or 2 or 3;
        CorJogos = numero == 1 ? SeloVerde : SeloVermelho;
        MostrarInternet = numero is 2 or 3 or 4;
        CorInternet = numero == 4 ? SeloVerde : SeloVermelho;
    }

    static WriteableBitmap TelaDeExemplo(int numero)
    {
        const int largura = 640, altura = 360;
        (Color Fundo, Color Claro, Color Destaque)[] temas =
        [
            (Color.FromRgb(0x0F, 0x4C, 0x5C), Color.FromRgb(0x2F, 0x7F, 0x8F), Color.FromRgb(0xE3, 0x64, 0x14)),
            (Color.FromRgb(0x2B, 0x3A, 0x67), Color.FromRgb(0x49, 0x6A, 0x81), Color.FromRgb(0x2F, 0x9E, 0x6E)),
            (Color.FromRgb(0x3D, 0x5A, 0x40), Color.FromRgb(0x77, 0x95, 0x6B), Color.FromRgb(0x2B, 0x6C, 0xB0)),
            (Color.FromRgb(0x5B, 0x3A, 0x6B), Color.FromRgb(0x8C, 0x6A, 0xA0), Color.FromRgb(0xC9, 0x8A, 0x12)),
        ];
        var tema = temas[numero % temas.Length];
        Brush Cor(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }
        var linha = Cor(Color.FromRgb(0xD5, 0xDC, 0xDF));

        var desenho = new DrawingVisual();
        using (var dc = desenho.RenderOpen())
        {
            dc.DrawRectangle(new LinearGradientBrush(tema.Fundo, tema.Claro, 35), null, new Rect(0, 0, largura, altura));
            dc.DrawRectangle(Cor(Color.FromRgb(0x20, 0x26, 0x2B)), null, new Rect(0, altura - 26, largura, 26));
            int esquerda = 70 + numero % 3 * 22, topo = 28 + numero % 2 * 14;
            dc.DrawRectangle(Brushes.White, null, new Rect(esquerda, topo, 450, 270));
            dc.DrawRectangle(Cor(tema.Destaque), null, new Rect(esquerda, topo, 450, 30));
            for (int i = 0; i < 2 + numero % 2; i++)
                dc.DrawRectangle(Cor(tema.Claro), null, new Rect(esquerda + 24 + i * 138, topo + 52, 124, 86));
            for (int i = 0; i < 5; i++)
                dc.DrawRectangle(linha, null, new Rect(esquerda + 24, topo + 158 + i * 19, 400 - (i + numero) % 4 * 70, 9));
        }
        var quadro = new RenderTargetBitmap(largura, altura, 96, 96, PixelFormats.Pbgra32);
        quadro.Render(desenho);
        return new WriteableBitmap(quadro);
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    void Mudou([CallerMemberName] string? nome = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nome));
}
