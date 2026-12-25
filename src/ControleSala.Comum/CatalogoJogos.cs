using System.Text.Json;

namespace ControleSala.Comum;

/// <summary>
/// O que o botão "Jogos" bloqueia: sites de joguinhos, jogos online, lojas e jogos instalados, e jogos que rodam pela nuvem.
/// Fica separado da lista de sites do professor (liberar um não mexe no outro) e do filtro permanente de apostas e +18.
/// Jogos educativos (Escola Games, Wordwall, Kahoot, Scratch, Code.org, GeoGebra, Minecraft Education...) NÃO entram.
/// </summary>
public static class CatalogoJogos
{
    public const string InicioHosts = "# ControleSala — jogos (início)";
    public const string FimHosts = "# ControleSala — jogos (fim)";
    public const string ComentarioRegraDns = "ControleSala jogos";

    /// <summary>Cada site vale com todos os subdomínios dele.</summary>
    public static IReadOnlyList<string> Sites { get; } =
    [
        // sites de joguinhos
        "friv.com", "friv.com.br", "friv2online.com", "friv5online.com", "frivclassic.com",
        "poki.com", "poki.com.br", "poki-gdn.com", "poki-cdn.com",
        "clickjogos.com.br", "clickjogos.uol.com.br", "jogos.uol.com.br", "jogos360.com.br", "ojogos.com.br",
        "1001jogos.com.br", "1001games.com", "papajogos.com.br", "jogalo.com",
        "crazygames.com", "crazygames.com.br", "coolmathgames.com", "coolmath-games.com", "miniclip.com", "y8.com", "kizi.com",
        "agame.com", "gamepix.com", "itch.io", "itch.zone", "armorgames.com", "kongregate.com", "newgrounds.com", "ngfiles.com",
        "addictinggames.com", "silvergames.com", "gameflare.com", "lagged.com", "gamesgames.com", "snokido.com", "gogy.com",
        "kbhgames.com", "plays.org", "gamejolt.com", "gamejolt.net", "html5games.com", "playhop.com",
        // quem entrega os jogos para muitos desses sites (pega os jogos embutidos em outros sites também)
        "gamedistribution.com", "gamemonetize.com", "famobi.com", "softgames.com",
        // jogos .io e online de navegador
        "krunker.io", "slither.io", "agar.io", "diep.io", "shellshock.io", "shellshockers.com", "zombsroyale.io", "surviv.io",
        "moomoo.io", "paper-io.com", "paper.io", "hole-io.com", "smashkarts.io", "bloxd.io", "miniblox.io", "1v1.lol",
        "venge.io", "ev.io", "kirka.io", "deeeep.io", "starve.io", "wormate.io", "yohoho.io", "taming.io", "littlebigsnake.com",
        "gartic.io", "gartic.com.br", "skribbl.io", "classic.minecraft.net",
        // Roblox, lojas e jogos instalados
        "roblox.com", "rbxcdn.com", "rbx.com", "robloxlabs.com",
        "epicgames.com", "fortnite.com", "steampowered.com", "steamcommunity.com", "steamstatic.com",
        "garena.com", "freefiremobile.com", "riotgames.com", "leagueoflegends.com", "playvalorant.com",
        "battle.net", "blizzard.com", "ea.com", "ubisoft.com", "ubi.com", "gog.com",
        // jogos que rodam pela nuvem (o now.gg é o jeito comum de jogar Roblox sem instalar)
        "now.gg", "nowgg.me", "xbox.com", "geforcenow.com", "boosteroid.com", "cloudmoonapp.com", "easyfun.gg",
        "luna.amazon.com", "shadow.tech", "bluestacks.com", "gameloop.com",
        // mais sites de joguinhos (Brasil e fora)
        "jogosonline.com.br", "jogosdemeninas.com.br", "jogosdemenina.com.br", "jogos.com.br", "ojogos.com",
        "jogosgratisonline.com.br", "jogosonlinegratis.com.br", "gamevicio.com", "jogos.click", "jogostop.com.br",
        "yiv.com", "kiz10.com", "kizi10.com", "a10.com", "arkadium.com", "girlsgogames.com", "girlsgogames.com.br",
        "gamesgames.com.br", "juegos.com", "minijuegos.com", "juegosjuegos.com", "1001juegos.com", "zigiz.com",
        "gamepix.games", "games.co.uk", "bgames.com", "gamesbx.com", "gamezop.com", "playpager.com", "pacogames.com",
        "freegames.org", "onlinegames.io", "now.games", "gamekit.com",
        "flipline.com", "papasgames.io", "orteil.dashnet.org", "play2048.co", "tetris.com", "jstris.jezevec10.com",
        "tetr.io", "slowroads.io", "retrobowl.me", "geometrydash.io", "slopegame.io", "subwaysurfers.com",
        "stumbleguys.com", "pogo.com", "spilgames.com", "cookieclicker.com",
        // mais jogos .io e de navegador
        "survev.io", "bonk.io", "evowars.io", "warbrokers.io", "mope.io", "narrow.one", "voxiom.io", "minefun.io",
        "craftnite.io", "veck.io", "lolbeans.io", "kour.io", "starblast.io", "defly.io",
        "tribals.io", "copter.io", "garticphone.com", "1v1.school", "justbuild.lol",
        "buildroyale.io", "repuls.io", "deadshot.io", "ships3d.io", "battledudes.io", "stabfish.io", "gats.io",
        // Minecraft "pirata" de navegador
        "eaglercraft.com", "eaglercraft.dev", "eaglercraft.net",
        // jogos de cartas e salas online, mais .io e lojas
        "megajogos.com.br", "jogatina.com", "jklm.fun", "florr.io", "zombs.io", "arras.io", "sploop.io", "hordes.io",
        "hexanaut.io", "yorg.io", "rockstargames.com", "playstation.com", "nintendo.com", "hoyoverse.com", "mihoyo.com",
        "gameforge.com", "wargaming.net", "worldoftanks.com", "supercell.com", "king.com", "zynga.com", "playtika.com",
        "habbo.com.br", "habbo.com", "wizard101.com", "toontownrewritten.com", "pixelgunserver.com", "drifthunters.io",
        // jogos competitivos e famosos (site, loja e conta)
        "counter-strike.net", "dota2.com", "pubg.com", "callofduty.com", "rocketleague.com", "fallguys.com",
        "mobilelegends.com", "pokemonshowdown.com", "pokerogue.net", "ninjakiwi.com", "nitrome.com", "steamunlocked.net",
        // mais portais de joguinhos
        "funnygames.org", "funnygames.com.br", "minijogos.com.br", "minijogos.com", "miniplay.com", "gamezhero.com",
        "bigfishgames.com", "shockwave.com", "notdoppler.com", "crazymonkeygames.com", "gahe.com",
        "cartoonnetwork.com.br", "wings.io", "lordz.io", "brutal.io", "spinz.io",
        // jogos retrô (emuladores de Nintendinho, Super Nintendo, Mega Drive, Game Boy, DOS... no navegador) e sites de ROMs
        "playemulator.com", "retrogames.cc", "retrogames.cz", "playretrogames.com", "emulatorgames.online", "emulatorgames.net",
        "emulator.online", "myemulator.online", "nesbox.com", "classicreload.com", "playclassic.games", "dos.zone",
        "playdosgames.com", "game-oldies.com", "webrcade.com", "emulatorjs.org", "gba.ninja", "snesfun.com",
        "vimm.net", "coolrom.com", "romsfun.com", "romspedia.com", "romsgames.net", "cdromance.org",
        // xadrez, paciência, campo minado, sudoku e jogos de lógica (bloqueados também, a pedido)
        "chess.com", "lichess.org", "chess24.com", "chesskid.com", "chesstempo.com", "playchess.com", "sparkchess.com",
        "rachacuca.com.br", "solitr.com", "247solitaire.com", "solitaired.com", "worldofsolitaire.com", "cardgames.io",
        "minesweeper.online", "minesweeperonline.com", "sudoku.com", "websudoku.com",
        // achados pelo professor (cópias do Geometry Dash e outros) e mais portais de jogos
        "cubitalife.com", "geometrylitepc.net", "geodash.org", "unlockedgdbrowser.com", "724fun.com", "dinogame.gg",
        "frvr.com", "playgama.com", "jam.gg", "plarium.com", "runescape.com", "primarygames.com", "games.lol",
        "brawlhalla.com", "mirageonlineclassic.com", "sycesgameshack.com", "ezechax.club",
        "play.unity.com", "geometrylite-22.github.io", "geometry-dash-unbanned.github.io", "unblockedgames64.github.io",
        "thefenomeno.com", // simulador de carreira no futebol; continua rodando sem internet depois de aberto
    ];

