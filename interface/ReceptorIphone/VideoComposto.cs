using System.Numerics;
using System.Runtime.InteropServices;
using Windows.Media.Core;
using Windows.Media.Playback;
using Windows.UI.Composition;
using WinRT;

namespace ReceptorIphone;

/// <summary>
/// O video do Android desenhado por composicao dentro de um painel da
/// janela (MediaPlayer + SpriteVisual), como no teste de 2026-12-03: o
/// compartilhamento de janela do Chrome captura esse video. Criar na thread
/// da janela, com o Handle do painel ja' criado.
/// </summary>
public sealed partial class VideoComposto : IDisposable
{
    private readonly Control _painel;
    private readonly object _controlador; // segura a fila de despacho viva
    private readonly Compositor _compositor;
    private readonly object _alvo;        // segura o alvo da janela vivo
    private readonly SpriteVisual _visual;
    private readonly MediaPlayer _player = new() { RealTimePlayback = true, IsMuted = true };
    private readonly MediaPlayerSurface _superficie;

    /// <summary>Largura e altura do video (muda quando o celular gira).</summary>
    public event Action<int, int>? AoTamanho;

    /// <summary>O video nao abriu ou parou com erro (chega fora da thread da janela).</summary>
    public event Action? AoFalha;

    public VideoComposto(Control painel)
    {
        _painel = painel;
        var opcoes = new DispatcherQueueOptions
        {
            dwSize = Marshal.SizeOf<DispatcherQueueOptions>(),
            threadType = 2,    // DQTYPE_THREAD_CURRENT
            apartmentType = 2, // DQTAT_COM_STA
        };
        Marshal.ThrowExceptionForHR(CreateDispatcherQueueController(opcoes, out var controlador));
        _controlador = controlador;
        _compositor = new Compositor();
        _compositor.As<ICompositorDesktopInterop>().CreateDesktopWindowTarget(painel.Handle, false, out var ponteiro);
        var alvo = MarshalInterface<Windows.UI.Composition.Desktop.DesktopWindowTarget>.FromAbi(ponteiro);
        _alvo = alvo;
        _visual = _compositor.CreateSpriteVisual();
        alvo.Root = _visual;

        _superficie = _player.GetSurface(_compositor);
        var pincel = _compositor.CreateSurfaceBrush(_superficie.CompositionSurface);
        pincel.Stretch = CompositionStretch.Uniform;
        _visual.Brush = pincel;
        _player.PlaybackSession.NaturalVideoSizeChanged += (s, _) =>
        {
            if (s.NaturalVideoWidth > 0 && s.NaturalVideoHeight > 0)
                AoTamanho?.Invoke((int)s.NaturalVideoWidth, (int)s.NaturalVideoHeight);
        };
        _player.MediaFailed += (_, _) => AoFalha?.Invoke();
        painel.Resize += Ajustar;
        Ajustar(null, EventArgs.Empty);
    }

    public void Mostrar(MediaSource fonte)
    {
        _player.Source = fonte;
        _player.Play();
        Ajustar(null, EventArgs.Empty);
    }

    public void Parar() => _player.Source = null;

    private void Ajustar(object? _, EventArgs __)
    {
        var tamanho = _painel.ClientSize;
        _visual.Size = new Vector2(tamanho.Width, tamanho.Height);
        try { _player.SetSurfaceSize(new Windows.Foundation.Size(Math.Max(1, tamanho.Width), Math.Max(1, tamanho.Height))); }
        catch (Exception) { } // sem video ainda
    }

    public void Dispose()
    {
        _painel.Resize -= Ajustar;
        _player.Source = null;
        _superficie.Dispose();
        _player.Dispose();
        GC.KeepAlive(_alvo);
        GC.KeepAlive(_controlador);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DispatcherQueueOptions
    {
        public int dwSize;
        public int threadType;
        public int apartmentType;
    }

    [DllImport("CoreMessaging.dll")]
    private static extern int CreateDispatcherQueueController(DispatcherQueueOptions options, out IntPtr controller);

    [ComImport, Guid("29E691FA-4567-4DCA-B319-D0F207EB6807"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ICompositorDesktopInterop
    {
        void CreateDesktopWindowTarget(IntPtr hwnd, [MarshalAs(UnmanagedType.Bool)] bool topmost, out IntPtr target);
    }
}
