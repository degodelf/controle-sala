using ControleSala.Comum;
using Xunit;

namespace ControleSala.Testes;

public class CatalogoJogosTestes
{
    [Fact]
    public void Lista_e_toda_valida_e_sem_repeticao()
    {
        foreach (var s in CatalogoJogos.Sites)
            Assert.True(Sites.Normalizar(s) == s, $"site inválido: {s}");
        Assert.Equal(CatalogoJogos.Sites.Count, CatalogoJogos.Sites.Distinct().Count());
        Assert.Equal(CatalogoJogos.Sites.Count, CatalogoJogos.Dominios.Count);
        Assert.Contains("roblox.com", CatalogoJogos.Dominios);
        Assert.Contains("now.gg", CatalogoJogos.Dominios);
        Assert.Contains("RobloxPlayerBeta", CatalogoJogos.Programas);
    }

    [Fact]
    public void Educativos_nunca_sao_bloqueados()
    {
        foreach (var e in CatalogoJogos.Educativos)
            Assert.False(CatalogoJogos.EhJogo(e, []), $"{e} seria bloqueado");
        // Minecraft Education: o minecraft.net inteiro não pode entrar (education.minecraft.net é subdomínio dele)
        Assert.DoesNotContain("minecraft.net", CatalogoJogos.Dominios);
        Assert.DoesNotContain("Minecraft.Education", CatalogoJogos.Programas);
    }

    [Theory]
    [InlineData("google.com")]
    [InlineData("sites.google.com")]
    [InlineData("login.live.com")]
    [InlineData("office.com")]
    [InlineData("xboxlive.com")]
    [InlineData("minecraft.net")]
    [InlineData("youtube.com")]
    [InlineData("sed.sc.gov.br")]
    [InlineData("canva.com")]
    [InlineData("wikipedia.org")]
    [InlineData("github.io")]
    [InlineData("pokemon.com")]
    [InlineData("portaldopaciente.com.br")]
    public void Sites_comuns_nao_sao_jogo(string site) => Assert.False(CatalogoJogos.EhJogo(site, []));

    [Theory]
    [InlineData("www.friv.com")]
    [InlineData("m.roblox.com")]
    [InlineData("c0.rbxcdn.com")]
    [InlineData("html5.gamedistribution.com")]
    [InlineData("classic.minecraft.net")]
    [InlineData("store.steampowered.com")]
    [InlineData("www.crazygames.com.br")]
    [InlineData("www.retrogames.cc")]
    [InlineData("playemulator.com")]
    [InlineData("dos.zone")]
    [InlineData("www.chess.com")]
    [InlineData("lichess.org")]
    [InlineData("www.rachacuca.com.br")]
    [InlineData("minesweeper.online")]
    [InlineData("www.cubitalife.com")]
    [InlineData("geometrylitepc.net")]
    [InlineData("geodash.org")]
    [InlineData("www.thefenomeno.com")]
    public void Sites_da_lista_e_subdominios_sao_jogo(string site) => Assert.True(CatalogoJogos.EhJogo(site, []));

    [Theory]
    [InlineData("friv5online.com", "friv5online.com")]
    [InlineData("www.frivland.net", "frivland.net")]
    [InlineData("unblocked-games-66.com", "unblocked-games-66.com")]
    [InlineData("poki2.online", "poki2.online")]
    [InlineData("super-retrogames.net", "super-retrogames.net")]
    [InlineData("cdn.emulatorjs.org", "emulatorjs.org")]
    [InlineData("xadrezonline.com.br", "xadrezonline.com.br")]
    [InlineData("paciencia-spider.com.br", "paciencia-spider.com.br")]
    [InlineData("sudokuonline.net", "sudokuonline.net")]
    [InlineData("geometry-lite.io", "geometry-lite.io")]
    [InlineData("geodash-online.com", "geodash-online.com")]
    [InlineData("roblox-unblocked.netlify.app", "roblox-unblocked.netlify.app")] // só aquele endereço, não o netlify.app
    public void Copias_de_jogo_sao_pegas_pelo_nome(string nome, string bloquear) =>
        Assert.Equal(bloquear, CatalogoJogos.Suspeito(nome));

