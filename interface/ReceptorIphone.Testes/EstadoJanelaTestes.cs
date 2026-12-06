using ReceptorIphone;

namespace ReceptorIphone.Testes;

public class EstadoJanelaTestes
{
    [Fact]
    public void CodigoPedidoMostraOCodigo() =>
        Assert.Equal(new MostrandoCodigo("1405"),
            EstadoJanela.Proximo(new Esperando(), new CodigoPedido("1405")));

    // No teste de 2026-11-26 o uxplay imprimiu "Connection closed on socket"
    // logo depois do PIN: o iPhone reconecta para mandar o codigo. O codigo
    // nao pode sumir enquanto a pessoa digita.
    [Fact]
    public void QuedaDuranteOCodigoMantemOCodigo() =>
        Assert.Equal(new MostrandoCodigo("1405"),
            EstadoJanela.Proximo(new MostrandoCodigo("1405"), new Desconectou()));

    [Fact]
    public void EspelhandoEscondeOCodigo() =>
        Assert.IsType<Transmitindo>(
            EstadoJanela.Proximo(new MostrandoCodigo("1405"), new Espelhando()));

    [Fact]
    public void QuedaDepoisDeEspelharVoltaAEsperar() =>
        Assert.IsType<Esperando>(
            EstadoJanela.Proximo(new Transmitindo(), new Desconectou()));

    [Fact]
    public void ConectandoEGeometriaNaoMudamOEstado()
    {
        Assert.Equal(new MostrandoCodigo("1"),
            EstadoJanela.Proximo(new MostrandoCodigo("1"), new Conectando("iPhone")));
        Assert.IsType<Transmitindo>(
            EstadoJanela.Proximo(new Transmitindo(), new Geometria(500, 1080)));
    }

    [Fact]
    public void AndroidPinMostraOCodigoDoAndroid() =>
        Assert.Equal(new MostrandoCodigo("4821", Origem.Android),
            EstadoJanela.Proximo(new Esperando(), new AndroidPin("Galaxy S26 Ultra", "4821")));

    [Fact]
    public void AndroidPedidoPedePermissao() =>
        Assert.Equal(new PedindoPermissao("Galaxy S26 Ultra"),
            EstadoJanela.Proximo(new Esperando(), new AndroidPedido("Galaxy S26 Ultra")));

    [Fact]
    public void AndroidEspelhandoDepoisDoCodigoOuDaPermissao()
    {
        Assert.Equal(new Transmitindo(Origem.Android),
            EstadoJanela.Proximo(new MostrandoCodigo("4821", Origem.Android), new AndroidEspelhando()));
        Assert.Equal(new Transmitindo(Origem.Android),
            EstadoJanela.Proximo(new PedindoPermissao("X", Permitido: true), new AndroidEspelhando()));
    }

    // Nada aparece sem o clique: video que chega antes do Permitir nao entra.
    [Fact]
    public void EspelhandoSemPermitirNaoMostraOVideo() =>
        Assert.Equal(new PedindoPermissao("X"),
            EstadoJanela.Proximo(new PedindoPermissao("X"), new AndroidEspelhando()));

    [Fact]
    public void PermitirMarcaOPedido() =>
        Assert.Equal(new PedindoPermissao("X", Permitido: true),
            EstadoJanela.Proximo(new PedindoPermissao("X"), new AndroidPermitido()));

    [Fact]
    public void AndroidDesconectouVoltaAEsperarDeQualquerEstadoDoAndroid()
    {
        Assert.IsType<Esperando>(EstadoJanela.Proximo(new Transmitindo(Origem.Android), new AndroidDesconectou()));
        Assert.IsType<Esperando>(EstadoJanela.Proximo(new MostrandoCodigo("1", Origem.Android), new AndroidDesconectou()));
        Assert.IsType<Esperando>(EstadoJanela.Proximo(new PedindoPermissao("X"), new AndroidDesconectou()));
    }

    [Fact]
    public void RecusarAPermissaoVoltaAEsperar() =>
        Assert.IsType<Esperando>(EstadoJanela.Proximo(new PedindoPermissao("X"), new AndroidRecusado()));

    [Fact]
    public void AndroidDuranteIphoneNaoMudaNada()
    {
        foreach (var atual in new EstadoJanela[] { new Transmitindo(), new MostrandoCodigo("1405") })
        {
            Assert.False(EstadoJanela.AceitaAndroid(atual));
            Assert.Equal(atual, EstadoJanela.Proximo(atual, new AndroidPin("X", "9")));
            Assert.Equal(atual, EstadoJanela.Proximo(atual, new AndroidPedido("X")));
            Assert.Equal(atual, EstadoJanela.Proximo(atual, new AndroidEspelhando()));
            Assert.Equal(atual, EstadoJanela.Proximo(atual, new AndroidDesconectou()));
        }
        Assert.True(EstadoJanela.AceitaAndroid(new Esperando()));
        Assert.False(EstadoJanela.AceitaAndroid(new Transmitindo(Origem.Android)));
        Assert.False(EstadoJanela.AceitaAndroid(new PedindoPermissao("X")));
    }

    [Fact]
    public void IphoneDuranteAndroidNaoMudaNada()
    {
        foreach (var atual in new EstadoJanela[] {
            new Transmitindo(Origem.Android), new MostrandoCodigo("1", Origem.Android), new PedindoPermissao("X") })
        {
            Assert.Equal(atual, EstadoJanela.Proximo(atual, new CodigoPedido("1405")));
            Assert.Equal(atual, EstadoJanela.Proximo(atual, new Espelhando()));
            Assert.Equal(atual, EstadoJanela.Proximo(atual, new Desconectou()));
        }
    }

    [Fact]
    public void TamanhoSoDaOrigemQueEspelha()
    {
        Assert.True(EstadoJanela.TamanhoVale(new Esperando(), new Geometria(500, 1080)));
        Assert.True(EstadoJanela.TamanhoVale(new Transmitindo(), new Geometria(500, 1080)));
        Assert.False(EstadoJanela.TamanhoVale(new Transmitindo(Origem.Android), new Geometria(500, 1080)));
        Assert.True(EstadoJanela.TamanhoVale(new Transmitindo(Origem.Android), new AndroidGeometria(1080, 2340)));
        Assert.False(EstadoJanela.TamanhoVale(new Transmitindo(), new AndroidGeometria(1080, 2340)));
    }

    // Um celular por vez: um PIN ou pedido novo nao tira da janela o Android
    // que ja' espelha.
    [Fact]
    public void PedidoDeOutroAndroidNaoTiraOVideo()
    {
        var atual = new Transmitindo(Origem.Android);
        Assert.Equal(atual, EstadoJanela.Proximo(atual, new AndroidPin("Outro", "1111")));
        Assert.Equal(atual, EstadoJanela.Proximo(atual, new AndroidPedido("Outro")));
    }

    // Sem celular, a janela volta ao tamanho com que abriu.
    [Fact]
    public void VoltaAoTamanhoInicialQuandoOCelularSai()
    {
        Assert.True(EstadoJanela.VoltaAoTamanhoInicial(new Transmitindo(Origem.Android), new Esperando()));
        Assert.True(EstadoJanela.VoltaAoTamanhoInicial(new Transmitindo(), new Esperando()));
        Assert.True(EstadoJanela.VoltaAoTamanhoInicial(new MostrandoCodigo("1234"), new Esperando()));
        Assert.False(EstadoJanela.VoltaAoTamanhoInicial(new Esperando(), new Esperando()));
        Assert.False(EstadoJanela.VoltaAoTamanhoInicial(new Esperando(), new Transmitindo()));
    }
}
