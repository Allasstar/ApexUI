using System.Runtime.InteropServices;

namespace ApexUI.Web;

internal sealed class WebCanvasSurface : IDisposable
{
    private byte[]?    _pixels;
    private GCHandle   _pinned;
    private SKSurface? _surface;
    private int        _width;
    private int        _height;

    public int Width  => _width;
    public int Height => _height;
    public SKCanvas? Canvas => _surface?.Canvas;

    public bool EnsureSize(int width, int height)
    {
        if (width <= 0 || height <= 0) return false;
        if (_surface is not null && _width == width && _height == height) return true;

        Release();

        int byteCount = checked(width * height * 4);
        _pixels = new byte[byteCount];
        _pinned = GCHandle.Alloc(_pixels, GCHandleType.Pinned);

        var info = new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul);
        _surface = SKSurface.Create(info, _pinned.AddrOfPinnedObject(), width * 4);
        if (_surface is null)
        {
            Release();
            return false;
        }

        _width  = width;
        _height = height;
        return true;
    }

    public ReadOnlySpan<byte> Pixels => _pixels is not null ? _pixels.AsSpan() : ReadOnlySpan<byte>.Empty;

    public Span<byte> WritablePixels => _pixels is not null ? _pixels.AsSpan() : Span<byte>.Empty;

    public bool TryReadPixel(int x, int y, out SKColor color)
    {
        color = default;
        if (_pixels is null || x < 0 || y < 0 || x >= _width || y >= _height) return false;

        int offset = (y * _width + x) * 4;
        byte r = _pixels[offset];
        byte g = _pixels[offset + 1];
        byte b = _pixels[offset + 2];
        byte a = _pixels[offset + 3];

        if (a > 0 && a < 255)
        {
            r = (byte)Math.Min(255, (r * 255 + a / 2) / a);
            g = (byte)Math.Min(255, (g * 255 + a / 2) / a);
            b = (byte)Math.Min(255, (b * 255 + a / 2) / a);
        }

        color = new SKColor(r, g, b, a);
        return true;
    }

    public void Flush() => _surface?.Canvas.Flush();

    public void Dispose() => Release();

    private void Release()
    {
        _surface?.Dispose();
        _surface = null;
        if (_pinned.IsAllocated) _pinned.Free();
        _pixels = null;
        _width  = 0;
        _height = 0;
    }
}
