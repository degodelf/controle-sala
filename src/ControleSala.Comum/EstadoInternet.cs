namespace ControleSala.Comum;

/// <summary>Como está a internet de um PC (o agente manda ao professor ao conectar e quando muda).</summary>
public enum SituacaoInternet { Nunca = 0, Liberada = 1, Sites = 2, Toda = 3 }

public static class EstadoInternet
{
    public static string Serializar(SituacaoInternet s) => s switch
    {
        SituacaoInternet.Liberada => "liberada",
        SituacaoInternet.Sites => "sites",
        SituacaoInternet.Toda => "toda",
        _ => "nunca",
    };

    public static SituacaoInternet? Ler(string? texto) => (texto ?? "").Trim().ToLowerInvariant() switch
    {
        "liberada" => SituacaoInternet.Liberada,
        "sites" => SituacaoInternet.Sites,
        "toda" => SituacaoInternet.Toda,
        "nunca" => SituacaoInternet.Nunca,
        _ => null,
    };

    /// <summary>Para a dica do PC na grade.</summary>
    public static string Descrever(SituacaoInternet s) => s switch
    {
        SituacaoInternet.Toda => "internet bloqueada",
        SituacaoInternet.Sites => "sites da lista bloqueados",
        _ => "internet liberada", // nunca bloqueada = liberada
    };
}
