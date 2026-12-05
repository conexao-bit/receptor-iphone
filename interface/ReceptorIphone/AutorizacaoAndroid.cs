namespace ReceptorIphone;

/// <summary>Como o Android prova que quem espelha ve' a tela do PC.</summary>
public enum MetodoAndroid
{
    /// <summary>O celular digita o PIN que a janela mostra.</summary>
    Pin,

    /// <summary>A janela pergunta "&lt;aparelho&gt; quer espelhar" e espera o clique.</summary>
    Permitir,
}

/// <summary>
/// Como terminou uma tentativa de conexao do Android. RecusadaPorNos: a
/// janela desligou a conexao (celular a mais, Recusar, prazo vencido).
/// </summary>
public sealed record TentativaAndroid(bool PinMostrado, bool Espelhou, bool RecusadaPorNos);

/// <summary>
/// Escolha do metodo. Comeca pelo PIN; o aparelho que nao chega a pedir o
/// PIN (a tentativa termina sem PIN, sem video e sem recusa nossa) passa a
/// ser aprovado na janela. Vale so' enquanto a janela esta' aberta: nada
/// vai para o disco, e nunca volta ao PIN na mesma abertura.
/// </summary>
public static class AutorizacaoAndroid
{
    public const int PrazoPermissaoSegundos = 60;

    /// <summary>Codigo na tela, ou permitido, sem o video chegar.</summary>
    public const int PrazoCodigoSegundos = 120;

    public static MetodoAndroid Inicial => MetodoAndroid.Pin;

    public static MetodoAndroid Proximo(MetodoAndroid atual, TentativaAndroid tentativa) =>
        atual == MetodoAndroid.Pin && tentativa is { PinMostrado: false, Espelhou: false, RecusadaPorNos: false }
            ? MetodoAndroid.Permitir
            : atual;

    public static bool PermissaoVenceu(DateTime pediuEm, DateTime agora) =>
        agora - pediuEm >= TimeSpan.FromSeconds(PrazoPermissaoSegundos);

    public static bool CodigoVenceu(DateTime desde, DateTime agora) =>
        agora - desde >= TimeSpan.FromSeconds(PrazoCodigoSegundos);
}
