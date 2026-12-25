using System.Runtime.InteropServices;
using Interop.UIAutomationClient;

namespace ControleSala.Agente;

/// <summary>
/// Lê o endereço da aba aberta e aperta o "recarregar" de uma janela do Chrome, do Edge ou do Brave, pela acessibilidade do
/// Windows (a mesma que os leitores de tela usam). Acha os dois pelo nome interno do navegador, que não muda com o idioma.
/// Firefox e outros: não acha (null/false) e quem chamou faz o plano B (fechar a janela).
/// </summary>
static class AbaDoNavegador
{
    const string BarraDeEndereco = "OmniboxViewViews", BotaoRecarregar = "ReloadButton";

    [ThreadStatic] static CUIAutomation8? _uia;
    static IUIAutomation Uia => _uia ??= new CUIAutomation8();

    public static string? Endereco(nint janela)
    {
        try
        {
            var barra = Achar(janela, BarraDeEndereco);
            return barra?.GetCurrentPropertyValue(UIA_PropertyIds.UIA_ValueValuePropertyId) as string;
        }
        catch (Exception ex) when (ex is COMException or InvalidCastException or ArgumentException)
        {
            return null;
        }
    }

    public static bool Recarregar(nint janela)
    {
        try
        {
            if (Achar(janela, BotaoRecarregar)?.GetCurrentPattern(UIA_PatternIds.UIA_InvokePatternId) is IUIAutomationInvokePattern botao)
            {
                botao.Invoke();
                return true;
            }
        }
        catch (Exception ex) when (ex is COMException or InvalidCastException or ArgumentException) { }
        return false;
    }

    static IUIAutomationElement? Achar(nint janela, string classe) =>
        Uia.ElementFromHandle(janela)?.FindFirst(TreeScope.TreeScope_Descendants,
            Uia.CreatePropertyCondition(UIA_PropertyIds.UIA_ClassNamePropertyId, classe));
}

/// <summary>
/// Desativa no Chrome, no Edge e no Brave as extensões de jogo achadas abertas (política "ExtensionInstallBlocklist" do Windows;
/// o navegador desliga a extensão e fecha a página dela). Usa só os nomes 9001 em diante, para não mexer no que a escola
/// já tenha configurado. Sai quando os jogos são liberados.
/// </summary>
static class ExtensoesDeJogo
{
    static readonly string[] Chaves =
    [
        @"SOFTWARE\Policies\Google\Chrome\ExtensionInstallBlocklist",
        @"SOFTWARE\Policies\Microsoft\Edge\ExtensionInstallBlocklist",
        @"SOFTWARE\Policies\BraveSoftware\Brave\ExtensionInstallBlocklist",
    ];
    const int Primeiro = 9001, Ultimo = 9999;

    public static void Aplicar(IReadOnlyList<string> ids)
    {
        foreach (var caminho in Chaves)
        {
            try
            {
                using var chave = Microsoft.Win32.Registry.LocalMachine.CreateSubKey(caminho, writable: true);
                foreach (var nome in chave.GetValueNames())
                    if (int.TryParse(nome, out int n) && n is >= Primeiro and <= Ultimo) chave.DeleteValue(nome, false);
                for (int i = 0; i < ids.Count && Primeiro + i <= Ultimo; i++)
                    chave.SetValue((Primeiro + i).ToString(), ids[i], Microsoft.Win32.RegistryValueKind.String);
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException)
            {
                Programa.Log($"Jogos: não foi possível desativar extensões ({ex.Message}).");
            }
        }
    }
}
