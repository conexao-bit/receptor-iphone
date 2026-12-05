using System.Runtime.Versioning;
using Windows.Foundation;
using Windows.Foundation.Metadata;
using Windows.Media.Core;
using Windows.Media.Miracast;

namespace ReceptorIphone;

/// <summary>
/// O Android pelo Miracast do Windows, enquanto a janela esta' aberta.
/// Os eventos do WinRT chegam fora da thread da janela: esta classe nao toca
/// em controles, quem assina os eventos faz o BeginInvoke.
/// Um celular por vez: a conexao que chega com outro na janela (ou quando
/// PodeAceitar diz nao) e' desligada na hora.
/// O que ainda nao foi conferido com um celular esta' em docs/miracast.md.
/// </summary>
[SupportedOSPlatform("windows10.0.18362.0")] // o MiracastReceiver chegou no 1903
public sealed class RecepcaoMiracast : IDisposable
{
    private readonly object _trava = new();
    private readonly MiracastReceiver _receptor = new();
    private MiracastReceiverSession? _sessao;
    private string _nome = "";
    private MetodoAndroid _metodo = AutorizacaoAndroid.Inicial;

    // A tentativa em andamento (um celular por vez).
    private MiracastReceiverConnection? _atual;
    private string? _atualMac;
    private bool _pinMostrado, _espelhou, _recusadaPorNos;
    private Deferral? _adiamento;

    // Conexoes que a janela desligou por ja' ter um celular: o fim delas nao
    // e' uma tentativa que conte para a escolha do metodo.
    private readonly HashSet<string> _desligadasPorNos = [];

    /// <summary>Consultada a cada conexao nova; false desliga na hora.</summary>
    public Func<bool>? PodeAceitar { get; set; }

    /// <summary>Eventos Android* para EstadoJanela.Proximo.</summary>
    public event Action<Evento>? AoEvento;

    /// <summary>Uma tentativa terminou: base para AutorizacaoAndroid.Proximo.</summary>
    public event Action<TentativaAndroid>? AoFimDaTentativa;

    /// <summary>O video do celular aceito.</summary>
    public event Action<MediaSource>? AoVideo;

