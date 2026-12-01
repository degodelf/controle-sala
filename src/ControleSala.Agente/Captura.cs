using AVFrame = FFmpeg.AutoGen.AVFrame;

namespace ControleSala.Agente;

/// <summary>
/// Como o agente pega a imagem da tela. Há dois jeitos: <see cref="CapturaDxgi"/> (rápido, pela placa de vídeo) e
/// <see cref="CapturaGdi"/> (simples, pelo processador), para PCs antigos cuja placa não deixa usar o rápido.
/// </summary>
abstract class Captura : IDisposable
{
    /// <summary>Tamanho da transmissão em tela cheia (sempre par, exigência do NV12).</summary>
    public abstract int Largura { get; }
    public abstract int Altura { get; }
    /// <summary>Placa de vídeo (ou o jeito de capturar), para o log.</summary>
    public abstract string Adaptador { get; }
    public bool TemImagem { get; protected set; }
    /// <summary>Momento (Stopwatch) em que a imagem atual foi capturada.</summary>
    public long MomentoCaptura { get; protected set; }

    /// <summary>
    /// Espera até <paramref name="timeoutMs"/> por uma tela nova e, se veio, guarda a imagem.
    /// Retorna false se nada mudou na tela.
    /// </summary>
    public abstract bool Capturar(int timeoutMs);

    /// <summary>Cria uma saída NV12 do tamanho pedido (tela cheia, miniatura...).</summary>
    public abstract SaidaVideo CriarSaida(int largura, int altura, bool qualidade);

    public abstract void Dispose();
}

/// <summary>Converte a última imagem capturada para NV12 num tamanho fixo e entrega ao encoder.</summary>
abstract unsafe class SaidaVideo : IDisposable
{
    public abstract int Largura { get; }
    public abstract int Altura { get; }

    /// <summary>Prepara a conversão da imagem capturada mais recente.</summary>
    public abstract void Atualizar();

    /// <summary>Copia o NV12 para o quadro do encoder.</summary>
    public abstract void CopiarPara(AVFrame* quadro);

    public abstract void Dispose();
}
