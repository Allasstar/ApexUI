namespace ApexUI.Web;

internal sealed class WebGlSurface : IDisposable
{
    private const uint GlRgba8 = 0x8058;
    private const long ResourceCacheLimitBytes = 256L * 1024 * 1024;

    private GRGlInterface?         _glInterface;
    private GRContext?             _grContext;
    private GRBackendRenderTarget? _renderTarget;
    private SKSurface?             _surface;
    private SKBitmap?              _pixel;
    private int                    _width;
    private int                    _height;
    private int                    _samples;
    private int                    _stencilBits;

    public bool IsReady => _grContext is not null;
    public int Width => _width;
    public int Height => _height;
    public SKCanvas? Canvas => _surface?.Canvas;

    public bool Initialize()
    {
        Dispose();

        _glInterface = GRGlInterface.Create();
        if (_glInterface is null) return false;

        _grContext = GRContext.CreateGl(_glInterface);
        if (_grContext is null)
        {
            _glInterface.Dispose();
            _glInterface = null;
            return false;
        }

        _grContext.SetResourceCacheLimit(ResourceCacheLimitBytes);
        return true;
    }

    public bool EnsureSize(int width, int height, int samples, int stencilBits, uint framebufferId = 0)
    {
        if (_grContext is null || width <= 0 || height <= 0) return false;
        if (_surface is not null &&
            _width == width &&
            _height == height &&
            _samples == samples &&
            _stencilBits == stencilBits)
        {
            return true;
        }

        ReleaseSurface();

        var fbInfo = new GRGlFramebufferInfo(framebufferId, GlRgba8);
        _renderTarget = new GRBackendRenderTarget(width, height, samples, stencilBits, fbInfo);
        _surface = SKSurface.Create(_grContext, _renderTarget, GRSurfaceOrigin.BottomLeft, SKColorType.Rgba8888);
        if (_surface is null)
        {
            ReleaseSurface();
            return false;
        }

        _width = width;
        _height = height;
        _samples = samples;
        _stencilBits = stencilBits;
        return true;
    }

    public bool TryReadPixel(int x, int y, out SKColor color)
    {
        color = default;
        if (_surface is null || x < 0 || y < 0 || x >= _width || y >= _height) return false;

        _pixel ??= new SKBitmap(new SKImageInfo(1, 1, SKColorType.Rgba8888, SKAlphaType.Unpremul));
        bool read = _surface.ReadPixels(_pixel.Info, _pixel.GetPixels(), _pixel.RowBytes, x, y);
        if (!read)
        {
            // A multisampled target may refuse a direct read; a one-pixel snapshot resolves it first.
            using var image = _surface.Snapshot(new SKRectI(x, y, x + 1, y + 1));
            read = image is not null && image.ReadPixels(_pixel.Info, _pixel.GetPixels(), _pixel.RowBytes, 0, 0);
        }

        if (read) color = _pixel.GetPixel(0, 0);
        return read;
    }

    public void Flush()
    {
        _surface?.Canvas.Flush();
        _grContext?.Flush();
    }

    public void HandleContextLost()
    {
        ReleaseSurface();
        _grContext?.AbandonContext();
        _grContext?.Dispose();
        _grContext = null;
        _glInterface?.Dispose();
        _glInterface = null;
    }

    public void Dispose()
    {
        ReleaseSurface();
        _pixel?.Dispose();
        _pixel = null;
        _grContext?.Dispose();
        _grContext = null;
        _glInterface?.Dispose();
        _glInterface = null;
    }

    private void ReleaseSurface()
    {
        _surface?.Dispose();
        _surface = null;
        _renderTarget?.Dispose();
        _renderTarget = null;
        _width = 0;
        _height = 0;
        _samples = 0;
        _stencilBits = 0;
    }
}
