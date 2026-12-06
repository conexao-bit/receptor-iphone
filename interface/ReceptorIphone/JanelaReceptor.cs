namespace ReceptorIphone;

/// <summary>
/// A unica janela do receptor, do comeco ao fim: e' ela que a pessoa
/// compartilha na chamada. O iPhone: o uxplay cria a janela de video dele e
/// ela e' encaixada no painel _video (EncaixeDoVideo). O Android: o Miracast
/// do Windows, desenhado por composicao no painel _videoAndroid
/// (VideoComposto). Por cima, enquanto nao ha' video, o passo a passo, o
/// codigo ou o pedido de permissao. Um celular por vez; o celular parar e
/// voltar nao fecha a janela, entao o compartilhamento nao cai.
/// </summary>
public sealed class JanelaReceptor : Form
{
    public const string Titulo = "Celular — Conexão Tech";

    /// <summary>
    /// A sessao Miracast liga com a janela. A medida da chamada (escutar
    /// piora o Wi-Fi?) ficou para a validacao: docs/miracast.md.
    /// </summary>
    private const bool LigarMiracastAoAbrir = true;

    private readonly Panel _video = new() { Dock = DockStyle.Fill, BackColor = Color.Black };
    private readonly Panel _videoAndroid = new() { Dock = DockStyle.Fill, BackColor = Color.Black, Visible = false };
    private readonly Panel _aviso = new() { Dock = DockStyle.Fill, BackColor = Color.FromArgb(17, 18, 20) };
    private readonly Label _titulo = Rotulo(16, FontStyle.Bold);
    private readonly Label _texto = Rotulo(12, FontStyle.Regular);
    private readonly Label _codigo = Rotulo(48, FontStyle.Bold);
    private readonly Button _ligar = new()
    {
        Text = "Ligar de novo",
        AutoSize = true,
        Visible = false,
        Font = new Font("Segoe UI", 12),
        ForeColor = Color.White,
        BackColor = Color.FromArgb(88, 101, 242),
        FlatStyle = FlatStyle.Flat,
        Padding = new Padding(12, 6, 12, 6),
    };
    private readonly Button _permitir = Botao("Permitir", Color.FromArgb(88, 101, 242));
    private readonly Button _recusar = Botao("Recusar", Color.FromArgb(64, 66, 73));
    private readonly FlowLayoutPanel _botoes = new() { AutoSize = true, Visible = false, Margin = new Padding(0) };

    private readonly string _nome = Argumentos.NomeNoIphone(Environment.MachineName);
    private ProcessoUxplay? _processo;
    private EstadoJanela _estado = new Esperando();
    private bool _parou;
    private IntPtr _janelaDoVideo;

    // Android (Miracast). _android diz o que a espera mostra sobre ele.
    private enum SituacaoAndroid { SemSuporte, Ligando, Ligado, Falhou }
    private SituacaoAndroid _android = SituacaoAndroid.SemSuporte;
    private RecepcaoMiracast? _miracast;
    private VideoComposto? _composto;
    private MetodoAndroid _metodo = AutorizacaoAndroid.Inicial;
    private bool _trocouParaPermitir;
    private DateTime _pediuEm; // inicio da espera atual (pedido, codigo ou permitido)
    private readonly System.Windows.Forms.Timer _prazo = new() { Interval = 1000 };

    // O uxplay cria (e pode recriar) a janela de video a cada espelhamento:
    // a procura repete enquanto ele roda e encaixa a que aparecer.
    private readonly System.Windows.Forms.Timer _procura = new() { Interval = 200 };

    public JanelaReceptor()
    {
        Text = Titulo;
        BackColor = Color.Black;
        // Tamanho e posicao no OnLoad: ler a tela aqui criaria a janela, e o
        // CenterScreen centralizava o tamanho padrao antes de ela crescer.
        StartPosition = FormStartPosition.Manual;
        MinimumSize = new Size(240, 320);

        var coluna = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            Padding = new Padding(24),
            AutoScroll = true,
        };
        _botoes.Controls.AddRange([_permitir, _recusar]);
        coluna.Controls.AddRange([_titulo, _texto, _codigo, _botoes, _ligar]);
        coluna.Resize += (_, _) =>
        {
            foreach (Control c in coluna.Controls)
                c.MaximumSize = new Size(Math.Max(100, coluna.ClientSize.Width - 48), 0);
        };
        _aviso.Controls.Add(coluna);