    [Fact]
    public void Site_aprendido_tambem_conta()
    {
        Assert.False(CatalogoJogos.EhJogo("jogoqualquer.com", []));
        Assert.True(CatalogoJogos.EhJogo("www.jogoqualquer.com", ["jogoqualquer.com"]));
    }

    [Fact]
    public void Regra_de_dns_dos_jogos_cabe_na_linha_de_comando_e_e_separada()
    {
        string cmd = Sites.ComandoRegraDns(Sites.NomesDaRegraDns(CatalogoJogos.Dominios, []), CatalogoJogos.ComentarioRegraDns);
        Assert.True(cmd.Length < 30_000);
        Assert.Contains($"$_.Comment -eq '{CatalogoJogos.ComentarioRegraDns}'", cmd);
        Assert.NotEqual(Sites.ComentarioRegraDns, CatalogoJogos.ComentarioRegraDns);
        Assert.NotEqual(FiltroPermanente.ComentarioRegraDns, CatalogoJogos.ComentarioRegraDns);
    }

    [Fact]
    public void Liberar_a_internet_nao_tira_os_jogos_e_liberar_os_jogos_nao_tira_os_sites()
    {
        string hosts = Sites.MontarHosts("", ["youtube.com"]);
        hosts = Sites.MontarHosts(hosts, ["friv.com"], CatalogoJogos.InicioHosts, CatalogoJogos.FimHosts);
        hosts = Sites.MontarHosts(hosts, ["pornhub.com"], FiltroPermanente.InicioHosts, FiltroPermanente.FimHosts);

        string semSites = Sites.RemoverSecao(hosts);                                              // Liberar a internet
        Assert.Contains("0.0.0.0 friv.com", semSites);
        Assert.DoesNotContain("youtube.com", semSites);

        string semJogos = Sites.RemoverSecao(hosts, CatalogoJogos.InicioHosts, CatalogoJogos.FimHosts); // Liberar jogos
        Assert.Contains("0.0.0.0 youtube.com", semJogos);
        Assert.Contains("0.0.0.0 pornhub.com", semJogos);
        Assert.DoesNotContain("friv.com", semJogos);
    }

    [Theory]
    [InlineData(SituacaoJogos.Bloqueados, null, "bloqueados")]
    [InlineData(SituacaoJogos.Liberados, null, "liberados")]
    [InlineData(SituacaoJogos.Liberados, 900, "liberados:900")]
    [InlineData(SituacaoJogos.Nunca, null, "nunca")]
    public void Estado_vai_e_volta(SituacaoJogos situacao, int? segundos, string texto)
    {
        var estado = new EstadoJogos(situacao, segundos);
        Assert.Equal(texto, estado.Serializar());
        Assert.Equal(estado, EstadoJogos.Ler(texto));
    }

    [Fact]
    public void Estado_estranho_e_ignorado()
    {
        Assert.Null(EstadoJogos.Ler("talvez"));
        Assert.Null(EstadoJogos.Ler("liberados:-5"));
        Assert.Null(EstadoJogos.Ler(null));
    }

    [Fact]
    public void Dica_diz_como_estao_os_jogos_e_o_tempo_que_falta()
    {
        var agora = new DateTime(2026, 11, 18, 10, 0, 0, DateTimeKind.Utc);
        Assert.Equal("jogos bloqueados", EstadoJogos.Descrever(SituacaoJogos.Bloqueados, null, agora));
        Assert.Equal("jogos liberados", EstadoJogos.Descrever(SituacaoJogos.Liberados, null, agora));
        Assert.Equal("jogos liberados por mais 15 min", EstadoJogos.Descrever(SituacaoJogos.Liberados, agora.AddMinutes(15), agora));
        Assert.Equal("jogos liberados por mais 15 min", EstadoJogos.Descrever(SituacaoJogos.Liberados, agora.AddMinutes(14).AddSeconds(10), agora));
        Assert.Equal("jogos liberados por mais 1 min", EstadoJogos.Descrever(SituacaoJogos.Liberados, agora.AddSeconds(-5), agora));
        Assert.Equal("jogos liberados", EstadoJogos.Descrever(SituacaoJogos.Nunca, null, agora)); // nunca bloqueados
        Assert.Equal("internet liberada", EstadoInternet.Descrever(SituacaoInternet.Nunca));
        Assert.Equal("internet bloqueada", EstadoInternet.Descrever(SituacaoInternet.Toda));
    }