    /// <summary>
    /// Este PC recebe Miracast? RECEPTOR_SEM_MIRACAST=1 simula que nao
    /// (conferencia manual). Windows anterior ao 1903 tambem nao.
    /// </summary>
    [SupportedOSPlatformGuard("windows10.0.18362.0")]
    public static bool Suportado()
    {
        if (Environment.GetEnvironmentVariable("RECEPTOR_SEM_MIRACAST") == "1") return false;
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 18362)) return false;
        try
        {
            if (!ApiInformation.IsTypePresent("Windows.Media.Miracast.MiracastReceiver")) return false;
            return new MiracastReceiver().GetStatus().WiFiStatus == MiracastReceiverWiFiStatus.MiracastSupported;
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>Aplica o nome e o metodo e comeca a escutar. False se o Windows recusar.</summary>
    public async Task<bool> IniciarAsync(string nome, MetodoAndroid metodo)
    {
        _nome = nome;
        return await AbrirAsync(metodo);
    }

    /// <summary>Troca o metodo (PIN para Permitir) e volta a escutar.</summary>
    public async Task TrocarMetodoAsync(MetodoAndroid metodo) => await AbrirAsync(metodo);

    private async Task<bool> AbrirAsync(MetodoAndroid metodo)
    {
        try
        {
            FecharSessao();
            _metodo = metodo;
            var ajustes = _receptor.GetDefaultSettings();
            ajustes.FriendlyName = _nome;
            ajustes.ModelName = "Receptor de Tela";
            ajustes.AuthorizationMethod = metodo == MetodoAndroid.Pin
                ? MiracastReceiverAuthorizationMethod.PinDisplayRequired
                : MiracastReceiverAuthorizationMethod.ConfirmConnection;
            ajustes.RequireAuthorizationFromKnownTransmitters = true;
            var aplicou = await _receptor.DisconnectAllAndApplySettingsAsync(ajustes);
            if (aplicou.Status != MiracastReceiverApplySettingsStatus.Success) return false;

            var sessao = _receptor.CreateSession(null);
            sessao.MaxSimultaneousConnections = 1;
            sessao.AllowConnectionTakeover = false;
            sessao.ConnectionCreated += ConexaoCriada;
            sessao.MediaSourceCreated += VideoCriado;
            sessao.Disconnected += Desconectou;
            lock (_trava) _sessao = sessao;
            var iniciou = await sessao.StartAsync();
            return iniciou.Status == MiracastReceiverSessionStartStatus.Success;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private void ConexaoCriada(MiracastReceiverSession s, MiracastReceiverConnectionCreatedEventArgs e)
    {
        var conexao = e.Connection;
        var aparelho = conexao.Transmitter?.Name is { Length: > 0 } n ? n : "Um celular";
        var mac = conexao.Transmitter?.MacAddress;
        Evento? evento = null;
        lock (_trava)
        {
            var livre = _atual is null && (PodeAceitar?.Invoke() ?? true);
            if (!livre)
            {
                if (mac is not null) _desligadasPorNos.Add(mac);
                Desligar(conexao);
                return;
            }
            _atual = conexao;
            _atualMac = mac;
            _pinMostrado = _espelhou = _recusadaPorNos = false;
            if (!string.IsNullOrEmpty(e.Pin))
            {
                _pinMostrado = true;
                evento = new AndroidPin(aparelho, e.Pin);
            }
            else if (_metodo == MetodoAndroid.Permitir)
            {
                // Nada aparece sem o clique: o adiamento segura a conexao.
                _adiamento = e.GetDeferral();
                evento = new AndroidPedido(aparelho);
            }
        }
        if (evento is not null) AoEvento?.Invoke(evento);
    }

    private void VideoCriado(MiracastReceiverSession s, MiracastReceiverMediaSourceCreatedEventArgs e)
    {
        lock (_trava)
        {
            if (!EhAAtual(e.Connection)) return;
            _espelhou = true;
        }
        AoEvento?.Invoke(new AndroidEspelhando());
        AoVideo?.Invoke(e.MediaSource);
    }

    private void Desconectou(MiracastReceiverSession s, MiracastReceiverDisconnectedEventArgs e)
    {
        TentativaAndroid tentativa;
        var mac = e.Connection?.Transmitter?.MacAddress;
        lock (_trava)
        {
            if (_atual is not null && EhAAtual(e.Connection))
            {
                tentativa = new TentativaAndroid(_pinMostrado, _espelhou, _recusadaPorNos);
                LimparAtual();
            }
            else if (mac is not null && _desligadasPorNos.Remove(mac))
            {
                return;
            }
            else if (_atual is null)
            {
                // Terminou sem ConnectionCreated: o aparelho nao chegou ao PIN.
                tentativa = new TentativaAndroid(false, false, false);
            }
            else
            {
                return; // outra conexao enquanto um celular esta' na janela
            }
        }
        AoEvento?.Invoke(new AndroidDesconectou());
        AoFimDaTentativa?.Invoke(tentativa);
    }

    /// <summary>A pessoa clicou em Permitir.</summary>
    public void Permitir()
    {
        lock (_trava)
        {
            _adiamento?.Complete();
            _adiamento = null;
        }
    }

    /// <summary>A pessoa clicou em Recusar (ou o prazo venceu).</summary>
    public void Recusar()
    {
        TentativaAndroid tentativa;
        lock (_trava)
        {
            if (_atual is null) return;
            _recusadaPorNos = true;
            tentativa = new TentativaAndroid(_pinMostrado, _espelhou, true);
            if (_atualMac is not null) _desligadasPorNos.Add(_atualMac);
            Desligar(_atual);
            _adiamento?.Complete();
            _adiamento = null;
            LimparAtual();
        }
        AoEvento?.Invoke(new AndroidRecusado());
        AoFimDaTentativa?.Invoke(tentativa);
    }

    private bool EhAAtual(MiracastReceiverConnection? conexao) =>
        conexao is not null && (ReferenceEquals(conexao, _atual)
            || (_atualMac is not null && conexao.Transmitter?.MacAddress == _atualMac));

    private void LimparAtual()
    {
        _atual = null;
        _atualMac = null;
        _adiamento = null;
    }

    private static void Desligar(MiracastReceiverConnection conexao)
    {
        try { conexao.Disconnect(MiracastReceiverDisconnectReason.Finished); }
        catch (Exception) { } // ja' caiu
    }

    private void FecharSessao()
    {
        MiracastReceiverSession? sessao;
        lock (_trava)
        {
            sessao = _sessao;
            _sessao = null;
            _adiamento?.Complete();
            LimparAtual();
            _desligadasPorNos.Clear();
        }
        if (sessao is null) return;
        sessao.ConnectionCreated -= ConexaoCriada;
        sessao.MediaSourceCreated -= VideoCriado;
        sessao.Disconnected -= Desconectou;
        try { sessao.Dispose(); } catch (Exception) { }
    }

    public void Dispose() => FecharSessao();
}
