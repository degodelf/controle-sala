using System.Buffers.Binary;
using System.Text;

namespace ControleSala.Comum;

/// <summary>
/// Protocolo entre professor e agente, sobre TCP, depois do aperto de mão que autentica e criptografa o canal.
/// Cada mensagem: [int32 tamanho][byte tipo][corpo], little-endian; "tamanho" conta o tipo + corpo.
/// </summary>
public enum TipoMensagem : byte
{
    /// <summary>Agente → professor: [int32 largura][int32 altura][string encoder][string máquina]</summary>
    Ola = 1,
    /// <summary>Agente → professor: [int64 pts][byte flags][int32 µs no agente][H.264]</summary>
    Video = 2,
    /// <summary>Professor → agente: pede um quadro-chave (IDR) para (re)começar a decodificar.</summary>
    PedirQuadroChave = 10,
    /// <summary>Professor → agente: [byte modo] escolhe o que quer receber. Sem isso o agente não envia vídeo.</summary>
    DefinirModo = 11,
    /// <summary>
    /// Professor → agente: controle remoto (mouse/teclado). [byte sub][...]; o agente aplica o evento na sessão do aluno.
    /// Só o professor com a chave da sala chega aqui (o ícone do ControleSala perto do relógio fica vermelho). Ver <see cref="TipoEntrada"/>.
    /// </summary>
    Entrada = 12,
    /// <summary>Professor → agente: [string UTF-8] nome do professor que está vendo a tela (mostrado ao aluno).</summary>
    Identificacao = 13,
    /// <summary>Professor → agente: [uint32 id][int64 tamanho][uint16 n][nome UTF-8] começa o envio de um arquivo.</summary>
    ArquivoInicio = 20,
    /// <summary>Professor → agente: [uint32 id][bytes do arquivo...] (blocos de até 64 KB).</summary>
    ArquivoDados = 21,
    /// <summary>Professor → agente: [uint32 id][SHA-256 do arquivo inteiro: 32 bytes] termina o envio.</summary>
    ArquivoFim = 22,
    /// <summary>Professor → agente: [uint32 id] desiste do envio.</summary>
    ArquivoCancelar = 23,
    /// <summary>Agente → professor: [uint32 id][byte estado][uint16 n][mensagem UTF-8].</summary>
    ArquivoResposta = 24,
    /// <summary>Professor → agente: [uint32 id][byte ação][uint16 n][argumento UTF-8] executa um comando no PC do aluno.</summary>
    Comando = 30,
    /// <summary>Agente → professor: [uint32 id][byte ok][uint16 n][mensagem UTF-8] resultado de um comando.</summary>
    ComandoResposta = 31,
    /// <summary>Agente → professor: [string MAC] endereço de rede da placa, para o professor poder ligar o PC depois.</summary>
    EnderecoMac = 32,
    /// <summary>Professor → agente: [string JSON] guarda a configuração de limpeza e (re)agenda a limpeza automática.</summary>
    ConfigLimpeza = 33,
    /// <summary>Professor → agente: [byte qual][bytes] imagem de configuração (0 = papel de parede, 1 = tela de limpeza).</summary>
    ArquivoConfig = 34,
    /// <summary>
    /// Professor → agente: [uint32 id][int64 tamanho][uint16 n][versão UTF-8] começa o envio de um instalador assinado
    /// (atualização). Os dados, o fim, o cancelamento e as respostas usam as mesmas mensagens do envio de arquivo.
    /// </summary>
    AtualizacaoInicio = 35,
    /// <summary>Agente → professor: [string] versão do agente (ex.: "0.3.0"), enviada ao conectar.</summary>
    VersaoAgente = 36,
    /// <summary>Agente → professor: [string UTF-8] nome escolhido para este PC na instalação, enviado ao conectar.</summary>
    NomeEscolhido = 37,
    /// <summary>Agente → professor: [string JSON] resultado do Windows Defender, ao conectar e quando muda.</summary>
    ResultadoDefender = 38,
    /// <summary>Agente → professor: [string JSON] resultado da última limpeza, ao conectar e quando muda.</summary>
    ResultadoLimpeza = 39,
    /// <summary>
    /// Nos dois sentidos: [string UTF-8] texto copiado (Ctrl+C). Só enquanto o professor está com a tela do aluno aberta:
    /// o que o aluno copia vai para o professor, e o que o professor copiou vai para o aluno antes de ele colar lá.
    /// </summary>
    AreaDeTransferencia = 40,
    /// <summary>Professor → agente: pede o diagnóstico deste PC (logs do agente e do serviço, rede, eventos do Windows).</summary>
    PedirDiagnostico = 41,
    /// <summary>Agente → professor: [string UTF-8] o diagnóstico pedido. Não tem nada do aluno: só horários, endereços e eventos.</summary>
    Diagnostico = 42,
    /// <summary>Agente → professor: [string] como estão os jogos neste PC (<see cref="EstadoJogos"/>), ao conectar e quando muda.</summary>
    EstadoJogos = 43,
    /// <summary>Professor → agente: [string] opções dos jogos (<see cref="ArgumentosJogos.Config"/>), ao conectar e quando mudam.</summary>
    ConfigJogos = 44,
    /// <summary>Agente → professor: [string] como está a internet neste PC (<see cref="EstadoInternet"/>), ao conectar e quando muda.</summary>
    EstadoInternet = 45,
}