    /// <summary>Jogos instalados (nome do processo, sem .exe): fechados na hora e enquanto os jogos estiverem bloqueados.</summary>
    public static IReadOnlyList<string> Programas { get; } =
    [
        "RobloxPlayerBeta", "RobloxPlayerLauncher", "Windows10Universal", // o Roblox da Microsoft Store roda com este nome
        "Minecraft.Windows", "MinecraftLauncher",                          // o Minecraft Education (Minecraft.Education) fica
        "steam", "EpicGamesLauncher", "FortniteClient-Win64-Shipping", "FortniteLauncher",
        "RiotClientServices", "LeagueClient", "VALORANT-Win64-Shipping", "Battle.net", "EADesktop", "upc", "GalaxyClient",
        "XboxPcApp", "GeForceNOW",
        // emuladores de celular (Free Fire e outros jogos de celular no PC)
        "HD-Player", "BlueStacks", "dnplayer", "Nox", "MEmu", "AndroidEmulatorEx", "AndroidEmulatorEn",
        "Solitaire",
    ];

    /// <summary>Educativos que nunca podem ser bloqueados por engano (conferido nos testes).</summary>
    public static IReadOnlyList<string> Educativos { get; } =
    [
        "escolagames.com.br", "wordwall.net", "kahoot.it", "kahoot.com", "scratch.mit.edu", "code.org", "geogebra.org",
        "education.minecraft.net", "khanacademy.org", "quizizz.com", "typingclub.com", "duolingo.com",
        "geoguessr.com", "studio.code.org", "phet.colorado.edu", "tinkercad.com", "makecode.microbit.org",
    ];

