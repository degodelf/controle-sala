using System.Diagnostics;
using ControleSala.Comum;

namespace ControleSala.Agente;

/// <summary>
/// Lembra como está a internet deste PC (toda bloqueada, só os sites da lista, ou liberada) e avisa o professor, para a grade
/// mostrar o ícone vermelho ou verde. Fica guardado no PC: o bloqueio continua depois de reiniciar, e o ícone também.
/// </summary>
static class InternetAgente
{
    static readonly object _trava = new();
    static SituacaoInternet _situacao = SituacaoInternet.Nunca;
    static ServidorVideo? _servidor;

    static string Caminho => Path.Combine(Path.GetDirectoryName(ConfigAgente.CaminhoPadrao)!, "internet.txt");

    public static void Iniciar(ServidorVideo servidor)
    {
        _servidor = servidor;
        lock (_trava) _situacao = Conferir(Carregar());
        servidor.EstadoInternet = () => Protocolo.MontarEstadoInternet(Situacao);
        AjustarVigia();
    }

    static System.Threading.Timer? _vigia;
    static int _vigiando;

    /// <summary>
    /// Com a internet toda bloqueada, a aba de jogo aberta também para (a cada 3 s, recarrega para o erro): tem jogo que continua
    /// rodando sem internet depois de aberto. As outras abas não são tocadas. Com os jogos bloqueados, quem cuida é o botão Jogos.
    /// </summary>
    static void AjustarVigia()
    {
        bool toda = Situacao == SituacaoInternet.Toda;
        if (toda && _vigia == null)
            _vigia = new System.Threading.Timer(_ =>
            {
                if (Situacao != SituacaoInternet.Toda || JogosAgente.Bloqueados) return;
                if (Interlocked.Exchange(ref _vigiando, 1) == 1) return;
                try
                {
                    int n = JanelasDeJogo.Tratar(soInternet: true);
                    if (n > 0) Programa.Log($"Internet bloqueada: parou {n} jogo(s) aberto(s) no navegador.");
                }
                catch (Exception ex) { Programa.Log($"Internet: {ex.Message}"); }
                finally { Volatile.Write(ref _vigiando, 0); }
            }, null, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(3));
        else if (!toda && _vigia != null)
        {
            _vigia.Dispose();
            _vigia = null;
        }
    }

    public static SituacaoInternet Situacao { get { lock (_trava) return _situacao; } }

    /// <summary>Chamado pelos comandos de internet quando dão certo.</summary>
    public static void Definir(SituacaoInternet situacao)
    {
        lock (_trava)
        {
            if (_situacao == situacao) return;
            _situacao = situacao;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Caminho)!);
                File.WriteAllText(Caminho, EstadoInternet.Serializar(situacao));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
        _servidor?.TransmitirControle(Protocolo.MontarEstadoInternet(situacao));
        AjustarVigia();
    }

    static SituacaoInternet Carregar()
    {
        try { return File.Exists(Caminho) ? EstadoInternet.Ler(File.ReadAllText(Caminho)) ?? SituacaoInternet.Nunca : SituacaoInternet.Nunca; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return SituacaoInternet.Nunca; }
    }

    /// <summary>Confere com o que está de fato no PC (alguém pode ter mexido no hosts ou no firewall).</summary>
    static SituacaoInternet Conferir(SituacaoInternet guardada)
    {
        try
        {
            if (guardada == SituacaoInternet.Sites)
            {
                string hosts = Comandos.CaminhoHosts;
                bool temSecao = File.Exists(hosts) && File.ReadAllText(hosts).Contains(Sites.Inicio, StringComparison.Ordinal);
                return temSecao ? guardada : SituacaoInternet.Liberada;
            }
            if (guardada == SituacaoInternet.Toda)
                return Comandos.RegraDeBloqueioExiste() ? guardada : SituacaoInternet.Liberada;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        return guardada;
    }

    /// <summary>Na desinstalação.</summary>
    public static void Remover()
    {
        try { if (File.Exists(Caminho)) File.Delete(Caminho); } catch (IOException) { }
    }
}