public enum ArquivoConfigTipo : byte { PapelDeParede = 0, ImagemLimpeza = 1 }

/// <summary>Resposta do agente sobre um envio de arquivo.</summary>
public enum EstadoArquivo : byte { Aceito = 0, Concluido = 1, Erro = 2 }

public readonly record struct RespostaArquivo(uint Id, EstadoArquivo Estado, string Mensagem);
public readonly record struct InicioArquivo(uint Id, long Tamanho, string Nome);

/// <summary>
/// O que o professor manda o PC do aluno fazer. Cada comando novo é só um valor novo aqui, sem mudar o protocolo.
/// Todos exigem o canal autenticado da sala (só o professor com a chave manda).
/// </summary>
public enum AcaoComando : byte
{
    AbrirLink = 1,
    Mensagem = 2,
    BloquearTela = 3,
    DesbloquearTela = 4,
    TransmitirProfessor = 5,
    AbrirPrograma = 6,
    FecharPrograma = 7,
    Silenciar = 8,
    BloquearInternet = 9,
    LiberarInternet = 10,
    Desligar = 11,
    Reiniciar = 12,
    Logoff = 13,
    Limpeza = 14,
    DefinirPapel = 15,
    IniciarAplicativo = 16,
    AbrirArquivoRecebido = 17,
    /// <summary>Bloqueia os jogos (<see cref="CatalogoJogos"/>). Argumento: <see cref="ArgumentosJogos.Bloquear"/>.</summary>
    BloquearJogos = 18,
    /// <summary>Libera os jogos, de vez ou por um tempo. Argumento: <see cref="ArgumentosJogos.Liberar"/>.</summary>
    LiberarJogos = 19,
    /// <summary>Reinicia o vídeo do PC (como Win + Ctrl + Shift + B) quando a tela fica preta por ter perdido o monitor.</summary>
    ReativarTela = 20,
}

public readonly record struct Comando(uint Id, AcaoComando Acao, string Argumento);
public readonly record struct RespostaComando(uint Id, bool Ok, string Mensagem);

/// <summary>Miniatura: imagem pequena, poucos quadros por segundo (para a grade). Completo: tela inteira em alto FPS.</summary>
public enum ModoVideo : byte { Miniatura = 0, Completo = 1 }

/// <summary>Tipos de evento do controle remoto (mensagem <see cref="TipoMensagem.Entrada"/>).</summary>
public enum TipoEntrada : byte { MouseMover = 1, MouseBotao = 2, MouseRoda = 3, Tecla = 4, Travar = 5 }

/// <summary>Botão do mouse no controle remoto.</summary>
public enum BotaoMouse : byte { Esquerdo = 0, Direito = 1, Meio = 2 }

/// <summary>
/// Um evento de controle remoto. As coordenadas X/Y são normalizadas em 0..65535 sobre a tela do aluno
/// (0 = esquerda/topo, 65535 = direita/baixo), para funcionar em qualquer resolução.
/// </summary>
public readonly record struct EventoEntrada(
    TipoEntrada Tipo, ushort X, ushort Y, BotaoMouse Botao, bool Pressionado, short Roda, ushort Tecla, bool Estendida);

