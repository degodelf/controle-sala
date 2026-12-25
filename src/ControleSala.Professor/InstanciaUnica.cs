using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using ControleSala.Comum;

namespace ControleSala.Professor;

/// <summary>
/// O programa do professor aberto uma vez só por conta do Windows. Aberto duas vezes, os dois conectavam em todos os PCs e
/// gravavam os mesmos arquivos ao mesmo tempo (erro real: relatório de limpeza "em uso por outro processo"). Quem abre de novo
/// só traz para a frente a janela que já estava aberta.
/// </summary>
static partial class InstanciaUnica
{
    static Mutex? _dono;
    static EventWaitHandle? _chamado;
    static RegisteredWaitHandle? _escuta;

    /// <summary>
    /// True se este é o único aberto (e passa a ser o dono). False se já havia outro: ele foi chamado para a frente, e este deve fechar.
    /// </summary>
    public static bool Assumir()
    {
        string nome = Nome();
        var dono = new Mutex(false, nome);
        bool meu;
        try { meu = dono.WaitOne(0); }
        catch (AbandonedMutexException) { meu = true; }   // o anterior fechou de repente
        if (!meu)
        {
            // Pode ser o anterior ainda fechando (ex.: depois de instalar uma atualização): dá um tempo antes de desistir.
            AvisarOAberto(nome);
            try { meu = dono.WaitOne(TimeSpan.FromSeconds(2)); }
            catch (AbandonedMutexException) { meu = true; }
        }
        if (!meu)
        {
            dono.Dispose();
            return false;
        }
        _dono = dono;
        _chamado = new EventWaitHandle(false, EventResetMode.AutoReset, nome + ".Mostrar");
        _escuta = ThreadPool.RegisterWaitForSingleObject(_chamado, (_, _) => TrazerParaFrente(), null, Timeout.Infinite, executeOnlyOnce: false);
        return true;
    }

    static void AvisarOAberto(string nome)
    {
        AllowSetForegroundWindow(-1); // ASFW_ANY: deixa o programa aberto passar para a frente do que o professor está usando
        try
        {
            using var chamado = EventWaitHandle.OpenExisting(nome + ".Mostrar");
            chamado.Set();
        }
        catch (Exception ex) when (ex is WaitHandleCannotBeOpenedException or UnauthorizedAccessException) { }
    }

    static void TrazerParaFrente()
    {
        var app = Application.Current;
        app?.Dispatcher.BeginInvoke(() =>
        {
            // A janela em uso: um diálogo aberto (entrar, configurações...) ou a principal.
            var janela = app.Windows.OfType<Window>().LastOrDefault(j => j.IsVisible && j.IsActive)
                ?? app.Windows.OfType<Window>().LastOrDefault(j => j.IsVisible)
                ?? app.MainWindow;
            if (janela == null) return;
            if (janela.WindowState == WindowState.Minimized) janela.WindowState = WindowState.Normal;
            janela.Activate();
            janela.Topmost = true;   // o Windows às vezes só pisca na barra de tarefas; isto garante que ela aparece
            janela.Topmost = false;
            janela.Focus();
        });
    }

    /// <summary>Uma por pasta de dados: a mesma conta abrindo com outra pasta (--dados, nos testes) não conta como repetido.</summary>
    static string Nome() => @"Local\ControleSala.Professor."
        + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Path.GetFullPath(Pastas.Dados).ToUpperInvariant())).AsSpan(0, 8));

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AllowSetForegroundWindow(int processo);
}
