using System.Diagnostics;
using System.Runtime.InteropServices;

namespace ControleSala.Agente;

/// <summary>
/// "Reativar a tela" do professor, para o PC que perdeu o monitor (a tela foi para 1024x768 e ficou preta). Faz o mesmo que
/// Win + Ctrl + Shift + B no teclado do aluno: o Windows reinicia o vídeo e procura o monitor de novo (a tela pisca).
/// Se depois de alguns segundos a tela continuar igual, reinicia a placa de vídeo (plano B).
/// </summary>
static partial class ReativarTela
{
    const ushort Win = 0x5B, Ctrl = 0x11, Shift = 0x10, B = 0x42;
    static int _emAndamento;

    public static (bool, string) Executar()
    {
        if (Interlocked.Exchange(ref _emAndamento, 1) == 1)
            return (true, "A tela já está sendo reativada neste computador.");
        var antes = Tamanho();
        try
        {
            EntradaRemota.Atalho((Win, true), (Ctrl, false), (Shift, false), (B, false));
        }
        catch (Exception ex)
        {
            Volatile.Write(ref _emAndamento, 0);
            return (false, $"Não foi possível reativar a tela: {ex.Message}");
        }
        Programa.Log($"Reativar a tela: vídeo reiniciado pelo atalho (tela estava em {antes.Largura}x{antes.Altura}).");
        // A resposta vai na hora (o professor espera no máximo 15 s); a conferência continua aqui.
        _ = Task.Run(Conferir);
        return (true, "O vídeo do computador foi reiniciado (a tela pisca). Se continuar preta, ele tenta de novo sozinho em alguns segundos.");
    }

    static async Task Conferir()
    {
        try
        {
            await Task.Delay(8000);
            if (!ContinuaSemMonitor()) { Programa.Log($"Reativar a tela: ok ({Descrever()})."); return; }

            Programa.Log("Reativar a tela: o monitor não voltou com o atalho; reiniciando a placa de vídeo.");
            string? erro = ReiniciarPlacaDeVideo();
            await Task.Delay(10000);
            Programa.Log(erro != null
                ? $"Reativar a tela: não foi possível reiniciar a placa de vídeo ({erro})."
                : ContinuaSemMonitor()
                    ? "Reativar a tela: o monitor continua sem sinal. Confira se ele está ligado e o cabo de vídeo."
                    : $"Reativar a tela: ok depois de reiniciar a placa de vídeo ({Descrever()}).");
        }
        catch (Exception ex)
        {
            Programa.Log($"Reativar a tela: {ex.Message}");
        }
        finally
        {
            Volatile.Write(ref _emAndamento, 0);
        }
    }

    /// <summary>O jeito que o Windows fica quando perde o monitor: sem monitor ativo ou na resolução de emergência (1024x768).</summary>
    static bool ContinuaSemMonitor()
    {
        var (largura, altura) = Tamanho();
        return MonitoresAtivos() == 0 || (largura == 1024 && altura == 768);
    }

    static string Descrever()
    {
        var (largura, altura) = Tamanho();
        return $"{largura}x{altura}, {MonitoresAtivos()} monitor(es)";
    }

    static (int Largura, int Altura) Tamanho() => (GetSystemMetrics(0), GetSystemMetrics(1));

    /// <summary>Quantos monitores estão ligados à área de trabalho agora.</summary>
    static int MonitoresAtivos()
    {
        const uint Ativo = 0x1, NaAreaDeTrabalho = 0x1;
        int total = 0;
        for (uint i = 0; i < 16; i++)
        {
            var placa = new Dispositivo { Tamanho = (uint)Marshal.SizeOf<Dispositivo>() };
            if (!EnumDisplayDevicesW(null, i, ref placa, 0)) break;
            if ((placa.Estado & NaAreaDeTrabalho) == 0) continue;
            for (uint j = 0; j < 8; j++)
            {
                var monitor = new Dispositivo { Tamanho = (uint)Marshal.SizeOf<Dispositivo>() };
                if (!EnumDisplayDevicesW(placa.Nome, j, ref monitor, 0)) break;
                if ((monitor.Estado & Ativo) != 0) total++;
            }
        }
        return total;
    }

    /// <summary>Reinicia (desliga e liga) as placas de vídeo pelo gerenciador de dispositivos do Windows. Null = deu certo.</summary>
    static string? ReiniciarPlacaDeVideo()
    {
        const string script = "Get-PnpDevice -Class Display -PresentOnly -ErrorAction Stop | ForEach-Object { pnputil /restart-device \"$($_.InstanceId)\" | Out-Null }";
        try
        {
            string codificado = Convert.ToBase64String(System.Text.Encoding.Unicode.GetBytes(script));
            using var p = Process.Start(new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),
                "WindowsPowerShell", "v1.0", "powershell.exe"), $"-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand {codificado}")
            { UseShellExecute = false, CreateNoWindow = true });
            if (p == null) return "o Windows não abriu o PowerShell";
            if (!p.WaitForExit(30000)) { try { p.Kill(); } catch (InvalidOperationException) { } return "demorou demais"; }
            return p.ExitCode == 0 ? null : $"código {p.ExitCode}";
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            return ex.Message;
        }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct Dispositivo
    {
        public uint Tamanho;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Nome;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Descricao;
        public uint Estado;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Id;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Chave;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern bool EnumDisplayDevicesW(string? dispositivo, uint indice, ref Dispositivo info, uint flags);

    [LibraryImport("user32.dll")] private static partial int GetSystemMetrics(int indice);
}