public readonly record struct Ola(int Largura, int Altura, string Encoder, string Maquina);

public static class Protocolo
{
    public const int PortaPadrao = 47810;
    public const int TamanhoMaximo = 16 * 1024 * 1024;
    public const int CabecalhoVideo = 8 + 1 + 4;
    public const byte FlagChave = 1;

    public static byte[] MontarOla(Ola ola)
    {
        var enc = Encoding.UTF8.GetBytes(ola.Encoder);
        var maq = Encoding.UTF8.GetBytes(ola.Maquina);
        var corpo = new byte[4 + 4 + 2 + enc.Length + 2 + maq.Length];
        var s = corpo.AsSpan();
        BinaryPrimitives.WriteInt32LittleEndian(s, ola.Largura);
        BinaryPrimitives.WriteInt32LittleEndian(s[4..], ola.Altura);
        BinaryPrimitives.WriteUInt16LittleEndian(s[8..], (ushort)enc.Length);
        enc.CopyTo(s[10..]);
        BinaryPrimitives.WriteUInt16LittleEndian(s[(10 + enc.Length)..], (ushort)maq.Length);
        maq.CopyTo(s[(12 + enc.Length)..]);
        return Montar(TipoMensagem.Ola, corpo);
    }

    public static Ola LerOla(ReadOnlySpan<byte> corpo)
    {
        int largura = BinaryPrimitives.ReadInt32LittleEndian(corpo);
        int altura = BinaryPrimitives.ReadInt32LittleEndian(corpo[4..]);
        int nEnc = BinaryPrimitives.ReadUInt16LittleEndian(corpo[8..]);
        string enc = Encoding.UTF8.GetString(corpo.Slice(10, nEnc));
        int nMaq = BinaryPrimitives.ReadUInt16LittleEndian(corpo[(10 + nEnc)..]);
        string maq = Encoding.UTF8.GetString(corpo.Slice(12 + nEnc, nMaq));
        return new Ola(largura, altura, enc, maq);
    }

    /// <summary>Monta a mensagem de vídeo inteira num só buffer (enviado igual para todos os professores conectados).</summary>
    public static unsafe byte[] MontarVideo(long pts, bool chave, int usAgente, byte* dados, int tamanho)
    {
        var msg = new byte[4 + 1 + CabecalhoVideo + tamanho];
        var s = msg.AsSpan();
        BinaryPrimitives.WriteInt32LittleEndian(s, 1 + CabecalhoVideo + tamanho);
        s[4] = (byte)TipoMensagem.Video;
        BinaryPrimitives.WriteInt64LittleEndian(s[5..], pts);
        s[13] = chave ? FlagChave : (byte)0;
        BinaryPrimitives.WriteInt32LittleEndian(s[14..], usAgente);
        new ReadOnlySpan<byte>(dados, tamanho).CopyTo(s[18..]);
        return msg;
    }

    public const int BlocoArquivo = 64 * 1024;

    public static byte[] MontarArquivoInicio(uint id, long tamanho, string nome) =>
        MontarInicio(TipoMensagem.ArquivoInicio, id, tamanho, nome);

    /// <summary>Começo do envio de um instalador para atualizar o agente; <paramref name="versao"/> é só informativa (o agente confere a assinatura).</summary>
    public static byte[] MontarAtualizacaoInicio(uint id, long tamanho, string versao) =>
        MontarInicio(TipoMensagem.AtualizacaoInicio, id, tamanho, versao);

    static byte[] MontarInicio(TipoMensagem tipo, uint id, long tamanho, string nome)
    {
        var n = Encoding.UTF8.GetBytes(nome);
        var corpo = new byte[4 + 8 + 2 + n.Length];
        BinaryPrimitives.WriteUInt32LittleEndian(corpo, id);
        BinaryPrimitives.WriteInt64LittleEndian(corpo.AsSpan(4), tamanho);
        BinaryPrimitives.WriteUInt16LittleEndian(corpo.AsSpan(12), (ushort)n.Length);
        n.CopyTo(corpo, 14);
        return Montar(tipo, corpo);
    }