    // Enquanto os jogos estão bloqueados, o nome do site também conta: pega as cópias do Friv e os "unblocked games".
    static readonly string[] Palavras =
    [
        "friv", "poki", "unblocked", "crazygames", "coolmath", "jogos360", "clickjogos", "1001jogos", "miniclip",
        "roblox", "rbxcdn", "krunker", "slither", "shellshock", "fortnite", "gamedistribution", "gamemonetize", "joguinhos",
        "eaglercraft", "jogosonline", "jogosdemenina", "girlsgogames", "1001juego", "minijuego", "kizi10", "kiz10",
        "subwaysurfer", "geometrydash", "slopegame", "retrobowl", "cookieclicker", "stumbleguys", "nowgg", "freefire", "fnaf", "bloons", "pokerogue",
        "retrogame", "playemulator", "emulatorgame", "emulatorjs", "romsgame", "playretro",
        "xadrez", "chess", "solitaire", "paciencia", "freecell", "minesweeper", "campominado", "sudoku", "mahjong",
        "geodash", "geometrylite", "classroom6x", "playgama",
    ];

    static readonly (List<string> Dominios, List<string> Terminacoes) _listas = Comum.Sites.SepararTudo(string.Join(",", Sites));

    /// <summary>Os sites já validados (sem terminações inteiras: nenhuma é só de jogos).</summary>
    public static List<string> Dominios => _listas.Dominios;

