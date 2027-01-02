using Android.Opengl;

namespace ApexUI.Android;

/// An OpenGL ES context on the UI thread and the Skia surface over the window. The context outlives the window's
/// surface, which Android takes away whenever the app leaves the screen; a tiny offscreen surface keeps it current
/// meanwhile, so widgets can still release their textures.
internal sealed class EglSurface : IDisposable
{
    private const int  OpenGlEs3Bit   = 0x40;
    private const int  EglContextLost = 0x300E;
    private const uint Rgba8          = 0x8058;
    private const int  StencilBits    = 8;

    private EGLDisplay? _display;
    private EGLConfig?  _config;
    private EGLContext? _context;
    private EGLSurface? _offscreen;
    private EGLSurface? _window;
    private GRContext?  _gr;
    private GRBackendRenderTarget? _target;
    private SKSurface?  _surface;
    private SKBitmap?   _pixel;

    public SKCanvas? Canvas => _surface?.Canvas;

    public void Attach(Java.Lang.Object window)
    {
        EnsureContext();
        ReleaseWindow();
        _window = EGL14.EglCreateWindowSurface(_display, _config, window, [EGL14.EglNone], 0);
        if (_window is null || _window.Equals(EGL14.EglNoSurface)) throw Error("eglCreateWindowSurface");
        MakeCurrent(_window);
    }

    public void Resize(int width, int height)
    {
        if (_window is null) return;
        ReleaseTarget();
        _target  = new GRBackendRenderTarget(width, height, 0, StencilBits, new GRGlFramebufferInfo(0, Rgba8));
        _surface = SKSurface.Create(_gr!, _target, GRSurfaceOrigin.BottomLeft, SKColorType.Rgba8888);
    }

    /// Shows the frame. False when the GPU context was lost: Dispose, then Attach and Resize again.
    public bool Present()
    {
        _gr!.Flush();
        if (EGL14.EglSwapBuffers(_display, _window)) return true;
        if (EGL14.EglGetError() != EglContextLost) return true;
        _gr.AbandonContext();
        return false;
    }

    public void Detach()
    {
        if (_context is not null) ReleaseWindow();
    }

    public bool TryReadPixel(int x, int y, out SKColor color)
    {
        color = default;
        if (_surface is null) return false;
        _pixel ??= new SKBitmap(new SKImageInfo(1, 1, SKColorType.Rgba8888, SKAlphaType.Unpremul));
        if (!_surface.ReadPixels(_pixel.Info, _pixel.GetPixels(), _pixel.RowBytes, x, y)) return false;
        color = _pixel.GetPixel(0, 0);
        return true;
    }

    public void Dispose()
    {
        ReleaseTarget();
        _pixel?.Dispose();
        _pixel = null;
        _gr?.Dispose();
        _gr = null;
        if (_display is null) return;
        EGL14.EglMakeCurrent(_display, EGL14.EglNoSurface, EGL14.EglNoSurface, EGL14.EglNoContext);
        if (_window is not null)    EGL14.EglDestroySurface(_display, _window);
        if (_offscreen is not null) EGL14.EglDestroySurface(_display, _offscreen);
        if (_context is not null)   EGL14.EglDestroyContext(_display, _context);
        _window    = null;
        _offscreen = null;
        _context   = null;
        _display   = null;
    }

    private void EnsureContext()
    {
        if (_context is not null) return;
        _display = EGL14.EglGetDisplay(EGL14.EglDefaultDisplay);
        var version = new int[2];
        if (!EGL14.EglInitialize(_display, version, 0, version, 1)) throw Error("eglInitialize");
        if (!TryCreateContext(3, OpenGlEs3Bit) && !TryCreateContext(2, EGL14.EglOpenglEs2Bit)) throw Error("eglCreateContext");

        _offscreen = EGL14.EglCreatePbufferSurface(_display, _config, [EGL14.EglWidth, 1, EGL14.EglHeight, 1, EGL14.EglNone], 0);
        MakeCurrent(_offscreen!);
        using var gl = GRGlInterface.Create();
        _gr = GRContext.CreateGl(gl) ?? throw new InvalidOperationException("Skia could not use the OpenGL ES context.");
    }

    private bool TryCreateContext(int version, int renderableBit)
    {
        int[] attributes =
        [
            EGL14.EglRenderableType, renderableBit,
            EGL14.EglSurfaceType, EGL14.EglWindowBit | EGL14.EglPbufferBit,
            EGL14.EglRedSize, 8, EGL14.EglGreenSize, 8, EGL14.EglBlueSize, 8, EGL14.EglAlphaSize, 8,
            EGL14.EglStencilSize, StencilBits,
            EGL14.EglNone,
        ];
        var configs = new EGLConfig[1];
        var count   = new int[1];
        if (!EGL14.EglChooseConfig(_display, attributes, 0, configs, 0, 1, count, 0) || count[0] == 0) return false;
        _config = configs[0];
        var context = EGL14.EglCreateContext(_display, _config, EGL14.EglNoContext, [EGL14.EglContextClientVersion, version, EGL14.EglNone], 0);
        if (context is null || context.Equals(EGL14.EglNoContext)) return false;
        _context = context;
        return true;
    }

    private void MakeCurrent(EGLSurface surface)
    {
        if (!EGL14.EglMakeCurrent(_display, surface, surface, _context)) throw Error("eglMakeCurrent");
    }

    private void ReleaseWindow()
    {
        ReleaseTarget();
        if (_window is null) return;
        _gr!.Flush();
        MakeCurrent(_offscreen!);
        EGL14.EglDestroySurface(_display, _window);
        _window = null;
    }

    private void ReleaseTarget()
    {
        _surface?.Dispose();
        _target?.Dispose();
        _surface = null;
        _target  = null;
    }

    private static InvalidOperationException Error(string call) => new($"{call} failed: 0x{EGL14.EglGetError():X}");
}