    /// <summary>Lê um ArquivoInicio; devolve null se a mensagem estiver truncada ou inconsistente.</summary>
    public static InicioArquivo? LerArquivoInicio(ReadOnlySpan<byte> corpo)
    {
        if (corpo.Length < 14) return null;
        int n = BinaryPrimitives.ReadUInt16LittleEndian(corpo[12..]);
        if (corpo.Length != 14 + n) return null;
        return new InicioArquivo(BinaryPrimitives.ReadUInt32LittleEndian(corpo),
            BinaryPrimitives.ReadInt64LittleEndian(corpo[4..]), Encoding.UTF8.GetString(corpo.Slice(14, n)));
    }

    public static byte[] MontarArquivoDados(uint id, ReadOnlySpan<byte> bloco)
    {
        var corpo = new byte[4 + bloco.Length];
        BinaryPrimitives.WriteUInt32LittleEndian(corpo, id);
        bloco.CopyTo(corpo.AsSpan(4));
        return Montar(TipoMensagem.ArquivoDados, corpo);
    }

    public static byte[] MontarArquivoFim(uint id, ReadOnlySpan<byte> sha256)
    {
        var corpo = new byte[4 + sha256.Length];
        BinaryPrimitives.WriteUInt32LittleEndian(corpo, id);
        sha256.CopyTo(corpo.AsSpan(4));
        return Montar(TipoMensagem.ArquivoFim, corpo);
    }

    public static byte[] MontarArquivoCancelar(uint id)
    {
        var corpo = new byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian(corpo, id);
        return Montar(TipoMensagem.ArquivoCancelar, corpo);
    }

    /// <summary>Id no começo do corpo das mensagens de arquivo (ou null se for curta demais).</summary>
    public static uint? LerIdArquivo(ReadOnlySpan<byte> corpo) =>
        corpo.Length >= 4 ? BinaryPrimitives.ReadUInt32LittleEndian(corpo) : null;

    public static byte[] MontarArquivoResposta(uint id, EstadoArquivo estado, string mensagem)
    {
        var m = Encoding.UTF8.GetBytes(mensagem.Length > 300 ? mensagem[..300] : mensagem);
        var corpo = new byte[4 + 1 + 2 + m.Length];
        BinaryPrimitives.WriteUInt32LittleEndian(corpo, id);
        corpo[4] = (byte)estado;
        BinaryPrimitives.WriteUInt16LittleEndian(corpo.AsSpan(5), (ushort)m.Length);
        m.CopyTo(corpo, 7);
        return Montar(TipoMensagem.ArquivoResposta, corpo);
    }

    public static RespostaArquivo? LerArquivoResposta(ReadOnlySpan<byte> corpo)
    {
        if (corpo.Length < 7) return null;
        int n = BinaryPrimitives.ReadUInt16LittleEndian(corpo[5..]);
        if (corpo.Length != 7 + n || corpo[4] > (byte)EstadoArquivo.Erro) return null;
        return new RespostaArquivo(BinaryPrimitives.ReadUInt32LittleEndian(corpo), (EstadoArquivo)corpo[4],
            Encoding.UTF8.GetString(corpo.Slice(7, n)));
    }

    public static byte[] MontarComando(uint id, AcaoComando acao, string argumento)
    {
        var a = Encoding.UTF8.GetBytes(argumento);
        var corpo = new byte[4 + 1 + 2 + a.Length];
        BinaryPrimitives.WriteUInt32LittleEndian(corpo, id);
        corpo[4] = (byte)acao;
        BinaryPrimitives.WriteUInt16LittleEndian(corpo.AsSpan(5), (ushort)a.Length);
        a.CopyTo(corpo, 7);
        return Montar(TipoMensagem.Comando, corpo);
    }

    public static Comando? LerComando(ReadOnlySpan<byte> corpo)
    {
        if (corpo.Length < 7) return null;
        int n = BinaryPrimitives.ReadUInt16LittleEndian(corpo[5..]);
        if (corpo.Length != 7 + n) return null;
        return new Comando(BinaryPrimitives.ReadUInt32LittleEndian(corpo), (AcaoComando)corpo[4],
            Encoding.UTF8.GetString(corpo.Slice(7, n)));
    }