    /// <summary>
    /// O título da janela do navegador (o nome da aba aberta) mostra um jogo? O nome do jogo aparece ali mesmo quando ele está
    /// dentro de um site permitido (Scratch, Google Sites, github.io...), que o bloqueio por endereço não alcança.
    /// </summary>
    public static bool TituloDeJogo(string? titulo)
    {
        if (string.IsNullOrWhiteSpace(titulo)) return false;
        string t = SoLetrasENumeros(titulo);
        foreach (var palavra in Palavras)
            if (t.Contains(palavra, StringComparison.Ordinal)) return true;
        return false;
    }

    // Jogos instalados ou baixados (ex.: a versão do Geometry Dash para PC), pelo nome do programa.
    static readonly string[] PalavrasDePrograma =
    [
        "geometrydash", "geometrylite", "geodash", "roblox", "fortnite", "subwaysurf", "stumbleguys", "freefire",
        "eaglercraft", "retrobowl", "fnaf", "fivenightsat", "minecraftlauncher", "bluestacks",
    ];

    /// <summary>
    /// O programa (nome do processo, sem .exe) é um jogo? Os da lista <see cref="Programas"/> e os que têm o nome de um jogo
    /// conhecido, mesmo baixados de qualquer lugar. Roblox Studio e Minecraft Education ficam (são usados em aula).
    /// </summary>
    public static bool ProgramaDeJogo(string? nomeProcesso)
    {
        if (string.IsNullOrWhiteSpace(nomeProcesso)) return false;
        if (Programas.Contains(nomeProcesso, StringComparer.OrdinalIgnoreCase)) return true;
        string n = SoLetrasENumeros(nomeProcesso);
        if (n.Contains("studio", StringComparison.Ordinal) || n.Contains("education", StringComparison.Ordinal)) return false;
        foreach (var palavra in PalavrasDePrograma)
            if (n.Contains(palavra, StringComparison.Ordinal)) return true;
        return false;
    }

    /// <summary>"Geometry Dash — Paciência" → "geometrydashpaciencia" (sem acento, espaço nem pontuação).</summary>
    static string SoLetrasENumeros(string texto)
    {
        var sb = new System.Text.StringBuilder(texto.Length);
        foreach (char c in texto.Normalize(System.Text.NormalizationForm.FormD))
            if (char.IsAsciiLetterOrDigit(c)) sb.Append(char.ToLowerInvariant(c));
        return sb.ToString();
    }

    static bool Parece(string pedaco)
    {
        string p = pedaco.ToLowerInvariant().Replace("-", "");
        foreach (var palavra in Palavras)
            if (p.Contains(palavra, StringComparison.Ordinal)) return true;
        return false;
    }

    /// <summary>
    /// O que bloquear por causa deste nome (o site inteiro, ou só o endereço se a palavra estiver no subdomínio de outro
    /// site), ou null se ele não parece de jogo. Igual ao <see cref="FiltroPorNome.Suspeito(string?)"/>, com outras palavras.
    /// </summary>
    public static string? Suspeito(string? nome) => FiltroPorNome.Suspeito(nome, Parece);

    /// <summary>O nome é de um jogo da lista (ele ou um site "pai" dele), de um aprendido, ou tem cara de jogo?</summary>
    public static bool EhJogo(string nome, IReadOnlyCollection<string> aprendidos)
    {
        if (Comum.Sites.Normalizar(nome) is not { } host) return false;
        return FiltroPorNome.JaBloqueado(host, [.. Dominios, .. aprendidos], []) || Suspeito(host) != null;
    }
}

/// <summary>Como estão os jogos num PC (o agente manda ao professor ao conectar e quando muda).</summary>
public enum SituacaoJogos { Nunca = 0, Bloqueados = 1, Liberados = 2 }