    [Theory]
    [InlineData(SituacaoInternet.Toda, "toda")]
    [InlineData(SituacaoInternet.Sites, "sites")]
    [InlineData(SituacaoInternet.Liberada, "liberada")]
    [InlineData(SituacaoInternet.Nunca, "nunca")]
    public void Estado_da_internet_vai_e_volta(SituacaoInternet situacao, string texto)
    {
        Assert.Equal(texto, EstadoInternet.Serializar(situacao));
        Assert.Equal(situacao, EstadoInternet.Ler(texto));
        var msg = Protocolo.MontarEstadoInternet(situacao);
        Assert.Equal((byte)TipoMensagem.EstadoInternet, msg[4]);
        Assert.Equal(situacao, Protocolo.LerEstadoInternet(msg.AsSpan(5)));
        Assert.Null(EstadoInternet.Ler("talvez"));
    }

    [Fact]
    public void Argumentos_dos_comandos()
    {
        Assert.Equal("", ArgumentosJogos.Bloquear(false));
        Assert.True(ArgumentosJogos.Ler(ArgumentosJogos.Bloquear(true)).FecharNavegador);
        Assert.Equal(15, ArgumentosJogos.Ler(ArgumentosJogos.Liberar(15)).Minutos);
        Assert.Equal(0, ArgumentosJogos.Ler(ArgumentosJogos.Liberar(0)).Minutos);
        Assert.Equal(ArgumentosJogos.MaximoMinutos, ArgumentosJogos.Ler("minutos=99999").Minutos);
        Assert.Equal(0, ArgumentosJogos.Ler("minutos=abc; lixo").Minutos);
        Assert.True(ArgumentosJogos.Ler(ArgumentosJogos.Config(true)).BloquearAoLigar);
        Assert.False(ArgumentosJogos.Ler(ArgumentosJogos.Config(false)).BloquearAoLigar);
        Assert.Null(ArgumentosJogos.Ler("").BloquearAoLigar);
    }

    [Fact]
    public void Opcoes_do_professor_ficam_guardadas()
    {
        string arquivo = Path.Combine(Path.GetTempPath(), $"cs-jogos-{Guid.NewGuid():N}.json");
        try
        {
            Assert.False(ConfigJogos.Existe(arquivo));
            new ConfigJogos { FecharNavegador = true, BloquearAoLigar = true }.Salvar(arquivo);
            Assert.True(ConfigJogos.Existe(arquivo));
            var c = ConfigJogos.Carregar(arquivo);
            Assert.True(c.FecharNavegador);
            Assert.True(c.BloquearAoLigar);
        }
        finally { File.Delete(arquivo); }
    }

    [Fact]
    public void Jogos_nao_sao_reaplicados_pelo_professor_e_podem_repetir()
    {
        // o PC do aluno guarda a situação; reaplicar fecharia o navegador de novo a cada reconexão
        Assert.False(RegrasDeComando.Restritivo(AcaoComando.BloquearJogos, ""));
        Assert.Null(RegrasDeComando.AssuntoDoEstado(AcaoComando.BloquearJogos));
        Assert.True(RegrasDeComando.PodeRepetir(AcaoComando.BloquearJogos));
        Assert.True(RegrasDeComando.PodeRepetir(AcaoComando.LiberarJogos));
        Assert.Equal("Liberar jogos", RegistroAtividades.NomeDoComando(AcaoComando.LiberarJogos));
        Assert.Equal("por 15 min", RegistroAtividades.DetalheDoComando(AcaoComando.LiberarJogos, ArgumentosJogos.Liberar(15)));
        Assert.Equal("e fechou o navegador", RegistroAtividades.DetalheDoComando(AcaoComando.BloquearJogos, ArgumentosJogos.Bloquear(true)));
    }