    public static byte[] MontarComandoResposta(uint id, bool ok, string mensagem)
    {
        var m = Encoding.UTF8.GetBytes(mensagem.Length > 300 ? mensagem[..300] : mensagem);
        var corpo = new byte[4 + 1 + 2 + m.Length];
        BinaryPrimitives.WriteUInt32LittleEndian(corpo, id);
        corpo[4] = (byte)(ok ? 1 : 0);
        BinaryPrimitives.WriteUInt16LittleEndian(corpo.AsSpan(5), (ushort)m.Length);
        m.CopyTo(corpo, 7);
        return Montar(TipoMensagem.ComandoResposta, corpo);
    }

    public static RespostaComando? LerComandoResposta(ReadOnlySpan<byte> corpo)
    {
        if (corpo.Length < 7) return null;
        int n = BinaryPrimitives.ReadUInt16LittleEndian(corpo[5..]);
        if (corpo.Length != 7 + n) return null;
        return new RespostaComando(BinaryPrimitives.ReadUInt32LittleEndian(corpo), corpo[4] != 0,
            Encoding.UTF8.GetString(corpo.Slice(7, n)));
    }

    public static byte[] MontarEnderecoMac(string mac) =>
        Montar(TipoMensagem.EnderecoMac, Encoding.ASCII.GetBytes(mac.Length > 40 ? mac[..40] : mac));

    public static string LerEnderecoMac(ReadOnlySpan<byte> corpo) =>
        Encoding.ASCII.GetString(corpo.Length > 40 ? corpo[..40] : corpo);

    public static byte[] MontarVersaoAgente(string versao) =>
        Montar(TipoMensagem.VersaoAgente, Encoding.ASCII.GetBytes(versao.Length > 32 ? versao[..32] : versao));

    public static string LerVersaoAgente(ReadOnlySpan<byte> corpo) =>
        new string(Encoding.ASCII.GetString(corpo.Length > 32 ? corpo[..32] : corpo).Where(c => char.IsAsciiDigit(c) || c == '.').ToArray());

    public static byte[] MontarNomeEscolhido(string nome) =>
        Montar(TipoMensagem.NomeEscolhido, Encoding.UTF8.GetBytes(nome));

    public static string LerNomeEscolhido(ReadOnlySpan<byte> corpo) => Encoding.UTF8.GetString(corpo);

    /// <summary>Texto maior que isso não é copiado entre os PCs (um texto de aula cabe com folga).</summary>
    public const int MaxTextoCopiado = 1_000_000;

    /// <summary>Null se o texto for vazio ou grande demais.</summary>
    public static byte[]? MontarAreaDeTransferencia(string texto) =>
        string.IsNullOrEmpty(texto) || texto.Length > MaxTextoCopiado ? null
            : Montar(TipoMensagem.AreaDeTransferencia, Encoding.UTF8.GetBytes(texto));

    public static string LerAreaDeTransferencia(ReadOnlySpan<byte> corpo) => Encoding.UTF8.GetString(corpo);

    public static byte[] MontarPedirDiagnostico() => Montar(TipoMensagem.PedirDiagnostico, []);

    public static byte[] MontarDiagnostico(string texto) => Montar(TipoMensagem.Diagnostico, Encoding.UTF8.GetBytes(texto));

    public static string LerDiagnostico(ReadOnlySpan<byte> corpo) => Encoding.UTF8.GetString(corpo);

    public static byte[] MontarEstadoJogos(EstadoJogos estado) =>
        Montar(TipoMensagem.EstadoJogos, Encoding.UTF8.GetBytes(estado.Serializar()));

    public static EstadoJogos? LerEstadoJogos(ReadOnlySpan<byte> corpo) => EstadoJogos.Ler(Encoding.UTF8.GetString(corpo));

    public static byte[] MontarEstadoInternet(SituacaoInternet situacao) =>
        Montar(TipoMensagem.EstadoInternet, Encoding.UTF8.GetBytes(EstadoInternet.Serializar(situacao)));

    public static SituacaoInternet? LerEstadoInternet(ReadOnlySpan<byte> corpo) => EstadoInternet.Ler(Encoding.UTF8.GetString(corpo));

    public static byte[] MontarConfigJogos(string config) => Montar(TipoMensagem.ConfigJogos, Encoding.UTF8.GetBytes(config));

    public static string LerConfigJogos(ReadOnlySpan<byte> corpo) => Encoding.UTF8.GetString(corpo);

    public static byte[] MontarResultadoDefender(string json) =>
        Montar(TipoMensagem.ResultadoDefender, Encoding.UTF8.GetBytes(json));

