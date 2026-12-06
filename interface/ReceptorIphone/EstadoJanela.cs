namespace ReceptorIphone;

/// <summary>O que a janela mostra por cima do video.</summary>
public abstract record EstadoJanela
{
    /// <summary>
    /// Estado seguinte depois de um evento do uxplay ou do Miracast. Um
    /// celular por vez: com um na janela (ou mostrando o codigo dele), os
    /// eventos do outro nao mudam nada.
    /// </summary>
    public static EstadoJanela Proximo(EstadoJanela atual, Evento evento)
    {
        var doAndroid = EhDoAndroid(atual);
        var podeComecarAndroid = atual is Esperando or PedindoPermissao or MostrandoCodigo { Origem: Origem.Android };
        return evento switch
        {
            CodigoPedido c when !doAndroid => new MostrandoCodigo(c.Codigo),
            Espelhando when !doAndroid => new Transmitindo(),
            // Depois do PIN o iPhone fecha e reabre a conexao para mandar o
            // codigo: so' a queda de quem ja' espelhava volta a esperar.
            Desconectou when atual is Transmitindo { Origem: Origem.Iphone } => new Esperando(),

            // Codigo novo (PIN errado, nova tentativa) so' antes do video.
            AndroidPin p when podeComecarAndroid => new MostrandoCodigo(p.Pin, Origem.Android),
            AndroidPedido p when podeComecarAndroid => new PedindoPermissao(p.Aparelho),
            AndroidPermitido when atual is PedindoPermissao p => p with { Permitido = true },
            // Nada aparece sem o clique: so' o pedido ja' permitido vira video.
            AndroidEspelhando when atual is PedindoPermissao { Permitido: false } => atual,
            AndroidEspelhando when doAndroid => new Transmitindo(Origem.Android),
            AndroidDesconectou or AndroidRecusado when doAndroid => new Esperando(),
            _ => atual,
        };
    }

    /// <summary>Um Android novo so' entra com a janela esperando.</summary>
    public static bool AceitaAndroid(EstadoJanela atual) => atual is Esperando;

    /// <summary>
    /// O tamanho mandado por um celular so' mexe na janela se a tela na
    /// janela e' dele (o iPhone manda Geometria mesmo sem espelhar).
    /// </summary>
    public static bool TamanhoVale(EstadoJanela atual, Evento evento) => evento switch
    {
        Geometria => !EhDoAndroid(atual),
        AndroidGeometria => atual is Transmitindo { Origem: Origem.Android },
        _ => false,
    };

    /// <summary>
    /// Sem celular, a janela volta ao tamanho com que abriu: o tamanho do
    /// celular que saiu (deitado, por exemplo) nao fica para tras.
    /// </summary>
    public static bool VoltaAoTamanhoInicial(EstadoJanela anterior, EstadoJanela novo) =>
        novo is Esperando && anterior is not Esperando;

    static bool EhDoAndroid(EstadoJanela atual) =>
        atual is PedindoPermissao or MostrandoCodigo { Origem: Origem.Android } or Transmitindo { Origem: Origem.Android };
}

/// <summary>Esperando um celular: o nome e o caminho no iPhone e no Android.</summary>
public sealed record Esperando : EstadoJanela;

/// <summary>Um celular pediu o codigo: ele em letra grande.</summary>
public sealed record MostrandoCodigo(string Codigo, Origem Origem = Origem.Iphone) : EstadoJanela;

/// <summary>Um Android sem PIN quer espelhar: Permitir ou Recusar (Permitido: ja' clicou).</summary>
public sealed record PedindoPermissao(string Aparelho, bool Permitido = false) : EstadoJanela;

/// <summary>O video do celular na janela, sem nada por cima.</summary>
public sealed record Transmitindo(Origem Origem = Origem.Iphone) : EstadoJanela;
