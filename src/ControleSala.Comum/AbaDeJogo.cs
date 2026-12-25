using System.Text.RegularExpressions;

namespace ControleSala.Comum;

/// <summary>
/// O que fazer com a aba do navegador que mostra um jogo (com "Fechar jogo ao bloquear"): o ideal é a página dar erro, igual
/// aos sites bloqueados (o PC bloqueia o endereço e recarrega a aba). Quando isso não é possível (jogo dentro do Google Sites
/// ou do Scratch, que a escola usa), a janela fecha. Páginas de busca e de vídeo com nome de jogo não são tocadas.
/// </summary>
public static partial class AbaDeJogo
{
    /// <summary>Lojas de extensões: bloqueadas junto com os jogos (extensões de jogo são um jeito fácil de escapar).</summary>
    public static IReadOnlyList<string> LojasDeExtensoes { get; } =
        ["chromewebstore.google.com", "microsoftedge.microsoft.com", "addons.mozilla.org"];

    /// <summary>Sites que a escola usa e que hospedam jogos de alunos: não dá para bloquear o endereço, então a janela fecha.</summary>
    static readonly string[] HospedamJogos = ["sites.google.com", "scratch.mit.edu"];

    /// <summary>Sites comuns que podem ter "jogo" no título (busca, vídeo, notícia, documentos): nunca são bloqueados nem fechados.</summary>
    static readonly string[] Comuns =
    [
        "google.com", "google.com.br", "googleusercontent.com", "youtube.com", "bing.com", "duckduckgo.com", "yahoo.com",
        "wikipedia.org", "microsoft.com", "office.com", "live.com", "sharepoint.com", "canva.com", "github.com", "gitlab.com",
        "gov.br", "edu.br", "globo.com", "uol.com.br", "terra.com.br", "r7.com", "tecmundo.com.br", "tecnoblog.net",
        "instagram.com", "facebook.com", "tiktok.com", "whatsapp.com", "x.com", "twitter.com", "reddit.com", "pinterest.com",
        "chatgpt.com", "openai.com", "claude.ai", "gemini.google.com",
    ];

    public enum Acao { Nada, Recarregar, BloquearERecarregar, BloquearExtensao, Fechar }

    /// <summary>
    /// Decide o que fazer com uma aba de jogo, a partir do endereço lido da barra do navegador (null se não deu para ler).
    /// <paramref name="bloqueado"/> diz se o PC já bloqueia aquele endereço.
    /// </summary>
    public static (Acao Acao, string? Host, string? Extensao) Decidir(string? endereco, string titulo, Func<string, bool> bloqueado)
    {
        if (string.IsNullOrWhiteSpace(endereco)) return (Acao.Fechar, null, null);
        if (Extensao().Match(endereco.Trim()) is { Success: true } m) return (Acao.BloquearExtensao, null, m.Groups[1].Value.ToLowerInvariant());
        if (Sites.Normalizar(endereco) is not { } host) return (Acao.Fechar, null, null);
        if (PaginaDeErro(titulo, host)) return (Acao.Nada, host, null);          // já está mostrando o erro
        if (bloqueado(host)) return (Acao.Recarregar, host, null);                // site de jogo (ex.: jogos.uol.com.br)
        if (Sob(host, HospedamJogos)) return (Acao.Fechar, host, null);
        if (Sob(host, Comuns) || Sob(host, CatalogoJogos.Educativos)) return (Acao.Nada, host, null);
        return (Acao.BloquearERecarregar, host, null);
    }

    /// <summary>
    /// A página de erro do navegador tem como título só o endereço ("geodash.org - Google Chrome"): não é mais o jogo.
    /// </summary>
    public static bool PaginaDeErro(string titulo, string host)
    {
        string t = titulo.Trim();
        foreach (var nome in new[] { host, "www." + host })
            if (t.Equals(nome, StringComparison.OrdinalIgnoreCase)
                || t.StartsWith(nome + " - ", StringComparison.OrdinalIgnoreCase)
                || t.StartsWith(nome + " — ", StringComparison.OrdinalIgnoreCase))
                return true;
        return false;
    }

    static bool Sob(string host, IEnumerable<string> lista) =>
        lista.Any(d => host.Equals(d, StringComparison.OrdinalIgnoreCase) || host.EndsWith("." + d, StringComparison.OrdinalIgnoreCase));

    // chrome-extension://<32 letras de a a p>/... (o Edge mostra "extension://...")
    [GeneratedRegex(@"^(?:chrome-)?extension://([a-p]{32})", RegexOptions.IgnoreCase)]
    private static partial Regex Extensao();
}