    public static string LerResultadoDefender(ReadOnlySpan<byte> corpo) => Encoding.UTF8.GetString(corpo);

    public static byte[] MontarResultadoLimpeza(string json) =>
        Montar(TipoMensagem.ResultadoLimpeza, Encoding.UTF8.GetBytes(json));

    public static string LerResultadoLimpeza(ReadOnlySpan<byte> corpo) => Encoding.UTF8.GetString(corpo);

    public static byte[] MontarConfigLimpeza(string json) =>
        Montar(TipoMensagem.ConfigLimpeza, Encoding.UTF8.GetBytes(json));

    public static string LerConfigLimpeza(ReadOnlySpan<byte> corpo) => Encoding.UTF8.GetString(corpo);

    public static byte[] MontarArquivoConfig(ArquivoConfigTipo tipo, ReadOnlySpan<byte> conteudo)
    {
        var corpo = new byte[1 + conteudo.Length];
        corpo[0] = (byte)tipo;
        conteudo.CopyTo(corpo.AsSpan(1));
        return Montar(TipoMensagem.ArquivoConfig, corpo);
    }

    public static (ArquivoConfigTipo Tipo, byte[] Conteudo)? LerArquivoConfig(ReadOnlySpan<byte> corpo)
    {
        if (corpo.Length < 1 || corpo[0] > (byte)ArquivoConfigTipo.ImagemLimpeza) return null;
        return ((ArquivoConfigTipo)corpo[0], corpo[1..].ToArray());
    }

    public static byte[] MontarPedidoChave() => Montar(TipoMensagem.PedirQuadroChave, []);

    public static byte[] MontarIdentificacao(string nome) =>
        Montar(TipoMensagem.Identificacao, Encoding.UTF8.GetBytes(nome.Length > 60 ? nome[..60] : nome));

    public static string LerIdentificacao(ReadOnlySpan<byte> corpo) =>
        new string(Encoding.UTF8.GetString(corpo.Length > 240 ? corpo[..240] : corpo).Where(c => !char.IsControl(c)).ToArray()).Trim();

    public static byte[] MontarDefinirModo(ModoVideo modo) => Montar(TipoMensagem.DefinirModo, [(byte)modo]);

    public static ModoVideo LerModo(ReadOnlySpan<byte> corpo) =>
        corpo.Length >= 1 && corpo[0] == (byte)ModoVideo.Completo ? ModoVideo.Completo : ModoVideo.Miniatura;

    // ---------- Controle remoto (mouse/teclado) ----------

    public static byte[] MontarEntradaMouseMover(ushort x, ushort y)
    {
        var corpo = new byte[5];
        corpo[0] = (byte)TipoEntrada.MouseMover;
        BinaryPrimitives.WriteUInt16LittleEndian(corpo.AsSpan(1), x);
        BinaryPrimitives.WriteUInt16LittleEndian(corpo.AsSpan(3), y);
        return Montar(TipoMensagem.Entrada, corpo);
    }

    public static byte[] MontarEntradaMouseBotao(ushort x, ushort y, BotaoMouse botao, bool pressionado)
    {
        var corpo = new byte[7];
        corpo[0] = (byte)TipoEntrada.MouseBotao;
        BinaryPrimitives.WriteUInt16LittleEndian(corpo.AsSpan(1), x);
        BinaryPrimitives.WriteUInt16LittleEndian(corpo.AsSpan(3), y);
        corpo[5] = (byte)botao;
        corpo[6] = (byte)(pressionado ? 1 : 0);
        return Montar(TipoMensagem.Entrada, corpo);
    }

    public static byte[] MontarEntradaMouseRoda(ushort x, ushort y, short delta)
    {
        var corpo = new byte[7];
        corpo[0] = (byte)TipoEntrada.MouseRoda;
        BinaryPrimitives.WriteUInt16LittleEndian(corpo.AsSpan(1), x);
        BinaryPrimitives.WriteUInt16LittleEndian(corpo.AsSpan(3), y);
        BinaryPrimitives.WriteInt16LittleEndian(corpo.AsSpan(5), delta);
        return Montar(TipoMensagem.Entrada, corpo);
    }

