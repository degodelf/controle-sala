using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using ControleSala.Comum;

namespace ControleSala.Professor;

public partial class MainWindow : Window
{
    readonly RepositorioSala _sala = new();
    readonly ObservableCollection<TileVm> _tiles = [];
    readonly Dictionary<ConexaoComputador, JanelaTelaCheia> _telasAbertas = [];
    readonly RepositorioAtalhos _atalhos = new();
    string _ultimoTextoEstado = "";

    public MainWindow()
    {
        InitializeComponent();
        // Clique no vazio da grade: ouvido mesmo se a área de rolagem já tratou o clique (senão ele nunca chega).
        AreaGrade.AddHandler(MouseLeftButtonDownEvent, new MouseButtonEventHandler(Fundo_MouseDown), handledEventsToo: true);
        TextoCreditos.Text = Creditos.LinhaComVersao(Versoes.Atual);
        MostrarProfessor();
        MostrarSala();
        AtualizarAgendaLimpeza();
        AtualizarOpcoesJogos();
        Grade.ItemsSource = _tiles;
        ReconstruirGrade();
        CompositionTarget.Rendering += AoRenderizar;
        if (!App.Capturando)   // na captura de telas não busca atualização nem mexe no marcador/pendentes
        {
            IniciarAutoAtualizacao();
            MostrarConclusaoAtualizacao();
            _ = VerificarAtualizacaoAsync(abrirAviso: true);
            _ = VigiarEnderecosAsync();
        }
    }

    // --- Relatórios de limpeza: o aviso discreto fica na barra de status até o professor abrir ---

    readonly RepositorioRelatorios _relatorios = new();
    RelatorioLimpeza? _relatorioNovo;

    void RegistrarLimpeza(TileVm t, ResultadoLimpeza limpeza)
    {
        var relatorio = _relatorios.Registrar(t.Nome, limpeza, Sessao.Sala?.Escola ?? "", Sessao.Sala?.Sala ?? "");
        if (relatorio == null) return;
        _relatorioNovo = relatorio;
        string pcs = relatorio.Linhas.Count == 1 ? "1 PC" : $"{relatorio.Linhas.Count} PCs";
        string aviso = relatorio.ComProblema == 0 ? "" : $", {relatorio.ComProblema} não limpou";
        TextoRelatorio.Text = $"Limpeza de {relatorio.Inicio.ToLocalTime():HH:mm}: {RelatorioLimpeza.EmGb(relatorio.Bytes)} em {pcs}{aviso}. Ver relatório";
        TextoRelatorio.Visibility = Visibility.Visible;
    }

    void TextoRelatorio_Click(object sender, MouseButtonEventArgs e)
    {
        if (_relatorioNovo is { } relatorio) JanelaRelatorios.AbrirNoNavegador(_relatorios.CaminhoHtml(relatorio));
        TextoRelatorio.Visibility = Visibility.Collapsed;
    }

    void MenuRelatorios_Click(object sender, RoutedEventArgs e) => new JanelaRelatorios(_relatorios) { Owner = this }.ShowDialog();

    /// <summary>Abre, logo abaixo do botão da barra, o menu dele (Internet, Som, Ligar e desligar, Limpeza).</summary>
    void MenuDaBarra_Click(object sender, RoutedEventArgs e)
    {
        var botao = (System.Windows.Controls.Button)sender;
        botao.ContextMenu.PlacementTarget = botao;
        botao.ContextMenu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
        botao.ContextMenu.IsOpen = true;
    }

    void MenuDefender_Click(object sender, RoutedEventArgs e) => new JanelaDefender(Conexoes) { Owner = this }.ShowDialog();

    void MenuRegras_Click(object sender, RoutedEventArgs e) =>
        new JanelaRegrasDeUso(pedirAceite: false) { Owner = this, WindowStartupLocation = WindowStartupLocation.CenterOwner }.ShowDialog();

    void MenuAtividades_Click(object sender, RoutedEventArgs e) => new JanelaAtividades { Owner = this }.ShowDialog();

    /// <summary>
    /// Junta num .zip na Área de Trabalho o diagnóstico de cada PC online (logs do agente e do serviço, rede, eventos do Windows)
    /// e o diário de quedas deste PC. É o que mostra por que uma conexão cai, sem precisar ir PC por PC.
    /// </summary>
    async void ColetarDiagnostico_Click(object sender, RoutedEventArgs e)
    {
        if (_tiles.Count == 0) { MostrarAviso("Não há computadores na sala."); return; }
        MostrarAviso($"Coletando o diagnóstico de {_tiles.Count} computadores (até 30 segundos)...");
        Cursor = Cursors.Wait;
        try
        {
            var (zip, faltaram) = await DiagnosticoSala.ColetarAsync(_tiles.Select(t => t.Conexao).ToList());
            Sessao.Registrar("Coletou o diagnóstico da sala");
            MostrarAviso($"Diagnóstico salvo na Área de Trabalho: {System.IO.Path.GetFileName(zip)} ✓");
            string aviso = faltaram.Count == 0 ? "" : $"\n\nSem diagnóstico (offline ou versão antiga): {string.Join(", ", faltaram)}.";
            MessageBox.Show(this, $"O diagnóstico foi salvo na Área de Trabalho:\n{zip}{aviso}\n\nMande esse arquivo para análise. Ele não tem nada dos alunos: só horários, endereços e eventos do Windows.",
                "Diagnóstico da sala", MessageBoxButton.OK, MessageBoxImage.Information);
            try { System.Diagnostics.Process.Start("explorer.exe", $"/select,\"{zip}\""); } catch (Exception) { }
        }
        catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, $"Não foi possível salvar o diagnóstico: {ex.Message}", "Diagnóstico da sala", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally { Cursor = null; }
    }

    /// <summary>Tempo para as telas conectarem antes de abrir o aviso de versão nova no meio da tela.</summary>
    static readonly TimeSpan EsperaAvisoVersao = TimeSpan.FromSeconds(15);

    AtualizacaoDisponivel? _novaVersao;
    bool _avisouVersaoNova;
    readonly CancellationTokenSource _fimDasVigias = new();

    // --- Atualização online (aviso central, auto-update dos alunos, aviso de "concluído") ---

    AutoAtualizadorAlunos? _auto;
    DispatcherTimer? _relogioAuto;
    DispatcherTimer? _relogioAviso;
    DispatcherTimer? _relogioVersao;

    void IniciarAutoAtualizacao()
    {
        _auto = new AutoAtualizadorAlunos(() => Conexoes, MostrarAviso);
        _ = _auto.RetomarAsync();   // retoma uma atualização pendente (PCs que estavam desligados)
        _relogioAuto = new DispatcherTimer { Interval = TimeSpan.FromSeconds(6) };
        _relogioAuto.Tick += (_, _) => _auto?.Verificar();
        _relogioAuto.Start();
        // Programa aberto por muito tempo: a faixa do topo acompanha a última versão sem interromper a aula.
        _relogioVersao = new DispatcherTimer { Interval = TimeSpan.FromHours(1) };
        _relogioVersao.Tick += (_, _) => _ = VerificarAtualizacaoAsync(abrirAviso: false);
        _relogioVersao.Start();
    }

