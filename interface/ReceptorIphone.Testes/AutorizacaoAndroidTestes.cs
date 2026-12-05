using ReceptorIphone;

namespace ReceptorIphone.Testes;

public class AutorizacaoAndroidTestes
{
    [Fact]
    public void ComecaPeloPin() => Assert.Equal(MetodoAndroid.Pin, AutorizacaoAndroid.Inicial);

    [Fact]
    public void TentativaSemPinQueNaoEspelhouPassaAPedirPermissao() =>
        Assert.Equal(MetodoAndroid.Permitir,
            AutorizacaoAndroid.Proximo(MetodoAndroid.Pin, new TentativaAndroid(PinMostrado: false, Espelhou: false, RecusadaPorNos: false)));

    [Fact]
    public void PinErradoOuCanceladoContinuaNoPin() =>
        Assert.Equal(MetodoAndroid.Pin,
            AutorizacaoAndroid.Proximo(MetodoAndroid.Pin, new TentativaAndroid(PinMostrado: true, Espelhou: false, RecusadaPorNos: false)));

    [Fact]
    public void RecusaNossaNaoMudaOMetodo() =>
        Assert.Equal(MetodoAndroid.Pin,
            AutorizacaoAndroid.Proximo(MetodoAndroid.Pin, new TentativaAndroid(PinMostrado: false, Espelhou: false, RecusadaPorNos: true)));

    [Fact]
    public void PermitirNaoVoltaParaOPin() =>
        Assert.Equal(MetodoAndroid.Permitir,
            AutorizacaoAndroid.Proximo(MetodoAndroid.Permitir, new TentativaAndroid(false, true, false)));

    [Fact]
    public void PermissaoSemRespostaRecusa()
    {
        var t0 = new DateTime(2026, 12, 4, 12, 0, 0);
        Assert.False(AutorizacaoAndroid.PermissaoVenceu(t0, t0.AddSeconds(59)));
        Assert.True(AutorizacaoAndroid.PermissaoVenceu(t0, t0.AddSeconds(60)));
    }

    // O celular que mostrou o codigo (ou foi permitido) e nunca mandou o
    // video nao segura a janela para sempre.
    [Fact]
    public void CodigoSemVideoVenceEmDoisMinutos()
    {
        var t0 = new DateTime(2026, 12, 4, 12, 0, 0);
        Assert.False(AutorizacaoAndroid.CodigoVenceu(t0, t0.AddSeconds(119)));
        Assert.True(AutorizacaoAndroid.CodigoVenceu(t0, t0.AddSeconds(120)));
    }
}
