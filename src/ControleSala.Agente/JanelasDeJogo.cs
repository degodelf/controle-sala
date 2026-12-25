using System.Diagnostics;
using System.Runtime.InteropServices;
using ControleSala.Comum;

namespace ControleSala.Agente;

/// <summary>
/// "Fechar jogo ao bloquear": a aba que está mostrando um jogo (pelo nome do jogo no título) passa a dar erro, igual aos sites
/// bloqueados: o PC bloqueia o endereço dela (se ainda não estava) e recarrega a aba. O resto do navegador fica como está.
/// Só fecha a janela quando não há outro jeito: jogo dentro do Google Sites ou do Scratch (que a escola usa), navegador sem
/// como ler o endereço (Firefox), ou o jogo continuou depois de 4 recargas. Extensão de jogo é desativada no navegador.
/// Busca, vídeo e notícia com nome de jogo não são tocados. Título e endereço nunca vão para o log.
/// </summary>
static partial class JanelasDeJogo
{
    static readonly HashSet<string> Navegadores = new(StringComparer.OrdinalIgnoreCase)
    {
        "chrome", "msedge", "firefox", "opera", "brave", "vivaldi", "iexplore", "browser",
    };

    const uint FecharJanela = 0x0010; // WM_CLOSE
    const int MaximoRecargas = 4;
    // O Chrome guarda o endereço de um site por até 1 minuto: um site bloqueado agora pode ainda abrir na primeira recarga.
    const long EntreRecargasMs = 20_000;

    static readonly object _trava = new();
    static readonly Dictionary<nint, (int Vezes, long Proxima)> _recarregadas = [];
    static readonly Dictionary<nint, int> _extensoes = [];

    /// <summary>
    /// Trata as abas com jogo, reconhecidas pelo título (nome do jogo) ou pelo endereço (site da lista de jogos, mesmo com um
    /// título como "Simulador de Carreira no Futebol"). Devolve quantas foram paradas.
    /// </summary>
    /// <param name="soInternet">
    /// Chamado pelo "Bloquear TODA a internet" (com os jogos liberados): só recarrega a aba de jogo (sem internet, dá erro), sem
    /// bloquear endereços nem desativar extensões — jogo que continua rodando sem internet (ex.: thefenomeno.com) para também.
    /// </param>
    public static int Tratar(bool soInternet = false)
    {
        lock (_trava)
        {
            var janelas = Encontrar();
            var abertas = janelas.Select(j => j.Janela).ToHashSet();
            foreach (var velha in _recarregadas.Keys.Where(k => !abertas.Contains(k)).ToList()) _recarregadas.Remove(velha);
            foreach (var velha in _extensoes.Keys.Where(k => !abertas.Contains(k)).ToList()) _extensoes.Remove(velha);

            var fechar = new List<(nint Janela, string Navegador)>();
            int paradas = 0;
            long agora = Environment.TickCount64;
            foreach (var (janela, navegador, titulo) in janelas)
            {
                // Título com nome de jogo, ou endereço de um site de jogo (lê a barra de endereço de toda janela de navegador).
                string? endereco = AbaDoNavegador.Endereco(janela);
                bool tituloDeJogo = CatalogoJogos.TituloDeJogo(titulo);
                if (!tituloDeJogo && !SiteDeJogo(endereco)) continue;
                var (acao, host, extensao) = AbaDeJogo.Decidir(endereco, titulo, JogosAgente.HostBloqueado);
                if (soInternet && acao is AbaDeJogo.Acao.BloquearExtensao) acao = AbaDeJogo.Acao.Fechar;
                if (soInternet && acao is AbaDeJogo.Acao.BloquearERecarregar) acao = AbaDeJogo.Acao.Recarregar;
                switch (acao)
                {
                    case AbaDeJogo.Acao.Nada:
                        break;
                    case AbaDeJogo.Acao.Fechar:
                        fechar.Add((janela, navegador));
                        break;
                    case AbaDeJogo.Acao.BloquearExtensao:
                        JogosAgente.BloquearExtensao(extensao!);
                        // O navegador desliga a extensão e fecha a página dela; se na volta seguinte ela ainda estiver aberta, fecha a janela.
                        int vistas = _extensoes.GetValueOrDefault(janela);
                        if (vistas >= 1) fechar.Add((janela, navegador));
                        else { _extensoes[janela] = 1; paradas++; }
                        break;
                    default:
                        if (acao == AbaDeJogo.Acao.BloquearERecarregar) JogosAgente.AprenderPeloTitulo(host!);
                        var (vezes, proxima) = _recarregadas.GetValueOrDefault(janela);
                        if (agora < proxima) break;
                        if (vezes >= MaximoRecargas || !AbaDoNavegador.Recarregar(janela)) { fechar.Add((janela, navegador)); break; }
                        _recarregadas[janela] = (vezes + 1, agora + EntreRecargasMs);
                        paradas++;
                        break;
                }
            }
            Fechar(fechar);
            return paradas + fechar.Count;
        }
    }

    /// <summary>Fecha as janelas. Se alguma não fechar (ex.: o Edge perguntando "fechar todas as abas?"), fecha aquele navegador.</summary>
    static void Fechar(List<(nint Janela, string Navegador)> janelas)
    {
        if (janelas.Count == 0) return;
        foreach (var (janela, _) in janelas) PostMessage(janela, FecharJanela, 0, 0);
        Thread.Sleep(1500);
        var ainda = Encontrar().Select(j => j.Janela).ToHashSet();
        foreach (var nome in janelas.Where(j => ainda.Contains(j.Janela)).Select(j => j.Navegador).Distinct(StringComparer.OrdinalIgnoreCase))
            foreach (var p in Process.GetProcessesByName(nome))
            {
                try { p.Kill(entireProcessTree: true); }
                catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception) { }
                finally { p.Dispose(); }
            }
    }

    /// <summary>O endereço é de um site da lista de jogos (ou aprendido), ou tem nome de jogo?</summary>
    static bool SiteDeJogo(string? endereco) =>
        Sites.Normalizar(endereco) is { } host && (JogosAgente.HostBloqueado(host) || CatalogoJogos.Suspeito(host) != null);

    /// <summary>As janelas visíveis de navegador (com título), para conferir título e endereço da aba aberta.</summary>
    static List<(nint Janela, string Navegador, string Titulo)> Encontrar()
    {
        var achadas = new List<(nint, string, string)>();
        var nomes = new Dictionary<uint, string>();
        EnumWindows((janela, _) =>
        {
            if (!IsWindowVisible(janela)) return true;
            int tamanho = GetWindowTextLengthW(janela);
            if (tamanho <= 0) return true;
            var buffer = new char[tamanho + 1];
            int lidos = GetWindowTextW(janela, buffer, buffer.Length);
            string titulo = new(buffer, 0, Math.Max(0, lidos));
            GetWindowThreadProcessId(janela, out uint pid);
            if (!nomes.TryGetValue(pid, out var nome))
            {
                try { using var p = Process.GetProcessById((int)pid); nome = p.ProcessName; }
                catch (Exception ex) when (ex is ArgumentException or InvalidOperationException) { nome = ""; }
                nomes[pid] = nome;
            }
            if (Navegadores.Contains(nome)) achadas.Add((janela, nome, titulo));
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