    /// <summary>
    /// Ouve os anúncios dos agentes. Um PC conferido com a chave da sala entra na lista ou vai para o endereço certo, mesmo que os
    /// PCs tenham trocado de IP entre si. PC que ainda não assina o anúncio só tem o endereço corrigido se estiver offline.
    /// </summary>
    async Task VigiarEnderecosAsync()
    {
        while (!_fimDasVigias.IsCancellationRequested)
        {
            try
            {
                await Descoberta.EscutarAsync(AoOuvirAgente, ct: _fimDasVigias.Token);
            }
            catch (Exception e) when (e is System.Net.Sockets.SocketException or System.IO.IOException or UnauthorizedAccessException)
            {
                try { await Task.Delay(TimeSpan.FromSeconds(10), _fimDasVigias.Token); }
                catch (OperationCanceledException) { }
            }
        }
    }

    readonly HashSet<string> _avisadosNomeRepetido = [];
    readonly Dictionary<(string, int), Ouvido> _ouvidos = [];
    readonly Dictionary<(string, int), DateTime> _conferidoEm = [];
    static readonly TimeSpan EntreConferencias = TimeSpan.FromSeconds(3);

    /// <summary>
    /// Endereço calado por este tempo: o PC saiu dali. Os PCs se anunciam a cada 3 s, então aviso perdido na rede não engana,
    /// e o atraso só existe para quem troca de IP ligado (quem liga já com IP novo é corrigido no primeiro aviso).
    /// </summary>
    static readonly TimeSpan TempoDeOuvido = TimeSpan.FromSeconds(15);

    sealed record Ouvido(string Nome, DateTime Primeira, DateTime Ultima);

    void AoOuvirAgente(AgenteEncontrado achado)
    {
        if (achado.Etiqueta.Length == 0)   // PC ainda sem a versão que assina o anúncio
        {
            CorrigirEndereco(achado);
            return;
        }
        if (!Descoberta.DaSala(achado, Sessao.Sala?.Chave)) return;   // outro laboratório da mesma rede

        var agora = DateTime.UtcNow;
        var lugar = (achado.Endereco, achado.Porta);
        var primeira = _ouvidos.TryGetValue(lugar, out var antes) && antes.Nome == achado.Nome && agora - antes.Ultima < TempoDeOuvido
            ? antes.Primeira : agora;
        _ouvidos[lugar] = new Ouvido(achado.Nome, primeira, agora);

        // Com outra janela aberta (Computadores, Procurar...), o PC novo espera: ela mostra uma cópia da lista, e ele anuncia de novo em 3 s.
        if (_sala.QuerMudar(achado, NomeOuvidoNoEndereco) || (OwnedWindows.Count == 0 && _sala.PodeEntrarDaRede(achado)))
        {
            _ = ConferirEMudarAsync(achado);
            return;
        }
        _sala.Aprender(achado);

        // Só avisa depois de um tempo: um PC que acabou de mudar de IP também parece repetido por alguns segundos.
        if (OwnedWindows.Count == 0 && agora - primeira > TempoDeOuvido && _sala.NomeRepetido(achado) && _avisadosNomeRepetido.Add(achado.Endereco))
            MostrarAviso($"Outro computador ({achado.Endereco}) também se chama {achado.Nome}. Adicione em Computadores > Procurar na rede e renomeie.");
    }

    /// <summary>A lista só muda se quem está no endereço anunciado provar que tem a chave da sala e disser o mesmo nome.</summary>
    async Task ConferirEMudarAsync(AgenteEncontrado achado)
    {
        var lugar = (achado.Endereco, achado.Porta);
        var agora = DateTime.UtcNow;
        if (_conferidoEm.TryGetValue(lugar, out var quando) && agora - quando < EntreConferencias) return;
        _conferidoEm[lugar] = agora;
        if (Sessao.Sala?.Chave is not { } chave || !await ConferenciaDeAgente.ConfirmaAsync(achado, chave)) return;

        foreach (var computador in _sala.Reorganizar(achado, NomeOuvidoNoEndereco))
        {
            if (_tiles.FirstOrDefault(t => t.Conexao.Dados == computador) is not { } tile) continue;
            tile.AtualizarDados();
            tile.Conexao.Reconectar();
            MostrarAviso($"{computador.Nome}: endereço atualizado para {computador.Endereco} ✓");
        }
        if (OwnedWindows.Count == 0 && _sala.AdicionarDaRede(achado) is { } novo)
        {
            ReconstruirGrade();
            MostrarAviso($"{novo.Nome} entrou na sala ✓");
        }
    }

    string? NomeOuvidoNoEndereco(ComputadorSala computador) =>
        _ouvidos.TryGetValue((computador.Endereco, computador.Porta), out var ouvido) && DateTime.UtcNow - ouvido.Ultima < TempoDeOuvido
            ? ouvido.Nome : null;

    void CorrigirEndereco(AgenteEncontrado achado)
    {
        if (_sala.MudouDeEndereco(achado) is not { } computador) return;
        var tile = _tiles.FirstOrDefault(t => t.Conexao.Dados == computador);
        if (tile == null || tile.Conexao.Estado == EstadoConexao.Online) return;
        _sala.DefinirEndereco(computador, achado.Endereco);
        tile.AtualizarDados();
        tile.Conexao.Reconectar();
        MostrarAviso($"{computador.Nome}: endereço atualizado para {achado.Endereco} ✓");
    }

    /// <summary>Ao reabrir depois de instalar a atualização deste PC: confirma na barra de status.</summary>
    void MostrarConclusaoAtualizacao()
    {
        if (Atualizacoes.ConsumirMarcador() is { } alvo && alvo == Versoes.Atual)
            MostrarAviso($"ControleSala atualizado para a versão {alvo} com sucesso ✓");
    }

    /// <summary>Mostra um aviso curto na barra de status (some sozinho depois de alguns segundos).</summary>
    void MostrarAviso(string texto)
    {
        TextoAviso.Text = texto;
        TextoAviso.Visibility = Visibility.Visible;
        _relogioAviso?.Stop();
        _relogioAviso = new DispatcherTimer { Interval = TimeSpan.FromSeconds(12) };
        _relogioAviso.Tick += (_, _) =>
        {
            _relogioAviso?.Stop();
            TextoAviso.Visibility = Visibility.Collapsed;
        };
        _relogioAviso.Start();
    }

    /// <summary>Checa o GitHub, sem travar nada, e mostra o aviso se houver versão nova.</summary>
    async Task VerificarAtualizacaoAsync(bool abrirAviso)
    {
        var espera = Task.Delay(abrirAviso ? EsperaAvisoVersao : TimeSpan.Zero);
        var nova = await VerificadorAtualizacao.VerificarAsync(Versoes.Atual);
        if (nova == null) return;
        _novaVersao = nova;
        TextoBanner.Text = $"Nova versão disponível: {nova.Versao} (você tem a {Versoes.Atual}).";
        BannerAtualizacao.Visibility = Visibility.Visible;
        if (!abrirAviso) return;

        await espera;
        while (OwnedWindows.Count > 0 && IsVisible)   // não abre por cima de outra janela
            await Task.Delay(TimeSpan.FromSeconds(1));
        // Só uma vez por abertura do programa, e não insiste se o professor já resolveu pela faixa do topo.
        if (!_avisouVersaoNova && IsVisible) AbrirJanelaNovaVersao(nova);
    }

