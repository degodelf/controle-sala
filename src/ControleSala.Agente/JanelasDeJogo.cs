using System.Diagnostics;
using System.Runtime.InteropServices;
using ControleSala.Comum;

namespace ControleSala.Agente;

/// <summary>
/// "Fechar jogo ao bloquear": fecha só a janela do navegador que está mostrando um jogo (pelo nome do jogo no título da aba),
/// e não o navegador de todo mundo. Pega também jogo dentro de site permitido (Scratch, Google Sites...), que o bloqueio por
/// endereço não alcança. O título nunca vai para o log: só quantas janelas foram fechadas.
/// </summary>
static partial class JanelasDeJogo
{
    static readonly HashSet<string> Navegadores = new(StringComparer.OrdinalIgnoreCase)
    {
        "chrome", "msedge", "firefox", "opera", "brave", "vivaldi", "iexplore", "browser",
    };

    const uint FecharJanela = 0x0010; // WM_CLOSE

    /// <summary>Fecha as janelas com jogo. Se alguma não fechar (ex.: o Edge perguntando "fechar todas as abas?"), fecha aquele navegador.</summary>
    public static int Fechar()
    {
        var janelas = Encontrar();
        if (janelas.Count == 0) return 0;
        foreach (var (janela, _) in janelas) PostMessage(janela, FecharJanela, 0, 0);

        Thread.Sleep(1500);
        var teimosos = Encontrar().Select(j => j.Navegador).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        foreach (var nome in teimosos)
            foreach (var p in Process.GetProcessesByName(nome))
            {
                try { p.Kill(entireProcessTree: true); }
                catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception) { }
                finally { p.Dispose(); }
            }
        return janelas.Count;
    }

    /// <summary>As janelas visíveis de navegador cujo título (a aba aberta) mostra um jogo.</summary>
    static List<(nint Janela, string Navegador)> Encontrar()
    {
        var achadas = new List<(nint, string)>();
        var nomes = new Dictionary<uint, string>();
        EnumWindows((janela, _) =>
        {
            if (!IsWindowVisible(janela)) return true;
            int tamanho = GetWindowTextLengthW(janela);
            if (tamanho <= 0) return true;
            var buffer = new char[tamanho + 1];
            int lidos = GetWindowTextW(janela, buffer, buffer.Length);
            if (!CatalogoJogos.TituloDeJogo(new string(buffer, 0, Math.Max(0, lidos)))) return true;
            GetWindowThreadProcessId(janela, out uint pid);
            if (!nomes.TryGetValue(pid, out var nome))
            {
                try { using var p = Process.GetProcessById((int)pid); nome = p.ProcessName; }
                catch (Exception ex) when (ex is ArgumentException or InvalidOperationException) { nome = ""; }
                nomes[pid] = nome;
            }
            if (Navegadores.Contains(nome)) achadas.Add((janela, nome));
            return true;
        }, 0);
        return achadas;
    }

    delegate bool AoEnumerar(nint janela, nint parametro);

    [DllImport("user32.dll")] static extern bool EnumWindows(AoEnumerar callback, nint parametro);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(nint janela);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowTextLengthW(nint janela);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowTextW(nint janela, char[] texto, int tamanho);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint janela, out uint pid);
    [DllImport("user32.dll")] static extern bool PostMessage(nint janela, uint mensagem, nint w, nint l);
}