/// <param name="SegundosRestantes">Liberados por um tempo: quanto falta (conta a partir de quando a mensagem foi montada).</param>
public readonly record struct EstadoJogos(SituacaoJogos Situacao, int? SegundosRestantes = null)
{
    public string Serializar() => Situacao switch
    {
        SituacaoJogos.Bloqueados => "bloqueados",
        SituacaoJogos.Liberados when SegundosRestantes is { } s => $"liberados:{Math.Max(0, s)}",
        SituacaoJogos.Liberados => "liberados",
        _ => "nunca",
    };

    /// <summary>Para a dica do PC na grade: "jogos bloqueados", "jogos liberados" ou "jogos liberados por mais 12 min".</summary>
    public static string Descrever(SituacaoJogos situacao, DateTime? ateUtc, DateTime agoraUtc)
    {
        if (situacao == SituacaoJogos.Bloqueados) return "jogos bloqueados";
        if (situacao != SituacaoJogos.Liberados || ateUtc is not { } ate) return "jogos liberados"; // nunca bloqueados = liberados
        int minutos = Math.Max(1, (int)Math.Ceiling((ate - agoraUtc).TotalMinutes));
        return $"jogos liberados por mais {minutos} min";
    }

    public static EstadoJogos? Ler(string? texto)
    {
        string t = (texto ?? "").Trim().ToLowerInvariant();
        if (t == "bloqueados") return new(SituacaoJogos.Bloqueados);
        if (t == "liberados") return new(SituacaoJogos.Liberados);
        if (t == "nunca") return new(SituacaoJogos.Nunca);
        if (t.StartsWith("liberados:", StringComparison.Ordinal) && int.TryParse(t[10..], out int s) && s >= 0)
            return new(SituacaoJogos.Liberados, s);
        return null;
    }
}

/// <summary>Argumentos dos comandos de jogos ("navegador=1", "minutos=15") e da configuração ("ligar=1").</summary>
public static class ArgumentosJogos
{
    /// <summary>Liberar por um tempo: no máximo 4 horas (passou disso, é liberar de vez).</summary>
    public const int MaximoMinutos = 240;

    public static string Bloquear(bool fecharNavegador) => fecharNavegador ? "navegador=1" : "";
    public static string Liberar(int minutos) => minutos > 0 ? $"minutos={Math.Min(minutos, MaximoMinutos)}" : "";
    public static string Config(bool bloquearAoLigar) => bloquearAoLigar ? "ligar=1" : "ligar=0";

    /// <summary>O que veio no comando.</summary>
    public sealed record Lidos(bool FecharNavegador, int Minutos, bool? BloquearAoLigar);

    public static Lidos Ler(string? argumento)
    {
        bool navegador = false;
        int minutos = 0;
        bool? ligar = null;
        foreach (var parte in (argumento ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var (chave, valor) = parte.IndexOf('=') is var i and > 0 ? (parte[..i].Trim(), parte[(i + 1)..].Trim()) : (parte, "");
            switch (chave.ToLowerInvariant())
            {
                case "navegador": navegador = valor == "1"; break;
                case "minutos" when int.TryParse(valor, out int m) && m > 0: minutos = Math.Min(m, MaximoMinutos); break;
                case "ligar": ligar = valor == "1"; break;
            }
        }
        return new(navegador, minutos, ligar);
    }
}

/// <summary>Opções do professor para os jogos, guardadas no PC dele.</summary>
public sealed class ConfigJogos
{
    /// <summary>Ao bloquear, fecha também o navegador (o jogo de navegador que já carregou inteiro para na hora).</summary>
    public bool FecharNavegador { get; set; }

    /// <summary>Os PCs dos alunos já ligam com os jogos bloqueados (sem o professor precisar lembrar a cada aula).</summary>
    public bool BloquearAoLigar { get; set; }

    static string Caminho => Path.Combine(Pastas.Dados, "jogos.json");

    public static bool Existe(string? caminho = null) => File.Exists(caminho ?? Caminho);

    public static ConfigJogos Carregar(string? caminho = null)
    {
        try
        {
            string c = caminho ?? Caminho;
            if (File.Exists(c)) return JsonSerializer.Deserialize<ConfigJogos>(File.ReadAllText(c)) ?? new();
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException) { }
        return new();
    }

    public void Salvar(string? caminho = null)
    {
        string c = caminho ?? Caminho;
        Directory.CreateDirectory(Path.GetDirectoryName(c)!);
        File.WriteAllText(c, JsonSerializer.Serialize(this));
    }
}