    void AbrirJanelaNovaVersao(AtualizacaoDisponivel nova)
    {
        _avisouVersaoNova = true;
        new JanelaNovaVersao(nova, Conexoes, _auto) { Owner = this }.ShowDialog();
    }

    /// <summary>Só para a ferramenta de captura: força o aviso de versão nova.</summary>
    internal void MostrarAvisoVersaoParaTeste(AtualizacaoDisponivel nova)
    {
        _novaVersao = nova;
        TextoBanner.Text = $"Nova versão disponível: {nova.Versao} (você tem a {Versoes.Atual}).";
        BannerAtualizacao.Visibility = Visibility.Visible;
    }

    /// <summary>Só para a ferramenta de captura: a sala com todos online e telas inventadas, para prints sem a tela de nenhum aluno.</summary>
    internal void MostrarExemploParaTeste()
    {
        CompositionTarget.Rendering -= AoRenderizar;
        DeslizeTamanho.Value = 210;
        for (int i = 0; i < _tiles.Count; i++) _tiles[i].MostrarExemplo(i);
        TextoEstado.Text = $"{_tiles.Count} de {_tiles.Count} online";
    }

    /// <summary>Só para a ferramenta de captura: marca 3 PCs, "clica" num ponto vazio da grade e diz quantos ficaram marcados.</summary>
    internal string TestarCliqueNoVazioParaTeste()
    {
        UpdateLayout();
        SelecionarParaTeste(3);
        int antes = _tiles.Count(t => t.Selecionado);
        var ponto = new Point(AreaGrade.ActualWidth - 30, AreaGrade.ActualHeight - 30); // canto vazio, abaixo e à direita dos PCs
        var alvo = AreaGrade.InputHitTest(ponto) as UIElement ?? AreaGrade;
        alvo.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left)
            { RoutedEvent = Mouse.MouseDownEvent, Source = alvo });
        bool marcadoDepoisDoDown = _tiles.Any(t => t.Selecionado);
        Area_MouseUp(AreaGrade, new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left)
            { RoutedEvent = Mouse.MouseUpEvent });
        int depois = _tiles.Count(t => t.Selecionado);

        // Clique num PC continua marcando só ele.
        var tile = _tiles.Count > 1 ? Grade.ItemContainerGenerator.ContainerFromIndex(1) as FrameworkElement : null;
        var noPc = tile == null ? null : VisualTreeHelper.HitTest(tile, new Point(20, 20))?.VisualHit as UIElement;
        noPc?.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left)
            { RoutedEvent = Mouse.MouseDownEvent, Source = noPc });
        int aposPc = _tiles.Count(t => t.Selecionado);
        return $"alvo do clique vazio: {alvo.GetType().Name}; marcados antes: {antes}; depois do clique no vazio: {depois}" +
               $" (ainda marcado no meio do clique: {marcadoDepoisDoDown}); depois de clicar no 2º PC: {aposPc}";
    }

    /// <summary>Só para a ferramenta de captura: marca os primeiros computadores, para conferir o visual da seleção.</summary>
    internal void SelecionarParaTeste(int quantidade)
    {
        for (int i = 0; i < _tiles.Count && i < quantidade; i++) _tiles[i].Selecionado = true;
        AtualizarContagemSelecao();
    }

    void BannerAtualizacao_Click(object sender, MouseButtonEventArgs e)
    {
        if (_novaVersao is { } nova) AbrirJanelaNovaVersao(nova);
    }

    void DispensarBanner_Click(object sender, RoutedEventArgs e)
    {
        BannerAtualizacao.Visibility = Visibility.Collapsed;
        _avisouVersaoNova = true; // dispensou a faixa: o aviso no meio da tela também não abre
        e.Handled = true; // não deixa o clique abrir a janela também
    }

    /// <summary>Faz a grade refletir a lista da sala: conexões novas para quem chegou, fecha as de quem saiu.</summary>
    void ReconstruirGrade()
    {
        var porDados = _tiles.ToDictionary(t => t.Conexao.Dados);
        var novos = new List<TileVm>();
        foreach (var c in _sala.Computadores)
        {
            if (porDados.Remove(c, out var existente))
            {
                existente.AtualizarDados(); // reflete um rename (ex.: renumerar) sem recriar a conexão
                novos.Add(existente);
            }
            else
                novos.Add(new TileVm(new ConexaoComputador(c, Sessao.Sala?.Chave)) { Largura = DeslizeTamanho.Value });
        }
        foreach (var sobrou in porDados.Values)
        {
            if (_telasAbertas.TryGetValue(sobrou.Conexao, out var tela)) tela.Close();
            sobrou.Conexao.Dispose();
        }
        _tiles.Clear();
        foreach (var t in novos) _tiles.Add(t);
        TextoVazio.Visibility = _tiles.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        TextoVazio.Text = Sessao.Sala == null
            ? "A sala ainda não foi criada.\nAbra o menu Sala, clique em \"Sala...\" e crie a sala para gerar a chave."
            : "Nenhum computador na sala ainda.\nInstale o ControleSala nos PCs dos alunos com a chave da sala: eles aparecem aqui sozinhos.";
    }

    /// <summary>Abre a janela da sala e, se a chave mudou, reconecta tudo com a chave nova.</summary>
    public void AbrirSala()
    {
        string? antes = Sessao.Sala?.Impressao();
        new JanelaSala { Owner = this }.ShowDialog();
        MostrarSala();
        if (Sessao.Sala?.Impressao() == antes) return;
        foreach (var t in _tiles) { if (_telasAbertas.TryGetValue(t.Conexao, out var tela)) tela.Close(); t.Conexao.Dispose(); }
        _tiles.Clear();
        ReconstruirGrade();
    }

    void MostrarSala() =>
        TextoSala.Text = Sessao.Sala is { } s ? $"{s.Sala} — {s.Escola}" : "Sala não criada";

    void BotaoSala_Click(object sender, RoutedEventArgs e) => AbrirSala();

    void MenuSair_Click(object sender, RoutedEventArgs e) => Close();

    void MenuProcurar_Click(object sender, RoutedEventArgs e)
    {
        new JanelaComputadores(_sala, abrirProcurar: true) { Owner = this }.ShowDialog();
        ReconstruirGrade();
    }

    void BotaoTema_Click(object sender, RoutedEventArgs e) => Tema.Alternar();

    void BotaoEnviarArquivos_Click(object sender, RoutedEventArgs e)
        => new JanelaEnviarArquivos(AlvosArquivos()) { Owner = this }.ShowDialog();

    List<ConexaoComputador> Conexoes => _tiles.Select(t => t.Conexao).ToList();

    void AtualizarAlunos_Click(object sender, RoutedEventArgs e)
        => new JanelaAtualizarAlunos(Conexoes) { Owner = this }.ShowDialog();

    void TextoDesatualizados_Click(object sender, MouseButtonEventArgs e) => AtualizarAlunos_Click(sender, e);

    // --- Comandos ---
    // Com computadores marcados na grade: agem DIRETO nos marcados (sem reabrir a escolha de PCs).
    // Os que pedem um texto (link, mensagem, programa) só pedem o texto — a lista de PCs fica escondida.
    // Sem nada marcado: abrem a janela com a lista, como antes.

    bool HaSelecao => _tiles.Any(t => t.Selecionado);

    /// <summary>Conexões marcadas na grade (mesmo as offline; a janela/execução ignora as que não estão online).</summary>
    List<ConexaoComputador> SelecaoConexoes() => _tiles.Where(t => t.Selecionado).Select(t => t.Conexao).ToList();

    /// <summary>Comando que precisa de um texto/opção: com seleção, só pede o texto (lista de PCs escondida); senão, mostra a lista.</summary>
    void AbrirComando(AcaoComando acao, string titulo, string? rotulo, Func<string, (bool, string)>? validar, IReadOnlyList<JanelaComando.Opcao>? opcoes = null)
    {
        var janela = HaSelecao
            ? new JanelaComando(SelecaoConexoes(), acao, titulo, rotulo, validar, opcoes, ocultarLista: true)
            : new JanelaComando(Conexoes, acao, titulo, rotulo, validar, opcoes, preMarcar: PreMarca());
        janela.Owner = this;
        janela.ShowDialog();
    }

    /// <summary>Comando sem texto: com seleção, envia direto (confirma antes se for sério); senão abre a janela para escolher os PCs.</summary>
    void Comando(AcaoComando acao, string titulo, string argumento = "", string? confirmar = null)
    {
        if (HaSelecao) { ExecutarDireto(acao, argumento, titulo, confirmar); return; }
        new JanelaComando(Conexoes, acao, titulo, null, _ => (true, argumento), preMarcar: PreMarca())
        { Owner = this, ConfirmacaoAntesDeEnviar = confirmar }.ShowDialog();
    }

    /// <summary>
    /// Envia o comando aos marcados que estão online (ou reconectando: o envio espera eles voltarem) e avisa o resultado na
    /// barra de status, dizendo em quais não chegou.
    /// </summary>
    async void ExecutarDireto(AcaoComando acao, string argumento, string nomeComando, string? confirmar)
    {
        var alvos = _tiles.Where(t => t.Selecionado && t.Conexao.Estado != EstadoConexao.Offline).Select(t => t.Conexao).ToList();
        if (alvos.Count == 0) { MostrarAviso("Nenhum computador selecionado está online."); return; }
        if (confirmar != null &&
            MessageBox.Show(this, $"{confirmar}\n\nComputadores selecionados: {alvos.Count}.", nomeComando,
                MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes)
            return;

        MostrarAviso($"{nomeComando}: enviando a {alvos.Count}...");
        var falharam = new System.Collections.Concurrent.ConcurrentBag<string>();
        await Task.WhenAll(alvos.Select(async c =>
        {
            try { var (ok, _) = await c.EnviarComandoAsync(acao, argumento, CancellationToken.None); if (!ok) falharam.Add(c.Dados.Nome); }
            catch { falharam.Add(c.Dados.Nome); }
        }));
        MostrarAviso(RegrasDeComando.ResumoDoEnvio(nomeComando, alvos.Count, falharam));
    }

    void ComandoLink_Click(object sender, RoutedEventArgs e)
        => AbrirComando(AcaoComando.AbrirLink, "Abrir link nos computadores", "Endereço do site (ex.: www.escola.edu.br)",
            texto => Links.Validar(texto, out var url) is { } erro ? (false, erro) : (true, url));

    void ComandoMensagem_Click(object sender, RoutedEventArgs e)
        => AbrirComando(AcaoComando.Mensagem, "Enviar mensagem aos alunos", "Mensagem que aparece na tela do aluno",
            texto => string.IsNullOrWhiteSpace(texto) ? (false, "Digite a mensagem.") : (true, texto.Trim()));

    void ComandoBloquear_Click(object sender, RoutedEventArgs e)
        => Comando(AcaoComando.BloquearTela, "Bloquear tela");

    void ComandoDesbloquear_Click(object sender, RoutedEventArgs e)
        => Comando(AcaoComando.DesbloquearTela, "Desbloquear tela");

    void ComandoAbrirPrograma_Click(object sender, RoutedEventArgs e)
    {
        var lista = Programas.Carregar();
        if (lista.Count == 0) { MessageBox.Show(this, "Cadastre ao menos um programa em \"Programas permitidos...\".", "Abrir programa", MessageBoxButton.OK, MessageBoxImage.Information); return; }
        AbrirComando(AcaoComando.AbrirPrograma, "Abrir programa nos computadores", "Programa", _ => (true, ""),
            lista.Select(p => new JanelaComando.Opcao(p.Nome, p.Comando)).ToList());
    }

    void ComandoFecharPrograma_Click(object sender, RoutedEventArgs e)
    {
        var lista = Programas.Carregar();
        if (lista.Count == 0) { MessageBox.Show(this, "Cadastre ao menos um programa em \"Programas permitidos...\".", "Fechar programa", MessageBoxButton.OK, MessageBoxImage.Information); return; }
        AbrirComando(AcaoComando.FecharPrograma, "Fechar programa nos computadores", "Programa", _ => (true, ""),
            lista.Select(p => new JanelaComando.Opcao(p.Nome, p.NomeProcesso)).ToList());
    }

    void GerenciarProgramas_Click(object sender, RoutedEventArgs e)
        => new JanelaProgramas { Owner = this }.ShowDialog();

    void ComandoIniciarApp_Click(object sender, RoutedEventArgs e)
        => AbrirComando(AcaoComando.IniciarAplicativo, "Iniciar aplicativo ou comando",
            "Programa ou comando (ex.: winword · winword C:\\arquivo.docx · cmd /c ...)",
            texto => string.IsNullOrWhiteSpace(texto) ? (false, "Digite o programa ou comando.") : (true, texto.Trim()));

    void ComandoDesligar_Click(object sender, RoutedEventArgs e)
        => Comando(AcaoComando.Desligar, "Desligar os computadores",
            confirmar: "Desligar os computadores selecionados agora? Eles desligam na hora, sem contagem: o que o aluno não salvou será perdido.");

    void ComandoReiniciar_Click(object sender, RoutedEventArgs e)
        => Comando(AcaoComando.Reiniciar, "Reiniciar os computadores",
            confirmar: "Reiniciar os computadores selecionados agora? Eles reiniciam na hora, sem contagem: o que o aluno não salvou será perdido.");

    void ComandoLogoff_Click(object sender, RoutedEventArgs e)
        => Comando(AcaoComando.Logoff, "Encerrar a sessão (logoff)",
            confirmar: "Encerrar a sessão dos computadores selecionados? Os alunos verão um aviso de 20 segundos antes.");

    /// <summary>Tela preta por o PC ter perdido o monitor: reinicia o vídeo dele (como Win + Ctrl + Shift + B), sem reiniciar o PC.</summary>
    void ReativarTela_Click(object sender, RoutedEventArgs e)
        => Comando(AcaoComando.ReativarTela, "Reativar a tela");

    void ComandoSilenciar_Click(object sender, RoutedEventArgs e)
        => Comando(AcaoComando.Silenciar, "Silenciar o som", "1");

    void ComandoReativarSom_Click(object sender, RoutedEventArgs e)
        => Comando(AcaoComando.Silenciar, "Reativar o som", "0");

    /// <summary>Com PCs marcados na grade (ou botão direito num PC): manda o sinal de ligar direto. Sem seleção: abre a janela.</summary>
    void WakeOnLan_Click(object sender, RoutedEventArgs e)
    {
        if (!HaSelecao) { new JanelaWakeOnLan(_sala) { Owner = this }.ShowDialog(); return; }
        var marcados = _tiles.Where(t => t.Selecionado).ToList();
        var semMac = new List<string>();
        int enviados = 0, jaLigados = 0;
        foreach (var t in marcados)
        {
            if (t.Conexao.Estado == EstadoConexao.Online && t.Conexao.DesligamentoAtual == Desligamento.Nenhum) { jaLigados++; continue; }
            if (t.Conexao.Dados.Mac is not { } mac || !WakeOnLan.EhValido(mac)) { semMac.Add(t.Nome); continue; }
            try
            {
                // Também direto no último IP do aluno, caso a rede bloqueie o broadcast.
                System.Net.IPAddress.TryParse(t.Conexao.Dados.Endereco, out var ip);
                WakeOnLan.Enviar(mac, ip);
                enviados++;
            }
            catch (Exception ex) when (ex is System.Net.Sockets.SocketException or ArgumentException) { semMac.Add(t.Nome); }
        }
        Sessao.Registrar("Ligar (Wake-on-LAN)", string.Join(", ", marcados.Select(t => t.Nome)));
        var partes = new List<string>();
        if (enviados > 0) partes.Add($"sinal de ligar enviado a {enviados} computador{(enviados == 1 ? "" : "es")} (pode levar alguns segundos)");
        if (jaLigados > 0) partes.Add($"{jaLigados} já {(jaLigados == 1 ? "está ligado" : "estão ligados")}");
        if (semMac.Count > 0) partes.Add($"sem endereço de rede ainda (precisa ter ficado online uma vez): {string.Join(", ", semMac)}");
        MostrarAviso("Ligar: " + string.Join("; ", partes) + ".");
    }

    void BloquearInternet_Click(object sender, RoutedEventArgs e)
        => Comando(AcaoComando.BloquearInternet, "Bloquear TODA a internet",
            confirmar: "Bloquear toda a internet nos computadores selecionados? A rede local (e o ControleSala) continua funcionando. Use \"Liberar a internet\" para desfazer.");

    void BloquearSites_Click(object sender, RoutedEventArgs e)
    {
        var sites = Sites.Carregar();
        // Cada site do catálogo vai com todos os endereços dele (YouTube: youtube.com, youtu.be, googlevideo.com...).
        var enderecos = CatalogoSites.Expandir(sites);
        if (enderecos.Count == 0) { MessageBox.Show(this, "Cadastre os sites em \"Sites bloqueados...\" primeiro.", "Bloquear sites", MessageBoxButton.OK, MessageBoxImage.Information); return; }
        Comando(AcaoComando.BloquearInternet, $"Bloquear {sites.Count} site(s)", string.Join(",", enderecos));
    }

    void LiberarInternet_Click(object sender, RoutedEventArgs e)
        => Comando(AcaoComando.LiberarInternet, "Liberar a internet");

    void GerenciarSites_Click(object sender, RoutedEventArgs e)
        => new JanelaSites { Owner = this }.ShowDialog();

    // ---------- jogos ----------

    void BloquearJogos_Click(object sender, RoutedEventArgs e)
    {
        bool navegador = ConfigJogos.Carregar().FecharNavegador;
        Comando(AcaoComando.BloquearJogos, "Bloquear jogos", ArgumentosJogos.Bloquear(navegador),
            confirmar: navegador ? "Bloquear os jogos e PARAR O JOGO aberto nos computadores selecionados? A página do jogo passa a dar erro, igual aos sites bloqueados; o resto do navegador continua. Quem não estiver jogando não perde nada." : null);
    }

    void LiberarJogos_Click(object sender, RoutedEventArgs e)
        => Comando(AcaoComando.LiberarJogos, "Liberar jogos");

    /// <summary>"Liberar por 10/15/30 minutos": o número está no Tag do item. O PC do aluno volta a bloquear sozinho.</summary>
    void LiberarJogosPorTempo_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: string texto } || !int.TryParse(texto, out int minutos)) return;
        Comando(AcaoComando.LiberarJogos, $"Liberar jogos por {minutos} min", ArgumentosJogos.Liberar(minutos));
    }

    void OpcaoFecharNavegador_Click(object sender, RoutedEventArgs e)
    {
        var c = ConfigJogos.Carregar();
        c.FecharNavegador = (sender as System.Windows.Controls.MenuItem)?.IsChecked ?? !c.FecharNavegador;
        c.Salvar();
        AtualizarOpcoesJogos();
        MostrarAviso(c.FecharNavegador ? "Ao bloquear os jogos, o jogo aberto no navegador para: a página dá erro (e continua assim enquanto estiverem bloqueados)." : "Ao bloquear os jogos, o jogo que já estiver aberto no navegador não é parado.");
    }

    void OpcaoBloquearAoLigar_Click(object sender, RoutedEventArgs e)
    {
        var c = ConfigJogos.Carregar();
        c.BloquearAoLigar = (sender as System.Windows.Controls.MenuItem)?.IsChecked ?? !c.BloquearAoLigar;
        c.Salvar();
        AtualizarOpcoesJogos();
        foreach (var t in _tiles.Where(t => t.Conexao.Estado == EstadoConexao.Online)) t.Conexao.EnviarConfigJogos();
        MostrarAviso(c.BloquearAoLigar
            ? "Os computadores vão ligar com os jogos bloqueados (os desligados recebem a opção quando conectarem)."
            : "Os computadores não bloqueiam mais os jogos sozinhos ao ligar.");
    }

    /// <summary>As opções aparecem em dois menus (barra e Comandos): os dois mostram a mesma marcação.</summary>
    void AtualizarOpcoesJogos()
    {
        var c = ConfigJogos.Carregar();
        foreach (var item in new[] { OpcaoNavegadorBarra, OpcaoNavegadorMenu }) item.IsChecked = c.FecharNavegador;
        foreach (var item in new[] { OpcaoAoLigarBarra, OpcaoAoLigarMenu }) item.IsChecked = c.BloquearAoLigar;
    }

    void SobreJogos_Click(object sender, RoutedEventArgs e)
    {
        string exemplos = "Friv, Poki, Click Jogos, Jogos 360, CrazyGames, Coolmath, Miniclip, Y8, 1001 Jogos, itch.io, " +
                          "jogos .io (Krunker, Slither, Agar, Shell Shockers...), Gartic, Roblox, Fortnite/Epic, Steam, Free Fire, " +
                          "Riot, Battle.net, EA, Ubisoft e jogos pela nuvem (now.gg, Xbox Cloud, GeForce Now)";
        MessageBox.Show(this,
            $"O que \"Bloquear jogos\" bloqueia ({CatalogoJogos.Sites.Count} sites, com todos os subdomínios):\n{exemplos}.\n\n" +
            "Com os jogos bloqueados, também:\n" +
            "• sites novos com cara de jogo (cópias do Friv, \"unblocked games\") são bloqueados pelo nome;\n" +
            "• os jogos instalados (Roblox, Steam, Epic, Fortnite, Minecraft, emuladores de celular...) fecham e não abrem;\n" +
            "• o jogo online que estava aberto cai em alguns segundos.\n\n" +
            "Ficam liberados os educativos: Escola Games, Wordwall, Kahoot, Scratch, Code.org, GeoGebra, Khan Academy, " +
            "Minecraft Education, Duolingo e outros.\n\n" +
            "Jogo de navegador que já carregou inteiro pode continuar até o aluno fechar a aba. Para cortar na hora, marque " +
            "\"Fechar jogo ao bloquear\": a aba com jogo (reconhecida pelo nome do jogo) passa a dar erro, igual aos sites bloqueados, e o resto do navegador continua. Jogo dentro do Google Sites ou do Scratch fecha a janela. Extensão de jogo do navegador é desativada, e a loja de extensões fica bloqueada junto com os jogos.\n\n" +
            "\"Liberar por 10/15/30 minutos\": o computador do aluno volta a bloquear sozinho, mesmo com este programa fechado.\n" +
            "\"Bloquear ao ligar os computadores\": os jogos começam bloqueados sempre que alguém entra no Windows.\n" +
            "O bloqueio continua depois de reiniciar, até você liberar.",
            "Jogos", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    void Limpeza_Click(object sender, RoutedEventArgs e)
    {
        var janela = new JanelaLimpeza { Owner = this };
        janela.Salvou += () =>
        {
            foreach (var t in _tiles.Where(t => t.Conexao.Estado == EstadoConexao.Online))
                t.Conexao.ReenviarConfigLimpeza();
            AtualizarAgendaLimpeza();
        };
        janela.ShowDialog();
    }

    void TextoLimpeza_Click(object sender, MouseButtonEventArgs e) => Limpeza_Click(sender, e);

    /// <summary>Mostra na barra de status quando a limpeza automática roda (ou "desligada"), sempre visível.</summary>
    void AtualizarAgendaLimpeza()
    {
        var c = LimpezaConfig.Carregar();
        bool ligada = c.Agendada && c.Dias.Count > 0;
        TextoLimpeza.Text = ligada ? $"🧹 Limpeza: {c.ResumoAgenda()}"
            : c.Dias.Count > 0 ? "🧹 Limpeza: pausada" : "🧹 Limpeza: desligada";
        TextoLimpeza.Foreground = (Brush)FindResource(ligada ? "PincelTexto" : "PincelTextoFraco");
    }

    void LimparAgora_Click(object sender, RoutedEventArgs e)
        => Comando(AcaoComando.Limpeza, "Limpar agora", LimpezaConfig.Existe() ? LimpezaConfig.Carregar().Serializar() : "",   // vazio: vale a do PC do aluno
            confirmar: "Limpar agora os computadores selecionados? O aluno recebe um aviso de 30 segundos para salvar o trabalho. Depois, serão apagados os arquivos marcados na configuração da limpeza (a conta de administrador não é tocada).");

    /// <summary>PC do professor formatado: traz de volta a agenda e as exceções que os alunos guardam, antes que alguém salve por cima.</summary>
    void RecuperarLimpeza(string json)
    {
        if (LimpezaConfig.Existe() || LimpezaConfig.Desserializar(json) is not { } config) return;
        config.Salvar();
        Sessao.AtualizarLimpeza();
        AtualizarAgendaLimpeza();
        MostrarAviso("Configuração da limpeza recuperada dos computadores ✓");
    }

    void AoRenderizar(object? sender, EventArgs e)
    {
        int online = 0;
        bool renomeou = false;
        foreach (var t in _tiles)
        {
            // Com a tela aberta em tamanho grande, quem desenha é a janela dela.
            if (t.Conexao.Modo == ModoVideo.Miniatura)
                t.AtualizarImagem();
            t.AtualizarEstado();
            t.AtualizarSelos();
            if (t.Conexao.EstadoVisivel == EstadoConexao.Online) online++;
            // Guarda o MAC assim que chega (para Wake-on-LAN), a não ser que a conexão tenha caído em outro PC que pegou este IP.
            if (t.Conexao.Mac is { } mac && t.Conexao.NomeDoAgente is { } conectado && !_sala.EhOutroPc(t.Conexao.Dados, conectado))
                _sala.DefinirMac(t.Conexao.Dados, mac);
            if (t.Conexao.NomeEscolhido is { } nome && _sala.AplicarNomeEscolhido(t.Conexao.Dados, nome)) renomeou = true;
            if (t.Conexao.TomarLimpezaNova() is { } limpeza) RegistrarLimpeza(t, limpeza);
            if (t.Conexao.TomarConfigDoAgente() is { } configDoAgente) RecuperarLimpeza(configDoAgente);
        }
        if (renomeou)
        {
            _sala.OrdenarPorNome();
            ReconstruirGrade();
        }
        string texto = _tiles.Count == 0 ? "" : $"{online} de {_tiles.Count} online";
        if (texto != _ultimoTextoEstado)
            TextoEstado.Text = _ultimoTextoEstado = texto;

        // Alunos com versão mais antiga que a deste programa: avisa e leva à janela de atualização.
        int antigos = _tiles.Count(t => Atualizacoes.Desatualizado(t.Conexao, Versoes.Atual));
        string aviso = antigos == 0 ? "" : $"⚠ {antigos} computador{(antigos == 1 ? "" : "es")} com versão antiga — Atualizar";
        if (aviso != TextoDesatualizados.Text)
        {
            TextoDesatualizados.Text = aviso;
            TextoDesatualizados.Visibility = antigos == 0 ? Visibility.Collapsed : Visibility.Visible;
        }
    }

    void Tamanho_Alterado(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_tiles == null) return; // evento disparado durante o InitializeComponent
        foreach (var t in _tiles) t.Largura = e.NewValue;
    }

    // --- Seleção de computadores na grade (clique, Ctrl+clique, Shift+clique, Ctrl+A, Esc e arrasto do mouse) ---

    int _ancora = -1; // índice do último clicado, base do Shift+clique

    Point _inicioArrasto;                 // onde o arrasto começou (coordenadas de AreaGrade)
    bool _candidatoArrasto;               // botão esquerdo desceu numa área vazia
    bool _arrastando;                     // já passou do limiar e está desenhando a caixa
    bool _aditivoArrasto;                 // Ctrl segurado ao começar: soma à seleção que já existia
    readonly HashSet<TileVm> _selecaoBase = []; // seleção no instante em que o arrasto começou

    void Tile_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is not TileVm tile) return;
        if (e.ClickCount == 2) { AbrirTela(tile); return; }

        int idx = _tiles.IndexOf(tile);
        var mod = Keyboard.Modifiers;
        if ((mod & ModifierKeys.Shift) != 0 && _ancora >= 0 && _ancora < _tiles.Count)
        {
            if ((mod & ModifierKeys.Control) == 0)
                foreach (var t in _tiles) t.Selecionado = false;
            int a = Math.Min(_ancora, idx), b = Math.Max(_ancora, idx);
            for (int i = a; i <= b; i++) _tiles[i].Selecionado = true;
        }
        else if ((mod & ModifierKeys.Control) != 0)
        {
            tile.Selecionado = !tile.Selecionado;
            _ancora = idx;
        }
        else
        {
            foreach (var t in _tiles) t.Selecionado = (t == tile);
            _ancora = idx;
        }
        AtualizarContagemSelecao();
    }

    void Tile_MouseRightDown(object sender, MouseButtonEventArgs e)
    {
        // Botão direito num computador que não está marcado: seleciona só ele antes de abrir o menu.
        if (((FrameworkElement)sender).DataContext is not TileVm tile || tile.Selecionado) return;
        foreach (var t in _tiles) t.Selecionado = (t == tile);
        _ancora = _tiles.IndexOf(tile);
        AtualizarContagemSelecao();
    }

    void Fundo_MouseDown(object sender, MouseButtonEventArgs e)
    {
        // Botão esquerdo numa área vazia (fora dos computadores): começa a seleção por arrasto.
        // Sem arrastar, é um clique simples que limpa a seleção, como no Explorador do Windows.
        // (Ligado com handledEventsToo: a área de rolagem segura o clique antes e ele não chegava aqui.)
        if (AcharTile(e.OriginalSource as DependencyObject) != null || NaBarraDeRolagem(e.OriginalSource as DependencyObject)) return;

        _aditivoArrasto = (Keyboard.Modifiers & ModifierKeys.Control) != 0;
        _selecaoBase.Clear();
        if (_aditivoArrasto)
            foreach (var t in _tiles.Where(t => t.Selecionado)) _selecaoBase.Add(t);
        else
            foreach (var t in _tiles) t.Selecionado = false;

        _inicioArrasto = e.GetPosition(AreaGrade);
        _candidatoArrasto = true;
        _arrastando = false;
        AreaGrade.CaptureMouse();
        AtualizarContagemSelecao();
    }

    void Area_MouseMove(object sender, MouseEventArgs e)
    {
        if (!_candidatoArrasto || e.LeftButton != MouseButtonState.Pressed) return;

        var p = e.GetPosition(AreaGrade);
        p.X = Math.Max(0, Math.Min(p.X, AreaGrade.ActualWidth));
        p.Y = Math.Max(0, Math.Min(p.Y, AreaGrade.ActualHeight));

        if (!_arrastando)
        {
            // Só desenha depois de um pequeno movimento, para não confundir com um clique.
            if (Math.Abs(p.X - _inicioArrasto.X) < 4 && Math.Abs(p.Y - _inicioArrasto.Y) < 4) return;
            _arrastando = true;
            CaixaSelecao.Visibility = Visibility.Visible;
        }

        double x = Math.Min(p.X, _inicioArrasto.X), y = Math.Min(p.Y, _inicioArrasto.Y);
        double w = Math.Abs(p.X - _inicioArrasto.X), h = Math.Abs(p.Y - _inicioArrasto.Y);
        System.Windows.Controls.Canvas.SetLeft(CaixaSelecao, x);
        System.Windows.Controls.Canvas.SetTop(CaixaSelecao, y);
        CaixaSelecao.Width = w;
        CaixaSelecao.Height = h;

        var caixa = new Rect(x, y, w, h);
        foreach (var t in _tiles)
        {
            var r = RetanguloDoTile(t);
            bool dentro = r.HasValue && caixa.IntersectsWith(r.Value);
            t.Selecionado = dentro || (_aditivoArrasto && _selecaoBase.Contains(t));
        }
        AtualizarContagemSelecao();
    }

    void Area_MouseUp(object sender, MouseButtonEventArgs e)
    {
        if (!_candidatoArrasto) return;
        _candidatoArrasto = false;
        AreaGrade.ReleaseMouseCapture();
        if (_arrastando)
        {
            _arrastando = false;
            CaixaSelecao.Visibility = Visibility.Collapsed;
            _ancora = PrimeiroSelecionado(); // base para um Shift+clique seguinte
        }
        _selecaoBase.Clear();
        AtualizarContagemSelecao();
    }

    int PrimeiroSelecionado()
    {
        for (int i = 0; i < _tiles.Count; i++)
            if (_tiles[i].Selecionado) return i;
        return -1;
    }

    /// <summary>Retângulo que o computador ocupa na tela, em coordenadas de AreaGrade (ou null se ainda não há caixa).</summary>
    Rect? RetanguloDoTile(TileVm tile)
    {
        if (Grade.ItemContainerGenerator.ContainerFromItem(tile) is not FrameworkElement c) return null;
        if (c.ActualWidth <= 0 || c.ActualHeight <= 0) return null;
        try
        {
            return c.TransformToVisual(AreaGrade).TransformBounds(new Rect(0, 0, c.ActualWidth, c.ActualHeight));
        }
        catch { return null; }
    }

    void Window_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)   // limpar a seleção é fixo (não é um atalho configurável)
        {
            foreach (var t in _tiles) t.Selecionado = false;
            AtualizarContagemSelecao();
            return;
        }
        var mod = Keyboard.Modifiers & (ModifierKeys.Control | ModifierKeys.Shift | ModifierKeys.Alt);
        var gesto = RepositorioAtalhos.Formatar(mod, RepositorioAtalhos.TeclaReal(e));
        if (_atalhos.Acao(gesto) is { } acao)
        {
            ExecutarAtalho(acao);
            e.Handled = true;
        }
    }

    /// <summary>Atualiza (reconecta) todas as telas — ligado ao F5 por padrão.</summary>
    void ReconectarTudo()
    {
        foreach (var t in _tiles) t.Conexao.Reconectar();
        MostrarAviso("Atualizando as telas...");
    }

    void ExecutarAtalho(AcaoAtalho acao)
    {
        switch (acao)
        {
            case AcaoAtalho.AtualizarTelas: ReconectarTudo(); break;
            case AcaoAtalho.SelecionarTodos:
                foreach (var t in _tiles) t.Selecionado = true;
                _ancora = _tiles.Count > 0 ? 0 : -1;
                AtualizarContagemSelecao();
                break;
            case AcaoAtalho.BloquearTela: ComandoBloquear_Click(this, new RoutedEventArgs()); break;
            case AcaoAtalho.DesbloquearTela: ComandoDesbloquear_Click(this, new RoutedEventArgs()); break;
            case AcaoAtalho.Mensagem: ComandoMensagem_Click(this, new RoutedEventArgs()); break;
            case AcaoAtalho.AbrirLink: ComandoLink_Click(this, new RoutedEventArgs()); break;
            case AcaoAtalho.EnviarArquivos: BotaoEnviarArquivos_Click(this, new RoutedEventArgs()); break;
            case AcaoAtalho.SilenciarSom: ComandoSilenciar_Click(this, new RoutedEventArgs()); break;
            case AcaoAtalho.LimparAgora: LimparAgora_Click(this, new RoutedEventArgs()); break;
            case AcaoAtalho.Desligar: ComandoDesligar_Click(this, new RoutedEventArgs()); break;
        }
    }

    void AtualizarTelas_Click(object sender, RoutedEventArgs e) => ReconectarTudo();

    void Atalhos_Click(object sender, RoutedEventArgs e)
        => new JanelaAtalhos(_atalhos) { Owner = this }.ShowDialog();

    /// <summary>O clique foi na barra de rolagem da grade (ela não pode limpar a seleção nem começar o arrasto).</summary>
    static bool NaBarraDeRolagem(DependencyObject? d)
    {
        for (; d != null; d = d is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d))
            if (d is System.Windows.Controls.Primitives.ScrollBar) return true;
        return false;
    }

    static TileVm? AcharTile(DependencyObject? d)
    {
        while (d != null)
        {
            if (d is FrameworkElement fe && fe.DataContext is TileVm t) return t;
            d = VisualTreeHelper.GetParent(d);
        }
        return null;
    }

    void AtualizarContagemSelecao()
    {
        int n = _tiles.Count(t => t.Selecionado);
        TextoSelecao.Text = n == 0 ? "" : $"{n} selecionado{(n == 1 ? "" : "s")}";
        TextoSelecao.Visibility = n == 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    /// <summary>Computadores marcados na grade (ou null se nenhum está marcado — aí o comando vale para todos).</summary>
    Func<ConexaoComputador, bool>? PreMarca()
    {
        var marcados = _tiles.Where(t => t.Selecionado).Select(t => t.Conexao).ToHashSet();
        return marcados.Count == 0 ? null : marcados.Contains;
    }

    /// <summary>Conexões para a janela de enviar arquivos: só as marcadas, ou todas se nada estiver marcado.</summary>
    List<ConexaoComputador> AlvosArquivos()
    {
        var marcados = _tiles.Where(t => t.Selecionado).Select(t => t.Conexao).ToList();
        return marcados.Count > 0 ? marcados : Conexoes;
    }

    void TileVerTela_Click(object sender, RoutedEventArgs e)
    {
        // O menu herda o contexto do computador em que foi aberto.
        if ((sender as FrameworkElement)?.DataContext is TileVm tile) AbrirTela(tile);
    }

    void TileReconectar_Click(object sender, RoutedEventArgs e)
    {
        var alvos = _tiles.Where(t => t.Selecionado).ToList();
        if (alvos.Count == 0 && (sender as FrameworkElement)?.DataContext is TileVm tile) alvos.Add(tile);
        foreach (var t in alvos) t.Conexao.Reconectar();
    }

    void AbrirTela(TileVm tile)
    {
        if (_telasAbertas.TryGetValue(tile.Conexao, out var aberta))
        {
            aberta.Activate();
            return;
        }
        var tela = new JanelaTelaCheia(tile.Conexao) { Owner = this };
        _telasAbertas[tile.Conexao] = tela;
        var abertaEm = DateTime.Now;
        Sessao.Registrar("Abriu a tela (ver e controlar)", tile.Nome);
        tela.Closed += (_, _) =>
        {
            _telasAbertas.Remove(tile.Conexao);
            Sessao.Registrar("Fechou a tela", tile.Nome, $"{Math.Max(1, (int)Math.Round((DateTime.Now - abertaEm).TotalMinutes))} min");
        };
        tela.Show();
    }

    void BotaoComputadores_Click(object sender, RoutedEventArgs e)
    {
        new JanelaComputadores(_sala) { Owner = this }.ShowDialog();
        ReconstruirGrade();
    }

    void MostrarProfessor() =>
        TextoProfessor.Text = Sessao.Atual is { } p ? $"Professor: {p.Nome}" : "";

    void BotaoTrocar_Click(object sender, RoutedEventArgs e)
    {
        if (Entrada.Identificar(Sessao.Repositorio, this) is not { } professor) return;
        Sessao.Registrar("Saiu do programa");
        Sessao.Iniciar(Sessao.Repositorio, professor);
        Sessao.Registrar("Entrou no programa");
        MostrarProfessor();
        foreach (var t in _tiles) t.Conexao.ReenviarIdentificacao(); // o aluno vê o nome de quem está usando agora
    }

    void BotaoProfessores_Click(object sender, RoutedEventArgs e)
    {
        if (Sessao.Atual != null)
            new JanelaProfessores(Sessao.Repositorio, Sessao.Atual) { Owner = this }.ShowDialog();
    }

    void BotaoSobre_Click(object sender, RoutedEventArgs e) => new JanelaSobre { Owner = this }.ShowDialog();

    void BotaoPapelDeParede_Click(object sender, RoutedEventArgs e)
    {
        new JanelaPapelDeParede { Owner = this }.ShowDialog();
        // Depois de editar, manda o papel novo para quem está online (fica guardado; aplica com "Aplicar papel de parede agora").
        foreach (var t in _tiles.Where(t => t.Conexao.Estado == EstadoConexao.Online))
            t.Conexao.ReenviarConfigLimpeza();
    }

    /// <summary>Aplica o papel de parede escolhido imediatamente nos computadores (selecionados, ou todos os online).</summary>
    async void ComandoPapel_Click(object sender, RoutedEventArgs e)
    {
        if (Sessao.PacoteLimpeza?.PapelDeParede == null)
        {
            MessageBox.Show(this, "Escolha um papel de parede primeiro em \"Papel de parede...\".",
                "Aplicar papel de parede", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        var alvos = _tiles.Where(t => (!HaSelecao || t.Selecionado) && t.Conexao.Estado != EstadoConexao.Offline)
                          .Select(t => t.Conexao).ToList();
        if (alvos.Count == 0) { MostrarAviso("Nenhum computador online para aplicar o papel de parede."); return; }

        MostrarAviso($"Aplicando papel de parede em {alvos.Count}...");
        var falharam = new System.Collections.Concurrent.ConcurrentBag<string>();
        await Task.WhenAll(alvos.Select(async c =>
        {
            try
            {
                // A configuração (com o papel atual) vai junto a cada conexão; aqui garante a versão nova antes de aplicar.
                if (c.Estado == EstadoConexao.Online) c.ReenviarConfigLimpeza();
                var (ok, _) = await c.EnviarComandoAsync(AcaoComando.DefinirPapel, "", CancellationToken.None);
                if (!ok) falharam.Add(c.Dados.Nome);
            }
            catch { falharam.Add(c.Dados.Nome); }
        }));
        MostrarAviso(RegrasDeComando.ResumoDoEnvio("Papel de parede", alvos.Count, falharam));
    }

    void Window_Closed(object? sender, EventArgs e)
    {
        if (!App.Capturando) Sessao.Registrar("Saiu do programa");
        _fimDasVigias.Cancel();
        _relogioVersao?.Stop();
        CompositionTarget.Rendering -= AoRenderizar;
        foreach (var t in _tiles) t.Conexao.Dispose();
        _tiles.Clear();
    }
}