    public static byte[] MontarEntradaTecla(ushort tecla, bool pressionado, bool estendida)
    {
        var corpo = new byte[5];
        corpo[0] = (byte)TipoEntrada.Tecla;
        BinaryPrimitives.WriteUInt16LittleEndian(corpo.AsSpan(1), tecla);
        corpo[3] = (byte)(pressionado ? 1 : 0);
        corpo[4] = (byte)(estendida ? 1 : 0);
        return Montar(TipoMensagem.Entrada, corpo);
    }

    /// <summary>Trava (ou destrava) o mouse/teclado do aluno durante o controle. O professor reenvia "ligar" de tempos em tempos.</summary>
    public static byte[] MontarEntradaTravar(bool ligar) =>
        Montar(TipoMensagem.Entrada, [(byte)TipoEntrada.Travar, (byte)(ligar ? 1 : 0)]);

    /// <summary>Lê um evento de controle remoto; null se o corpo estiver inconsistente.</summary>
    public static EventoEntrada? LerEntrada(ReadOnlySpan<byte> corpo)
    {
        if (corpo.Length < 1) return null;
        switch ((TipoEntrada)corpo[0])
        {
            case TipoEntrada.MouseMover when corpo.Length == 5:
                return new EventoEntrada(TipoEntrada.MouseMover,
                    BinaryPrimitives.ReadUInt16LittleEndian(corpo[1..]), BinaryPrimitives.ReadUInt16LittleEndian(corpo[3..]),
                    default, false, 0, 0, false);
            case TipoEntrada.MouseBotao when corpo.Length == 7 && corpo[5] <= (byte)BotaoMouse.Meio:
                return new EventoEntrada(TipoEntrada.MouseBotao,
                    BinaryPrimitives.ReadUInt16LittleEndian(corpo[1..]), BinaryPrimitives.ReadUInt16LittleEndian(corpo[3..]),
                    (BotaoMouse)corpo[5], corpo[6] != 0, 0, 0, false);
            case TipoEntrada.MouseRoda when corpo.Length == 7:
                return new EventoEntrada(TipoEntrada.MouseRoda,
                    BinaryPrimitives.ReadUInt16LittleEndian(corpo[1..]), BinaryPrimitives.ReadUInt16LittleEndian(corpo[3..]),
                    default, false, BinaryPrimitives.ReadInt16LittleEndian(corpo[5..]), 0, false);
            case TipoEntrada.Tecla when corpo.Length == 5:
                return new EventoEntrada(TipoEntrada.Tecla, 0, 0, default, corpo[3] != 0, 0,
                    BinaryPrimitives.ReadUInt16LittleEndian(corpo[1..]), corpo[4] != 0);
            case TipoEntrada.Travar when corpo.Length == 2:
                return new EventoEntrada(TipoEntrada.Travar, 0, 0, default, corpo[1] != 0, 0, 0, false);
            default:
                return null;
        }
    }

    static byte[] Montar(TipoMensagem tipo, ReadOnlySpan<byte> corpo)
    {
        var msg = new byte[4 + 1 + corpo.Length];
        BinaryPrimitives.WriteInt32LittleEndian(msg, 1 + corpo.Length);
        msg[4] = (byte)tipo;
        corpo.CopyTo(msg.AsSpan(5));
        return msg;
    }

    /// <summary>
    /// Lê uma mensagem para dentro de <paramref name="buffer"/> (cresce se precisar).
    /// Retorna o tipo e o tamanho do corpo, ou null se a conexão foi fechada.
    /// </summary>
    public static (TipoMensagem Tipo, int Tamanho)? Ler(Stream stream, ref byte[] buffer)
    {
        Span<byte> cab = stackalloc byte[5];
        try
        {
            stream.ReadExactly(cab);
        }
        catch (EndOfStreamException)
        {
            return null;
        }
        int tamanho = BinaryPrimitives.ReadInt32LittleEndian(cab);
        if (tamanho < 1 || tamanho > TamanhoMaximo)
            throw new InvalidDataException($"Mensagem com tamanho inválido: {tamanho}");
        int corpo = tamanho - 1;
        if (buffer.Length < corpo)
            buffer = new byte[Math.Max(corpo, buffer.Length * 2)];
        stream.ReadExactly(buffer, 0, corpo);
        return ((TipoMensagem)cab[4], corpo);
    }
}