        Controls.Add(_video);
        Controls.Add(_videoAndroid);
        Controls.Add(_aviso);
        _aviso.BringToFront();

        _procura.Tick += (_, _) => EncaixarVideo();
        _video.Resize += (_, _) =>
        {
            if (EncaixeDoVideo.Encaixada(_janelaDoVideo, _video.Handle))
                EncaixeDoVideo.Ajustar(_janelaDoVideo, _video.ClientSize);
        };
        _ligar.Click += (_, _) => Ligar();
        _permitir.Click += (_, _) =>
        {
            Tratar(new AndroidPermitido());
            if (Tem1903) _miracast?.Permitir();
        };
        _recusar.Click += (_, _) => RecusarAndroid();
        _prazo.Tick += (_, _) =>
        {
            var agora = DateTime.Now;
            var venceu = _estado switch
            {
                PedindoPermissao { Permitido: false } => AutorizacaoAndroid.PermissaoVenceu(_pediuEm, agora),
                PedindoPermissao or MostrandoCodigo { Origem: Origem.Android } => AutorizacaoAndroid.CodigoVenceu(_pediuEm, agora),
                _ => false,
            };
            if (venceu) RecusarAndroid();
        };
        Shown += async (_, _) =>
        {
            Ligar();
            await LigarAndroid();
        };
        Mostrar();
    }

    /// <summary>O MiracastReceiver chegou no Windows 10 1903.</summary>
    [System.Runtime.Versioning.SupportedOSPlatformGuard("windows10.0.18362.0")]
    private static bool Tem1903 => OperatingSystem.IsWindowsVersionAtLeast(10, 0, 18362);

    private static Button Botao(string texto, Color fundo) => new()
    {
        Text = texto,
        AutoSize = true,
        Font = new Font("Segoe UI", 12),
        ForeColor = Color.White,
        BackColor = fundo,
        FlatStyle = FlatStyle.Flat,
        Padding = new Padding(12, 6, 12, 6),
        Margin = new Padding(0, 0, 12, 0),
    };

    private async Task LigarAndroid()
    {
        if (!LigarMiracastAoAbrir || !RecepcaoMiracast.Suportado()) return;
        _android = SituacaoAndroid.Ligando;
        Mostrar();
        try
        {
            _composto = new VideoComposto(_videoAndroid);
            _composto.AoTamanho += (l, a) => NaJanela(() => Tratar(new AndroidGeometria(l, a)));
            _composto.AoFalha += () => NaJanela(() => { if (Tem1903) _miracast?.Encerrar(); });
            var miracast = new RecepcaoMiracast();
            // Lido na thread do WinRT: a leitura de uma referencia basta.
            miracast.PodeAceitar = () => EstadoJanela.AceitaAndroid(_estado);
            miracast.AoEvento += e => NaJanela(() => Tratar(e));
            miracast.AoVideo += fonte => NaJanela(() => _composto?.Mostrar(fonte));
            miracast.AoFimDaTentativa += t => NaJanela(() => FimDaTentativa(t));
            _miracast = miracast;
            _android = await miracast.IniciarAsync(_nome, _metodo) ? SituacaoAndroid.Ligado : SituacaoAndroid.Falhou;
        }
        catch (Exception)
        {
            _android = SituacaoAndroid.Falhou;
        }
        Mostrar();
    }

    private async void FimDaTentativa(TentativaAndroid tentativa)
    {
        var proximo = AutorizacaoAndroid.Proximo(_metodo, tentativa);
        if (proximo == _metodo || _miracast is null || !Tem1903) return;
        _metodo = proximo;
        _trocouParaPermitir = proximo == MetodoAndroid.Permitir;
        Mostrar();
        var trocou = false;
        try { trocou = await _miracast.TrocarMetodoAsync(proximo); }
        catch (Exception) { }
        if (!trocou)
        {
            _android = SituacaoAndroid.Falhou;
            Mostrar();
        }
    }

    /// <summary>Recusar, ou o prazo venceu. Sem celular na sessao, a janela volta sozinha.</summary>
    private void RecusarAndroid()
    {
        var recusou = Tem1903 && _miracast is not null && _miracast.Recusar();
        if (!recusou) Tratar(new AndroidRecusado());
    }

    private static Label Rotulo(float tamanho, FontStyle estilo) => new()
    {
        AutoSize = true,
        ForeColor = Color.White,
        Font = new Font("Segoe UI", tamanho, estilo),
        Margin = new Padding(0, 0, 0, 16),
    };

    private Size AreaDeTrabalho() => Screen.FromControl(this).WorkingArea.Size;

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        // O monitor onde esta' o mouse: o de onde a pessoa abriu o receptor.
        var area = Screen.FromPoint(Cursor.Position).WorkingArea;
        ClientSize = Medidas.AreaDoVideo(0, 0, area.Size);
        Location = Medidas.NoCentro(Size, area);
    }

    private void Ligar()
    {
        _processo?.Dispose();
        _parou = false;
        // So' a tela do iPhone volta a esperar: o Android na janela continua.
        if (_estado is MostrandoCodigo { Origem: Origem.Iphone } or Transmitindo { Origem: Origem.Iphone })
        {
            _estado = new Esperando();
            AjustarTamanho(0, 0);
        }
        Mostrar();

        var pasta = Path.GetDirectoryName(CaminhoDoUxplay())!;
        var plugins = Path.Combine(pasta, "lib", "gstreamer-1.0");
        var ambiente = new Dictionary<string, string>
        {
            // As DLLs moram ao lado do uxplay.exe.
            ["PATH"] = pasta + Path.PathSeparator + Environment.GetEnvironmentVariable("PATH"),
        };
        if (Directory.Exists(plugins))
        {
            // So' os plugins do pacote, nunca um GStreamer instalado na maquina.
            ambiente["GST_PLUGIN_PATH"] = plugins;
            ambiente["GST_PLUGIN_SYSTEM_PATH"] = "";
            ambiente["GST_REGISTRY"] = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Receptor iPhone", "registry.bin");
        }

        var args = Argumentos.Montar(_nome, Argumentos.MacAleatorio(Random.Shared));
        var processo = new ProcessoUxplay(CaminhoDoUxplay(), args, ambiente);
        processo.AoEvento += e => NaJanela(() => Tratar(e));
        processo.AoSair += _ => NaJanela(() =>
        {
            if (!ReferenceEquals(processo, _processo)) return;
            _parou = true;
            _procura.Stop();
            Mostrar();
        });
        _processo = processo;
        _janelaDoVideo = IntPtr.Zero;
        try
        {
            processo.Iniciar();
            _procura.Start();
        }
        catch (Exception)
        {
            _parou = true;
            Mostrar();
        }
    }

    /// <summary>uxplay\uxplay.exe ao lado do programa; RECEPTOR_UXPLAY no desenvolvimento.</summary>
    private static string CaminhoDoUxplay() =>
        Environment.GetEnvironmentVariable("RECEPTOR_UXPLAY")
        ?? Path.Combine(AppContext.BaseDirectory, "uxplay", "uxplay.exe");

    private void EncaixarVideo()
    {
        if (_processo is not { Pid: > 0 } p) return;
        if (EncaixeDoVideo.Encaixada(_janelaDoVideo, _video.Handle)) return;
        var j = EncaixeDoVideo.Procurar(p.Pid, EncaixeDoVideo.ClasseDoGStreamer);
        if (j == IntPtr.Zero) return;
        EncaixeDoVideo.Encaixar(j, _video.Handle, _video.ClientSize);
        _janelaDoVideo = j;
    }

    private void NaJanela(Action a)
    {
        if (IsDisposed) return;
        try { BeginInvoke(a); } catch (InvalidOperationException) { } // fechando
    }

    private void Tratar(Evento e)
    {
        if (EstadoJanela.TamanhoVale(_estado, e))
        {
            if (e is Geometria g) AjustarTamanho(g.Largura, g.Altura);
            if (e is AndroidGeometria a) AjustarTamanho(a.Largura, a.Altura);
        }
        if (e is AndroidPin or AndroidPedido) _trocouParaPermitir = false;
        var antes = _estado;
        _estado = EstadoJanela.Proximo(_estado, e);
        // Pedido, codigo do Android ou permitido sem video: cada um com prazo.
        var esperando = _estado is PedindoPermissao or MostrandoCodigo { Origem: Origem.Android };
        if (esperando && !Equals(antes, _estado))
        {
            _pediuEm = DateTime.Now;
            _prazo.Start();
        }
        else if (!esperando)
        {
            _prazo.Stop();
        }
        if (antes is Transmitindo { Origem: Origem.Android } && _estado is not Transmitindo { Origem: Origem.Android })
            _composto?.Parar();
        if (EstadoJanela.VoltaAoTamanhoInicial(antes, _estado)) AjustarTamanho(0, 0);
        Mostrar();
    }

    private void AjustarTamanho(int largura, int altura)
    {
        if (WindowState != FormWindowState.Normal) return;
        var centro = new Point(Left + Width / 2, Top + Height / 2);
        ClientSize = Medidas.AreaDoVideo(largura, altura, AreaDeTrabalho());
        Location = new Point(centro.X - Width / 2, centro.Y - Height / 2);
    }

    private void Mostrar()
    {
        var android = _estado is Transmitindo { Origem: Origem.Android };
        _videoAndroid.Visible = android;
        _video.Visible = !android;
        _botoes.Visible = false;
        // O uxplay parado nao cobre o Android que esta' na janela.
        if (_parou && !android && _estado is not PedindoPermissao && _estado is not MostrandoCodigo { Origem: Origem.Android })
        {
            // So' o receptor do iPhone (o uxplay) para; o do Android e' outro.
            _titulo.Text = "O receptor do iPhone parou.";
            _texto.Text = (_android == SituacaoAndroid.Ligado ? "O Android continua funcionando. " : "") +
                "Clique para ligar o do iPhone de novo. Se continuar parando, feche e abra o Receptor de Tela Conexão Tech.";
            _codigo.Visible = false;
            _ligar.Visible = true;
            _aviso.Visible = true;
            return;
        }
        _ligar.Visible = false;
        switch (_estado)
        {
            case MostrandoCodigo c:
                _titulo.Text = c.Origem == Origem.Android ? "Digite no celular:" : "Digite no iPhone:";
                _texto.Text = "";
                _codigo.Text = c.Codigo;
                _codigo.Visible = true;
                _aviso.Visible = true;
                break;
            case PedindoPermissao p:
                _titulo.Text = $"{p.Aparelho} quer espelhar";
                _texto.Text = p.Permitido ? "Conectando…" : "A tela dele vai aparecer nesta janela.";
                _codigo.Visible = false;
                _botoes.Visible = !p.Permitido;
                _aviso.Visible = true;
                break;
            case Transmitindo:
                _aviso.Visible = false;
                break;
            default:
                _titulo.Text = "Esperando o celular";
                _texto.Text = $"No iPhone: Central de Controle > Espelhar Tela > {_nome}.\n" +
                    "O iPhone e este computador precisam estar na mesma rede.\n\n" + TextoDoAndroid() +
                    (_trocouParaPermitir
                        ? "\n\nEste celular não usa código. Tente de novo no celular: esta janela vai pedir para você permitir."
                        : "");
                _codigo.Visible = false;
                _aviso.Visible = true;
                break;
        }
    }

    private string TextoDoAndroid() => _android switch
    {
        SituacaoAndroid.SemSuporte => "Este computador não recebe Android.",
        SituacaoAndroid.Falhou => "Não deu para receber Android agora. Feche e abra o receptor para tentar de novo.",
        _ => $"No Android: Smart View ou Transmitir > {_nome}.\n" +
             "Celular sem essa opção (Pixel, por exemplo) não espelha.",
    };

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _prazo.Stop();
        if (Tem1903) _miracast?.Dispose();
        _miracast = null;
        _composto?.Dispose();
        _composto = null;
        _procura.Stop();
        _processo?.Dispose();
        _processo = null;
        base.OnFormClosed(e);
    }
}