    [Fact]
    public void Mensagens_dos_jogos_no_protocolo()
    {
        var msg = Protocolo.MontarEstadoJogos(new EstadoJogos(SituacaoJogos.Liberados, 600));
        Assert.Equal((byte)TipoMensagem.EstadoJogos, msg[4]);
        Assert.NotEqual((byte)TipoMensagem.ConfigJogos, (byte)TipoMensagem.EstadoJogos);
    }

    [Theory]
    [InlineData("Geometry Dash Lite - Play Online - Google Chrome")]
    [InlineData("Geometry Dash v1.4 on Scratch - Pessoal — Microsoft Edge")]
    [InlineData("Slope - Classroom 6x - Google Chrome")]
    [InlineData("Poki - Jogos Online Grátis - Google Chrome")]
    [InlineData("Paciência Spider grátis — Mozilla Firefox")]
    [InlineData("Campo Minado Online - Google Chrome")]
    [InlineData("Roblox - Google Chrome")]
    public void Titulo_da_aba_com_jogo_e_reconhecido(string titulo) => Assert.True(CatalogoJogos.TituloDeJogo(titulo));

    [Theory]
    [InlineData("Google Docs - Redação - Google Chrome")]
    [InlineData("Wordwall - Atividade de Matemática - Microsoft Edge")]
    [InlineData("Scratch - Imagine, Programe, Compartilhe - Google Chrome")]
    [InlineData("YouTube - Google Chrome")]
    [InlineData("Geometria plana – Wikipédia - Google Chrome")]
    [InlineData("Pokémon - Wikipédia - Google Chrome")]
    [InlineData("")]
    [InlineData(null)]
    public void Titulo_comum_nao_e_jogo(string? titulo) => Assert.False(CatalogoJogos.TituloDeJogo(titulo));

    [Theory]
    [InlineData("GeometryDash", true)]
    [InlineData("Geometry Dash", true)]
    [InlineData("GeometryDashLite", true)]
    [InlineData("RobloxPlayerBeta", true)]
    [InlineData("Windows10Universal", true)]
    [InlineData("FiveNightsAtFreddys", true)]
    [InlineData("RobloxStudioBeta", false)]     // usado em aula de programação
    [InlineData("Minecraft.Education", false)]  // usado em aula
    [InlineData("chrome", false)]
    [InlineData("WINWORD", false)]
    [InlineData("ControleSala.Agente", false)]
    [InlineData("", false)]
    public void Programa_de_jogo_pelo_nome(string nome, bool jogo) => Assert.Equal(jogo, CatalogoJogos.ProgramaDeJogo(nome));

    static bool NadaBloqueado(string _) => false;
    static bool TudoBloqueado(string _) => true;

    [Fact]
    public void Aba_de_jogo_em_site_bloqueado_e_recarregada_para_dar_erro()
    {
        var r = AbaDeJogo.Decidir("geodash.org/play", "Geometry Dash - Google Chrome", TudoBloqueado);
        Assert.Equal(AbaDeJogo.Acao.Recarregar, r.Acao);
        Assert.Equal("geodash.org", r.Host);
    }

    [Fact]
    public void Aba_de_jogo_em_site_novo_bloqueia_o_endereco_e_recarrega()
    {
        var r = AbaDeJogo.Decidir("https://www.cubitalife.com/jogo", "Geometry Dash Lite - Google Chrome", NadaBloqueado);
        Assert.Equal(AbaDeJogo.Acao.BloquearERecarregar, r.Acao);
        Assert.Equal("cubitalife.com", r.Host);
    }

    [Fact]
    public void Pagina_de_erro_nao_e_recarregada_de_novo()
    {
        Assert.Equal(AbaDeJogo.Acao.Nada, AbaDeJogo.Decidir("geodash.org", "geodash.org - Google Chrome", TudoBloqueado).Acao);
        Assert.True(AbaDeJogo.PaginaDeErro("www.geodash.org — Mozilla Firefox", "geodash.org"));
        Assert.False(AbaDeJogo.PaginaDeErro("Geometry Dash Lite - Google Chrome", "geodash.org"));
    }

    [Theory]
    [InlineData("google.com/search?q=geometry+dash", "geometry dash - Pesquisa Google - Google Chrome")]
    [InlineData("youtube.com/watch?v=abc", "Geometry Dash nível impossível - YouTube - Google Chrome")]
    [InlineData("pt.wikipedia.org/wiki/Geometry_Dash", "Geometry Dash – Wikipédia - Google Chrome")]
    [InlineData("scratch.mit.edu/projects/123", "Meu projeto - Scratch")]  // título sem jogo nem chega aqui, mas não fecha
    public void Busca_video_e_enciclopedia_com_nome_de_jogo_nao_sao_tocados(string endereco, string titulo)
    {
        var acao = AbaDeJogo.Decidir(endereco, titulo, NadaBloqueado).Acao;
        Assert.True(acao is AbaDeJogo.Acao.Nada or AbaDeJogo.Acao.Fechar);
        if (!endereco.StartsWith("scratch")) Assert.Equal(AbaDeJogo.Acao.Nada, acao);
    }

    [Theory]
    [InlineData("sites.google.com/view/drive-m-7-home/new-games/geometry-dash")]
    [InlineData("scratch.mit.edu/projects/105500895")]
    public void Jogo_dentro_do_google_sites_ou_do_scratch_fecha_a_janela(string endereco) =>
        Assert.Equal(AbaDeJogo.Acao.Fechar, AbaDeJogo.Decidir(endereco, "Geometry Dash - Google Chrome", NadaBloqueado).Acao);

    [Fact]
    public void Extensao_de_jogo_e_desativada()
    {
        var r = AbaDeJogo.Decidir("chrome-extension://abcdefghijklmnopabcdefghijklmnop/index.html", "Geometry Dash Unblocked", NadaBloqueado);
        Assert.Equal(AbaDeJogo.Acao.BloquearExtensao, r.Acao);
        Assert.Equal("abcdefghijklmnopabcdefghijklmnop", r.Extensao);
        Assert.Equal(AbaDeJogo.Acao.BloquearExtensao, AbaDeJogo.Decidir("extension://abcdefghijklmnopabcdefghijklmnop/a.html", "Roblox", NadaBloqueado).Acao);
    }

    [Fact]
    public void Sem_endereco_firefox_por_exemplo_fecha_a_janela() =>
        Assert.Equal(AbaDeJogo.Acao.Fechar, AbaDeJogo.Decidir(null, "Geometry Dash — Mozilla Firefox", NadaBloqueado).Acao);

    [Fact]
    public void Lojas_de_extensoes_entram_no_bloqueio_e_nao_sao_sites_comuns_da_escola()
    {
        Assert.Contains("chromewebstore.google.com", AbaDeJogo.LojasDeExtensoes);
        foreach (var e in CatalogoJogos.Educativos) Assert.DoesNotContain(e, AbaDeJogo.LojasDeExtensoes);
    }

    [Fact]
    public void Site_de_jogo_da_lista_dentro_de_portal_comum_tambem_recarrega()
    {
        // jogos.uol.com.br está na lista, mesmo sendo do UOL (que é um site comum)
        Assert.Equal(AbaDeJogo.Acao.Recarregar, AbaDeJogo.Decidir("jogos.uol.com.br/x", "Jogo - Google Chrome", TudoBloqueado).Acao);
        // título sem nome de jogo, mas site de jogo da lista (o thefenomeno.com continua rodando sem internet)
        Assert.Equal(AbaDeJogo.Acao.Recarregar,
            AbaDeJogo.Decidir("www.thefenomeno.com", "THE FENÔMENO — Simulador de Carreira no Futebol | thefenomeno.com - Google Chrome", TudoBloqueado).Acao);
    }
}
