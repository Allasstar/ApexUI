namespace ApexUI.Widgets;

public enum ImageStretch { None, Fill, Uniform, UniformToFill }

public class Image : Widget, IDisposable
{
    private SKImage?        _raster;
    private SKImage?        _gpuRaster;
    private GRContext?      _gpuContext;
    private bool            _gpuUploadTried;
    private SKPicture?      _vector;
    private Svg.Skia.SKSvg? _svgLoader;
    private float           _naturalW, _naturalH;
    private bool            _disposed;

    public ImageStretch Stretch
    {
        get;
        set => SetRenderProperty(ref field, value);
    } = ImageStretch.Uniform;

    /// Optional 9-slice border configuration for raster images. When set, overrides Stretch.
    public NineSlice? NineSlice
    {
        get;
        set => SetRenderProperty(ref field, value);
    }

    /// When false a raster image is drawn with nearest sampling, so scaled pixels stay sharp squares
    /// (pixel art, previews of exact pixels). True (the default) samples linearly with mipmaps.
    public bool Smoothing
    {
        get;
        set => SetRenderProperty(ref field, value);
    } = true;

    /// When true (the default) the decoded image is disposed when the widget leaves the screen,
    /// and the widget draws nothing afterwards. Set false to reuse an Image after removing it.
    public bool DisposeOnDetach { get; set; } = true;

    internal bool IsDisposed => _disposed;

    private Image() { }

    /// Load a raster (PNG/JPG/…) or vector (.svg) file by extension.
    public static Image FromFile(string path)
    {
        var img = new Image();
        if (Path.GetExtension(path).Equals(".svg", StringComparison.OrdinalIgnoreCase))
            img.LoadSvgFile(path);
        else
            img.LoadRasterFile(path);
        return img;
    }

    /// Wrap an existing bitmap (Image takes ownership of the backing SKImage, not the bitmap).
    public static Image FromBitmap(SKBitmap bitmap)
    {
        var img = new Image();
        img._raster   = SKImage.FromBitmap(bitmap);
        img._naturalW = bitmap.Width;
        img._naturalH = bitmap.Height;
        return img;
    }

    /// Parse an inline SVG XML string into a vector image.
    public static Image FromSvgString(string svgXml)
    {
        var img = new Image();
        var svg = new Svg.Skia.SKSvg();
        using var ms = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(svgXml));
        svg.Load(ms);
        img._svgLoader = svg;
        img._vector    = svg.Picture;
        if (img._vector is not null)
        {
            img._naturalW = img._vector.CullRect.Width;
            img._naturalH = img._vector.CullRect.Height;
        }
        return img;
    }

    /// Replaces the image with a raster copy of bitmap, disposing the previous one. The widget keeps its
    /// settings and is measured again when the natural size changes.
    public void SetBitmap(SKBitmap bitmap)
    {
        SKImage next = SKImage.FromBitmap(bitmap);
        ReleaseContent();
        _raster = next;
        _disposed = false;
        bool resized = _naturalW != bitmap.Width || _naturalH != bitmap.Height;
        _naturalW = bitmap.Width;
        _naturalH = bitmap.Height;
        if (resized) InvalidateLayout();
        else Invalidate();
    }

    // ── Fluent ───────────────────────────────────────────────────────────────

    public Image WithStretch(ImageStretch s)    { Stretch = s; return this; }
    public Image WithSize(float w, float h)     { Width = w; Height = h; return this; }
    public Image KeepOnDetach()                 { DisposeOnDetach = false; return this; }
    public Image WithSmoothing(bool smooth)     { Smoothing = smooth; return this; }
    public Image WithNineSlice(NineSlice? slice) { NineSlice = slice; return this; }
    public Image WithNineSlice(float left, float top, float right, float bottom, NineSliceFill fill = NineSliceFill.Stretch, float scale = 1f)
    {
        NineSlice = new NineSlice(left, top, right, bottom, fill, scale);
        return this;
    }
    public Image WithNineSlice(float all, NineSliceFill fill = NineSliceFill.Stretch, float scale = 1f)
    {
        NineSlice = new NineSlice(all, fill, scale);
        return this;
    }

    protected override void OnDetached()
    {
        if (DisposeOnDetach) Dispose();
    }

    // ── Layout ───────────────────────────────────────────────────────────────

    protected override Size MeasureCore(Size available)
    {
        if (_naturalW <= 0 || _naturalH <= 0) return Size.Zero;

        // If only one dimension is explicit, preserve aspect ratio for the other.
        if (!float.IsNaN(Width) && float.IsNaN(Height))
            return new Size(Width, Width * (_naturalH / _naturalW));
        if (float.IsNaN(Width) && !float.IsNaN(Height))
            return new Size(Height * (_naturalW / _naturalH), Height);

        return new Size(
            float.IsNaN(Width)  ? _naturalW : Width,
            float.IsNaN(Height) ? _naturalH : Height);
    }

    // ── Drawing ──────────────────────────────────────────────────────────────

    protected override void DrawCore(DrawContext ctx)
    {
        if (_disposed) return;
        if (LayoutBounds.Width <= 0 || LayoutBounds.Height <= 0) return;
        if (_naturalW <= 0 || _naturalH <= 0) return;
        if (ctx.Canvas.QuickReject(LayoutBounds.ToSKRect())) return;

        if (_raster is not null)
        {
            SKImage raster = ResolveRaster(ctx.Canvas);
            SKSamplingOptions sampling = Smoothing ? DrawContext.LinearMipmapSampling : DrawContext.NearestSampling;
            if (NineSlice is { } slice)
                ctx.DrawNineSlice(raster, LayoutBounds, slice, sampling);
            else
                ctx.DrawImage(raster, StretchRect(_naturalW, _naturalH, LayoutBounds, Stretch), sampling);
        }
        else if (_vector is not null)
        {
            var dst = StretchRect(_naturalW, _naturalH, LayoutBounds, Stretch);
            ctx.DrawPicture(_vector, dst, _naturalW, _naturalH);
        }
    }

    private SKImage ResolveRaster(SKCanvas canvas)
    {
        if (canvas.Context is not GRContext grContext) return _raster!;

        if (_gpuContext is not null && !ReferenceEquals(_gpuContext, grContext))
        {
            _gpuRaster?.Dispose();
            _gpuRaster = null;
            _gpuContext = null;
            _gpuUploadTried = false;
        }

        if (_gpuRaster is not null) return _gpuRaster;
        if (_gpuUploadTried) return _raster!;

        _gpuContext = grContext;
        _gpuUploadTried = true;
        SKImage? uploaded = _raster!.ToTextureImage(grContext, mipmapped: true, budgeted: false);
        if (!ReferenceEquals(uploaded, _raster)) _gpuRaster = uploaded;
        return _gpuRaster ?? _raster!;
    }

    // ── Stretch helpers ──────────────────────────────────────────────────────

    private static Rect StretchRect(float natW, float natH, Rect bounds, ImageStretch stretch)
        => stretch switch
        {
            ImageStretch.Fill => bounds,
            ImageStretch.None => new Rect(
                bounds.X + (bounds.Width  - natW) * 0.5f,
                bounds.Y + (bounds.Height - natH) * 0.5f,
                natW, natH),
            _ => Uniform(natW, natH, bounds, fill: stretch == ImageStretch.UniformToFill)
        };

    private static Rect Uniform(float natW, float natH, Rect bounds, bool fill)
    {
        float scaleX = bounds.Width  / natW;
        float scaleY = bounds.Height / natH;
        float scale  = fill ? Math.Max(scaleX, scaleY) : Math.Min(scaleX, scaleY);
        float w = natW * scale;
        float h = natH * scale;
        return new Rect(
            bounds.X + (bounds.Width  - w) * 0.5f,
            bounds.Y + (bounds.Height - h) * 0.5f,
            w, h);
    }

    // ── Private loaders ──────────────────────────────────────────────────────

    private void LoadRasterFile(string path)
    {
        using SKBitmap? bitmap = SKBitmap.Decode(path);
        if (bitmap is null) return;
        bitmap.SetImmutable();
        _raster   = SKImage.FromBitmap(bitmap);
        _naturalW = _raster.Width;
        _naturalH = _raster.Height;
    }

    private void LoadSvgFile(string path)
    {
        var svg = new Svg.Skia.SKSvg();
        svg.Load(path);
        _svgLoader = svg;
        _vector    = svg.Picture;
        if (_vector is not null)
        {
            _naturalW = _vector.CullRect.Width;
            _naturalH = _vector.CullRect.Height;
        }
    }

    // ── Disposal ─────────────────────────────────────────────────────────────

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        ReleaseContent();
    }

    private void ReleaseContent()
    {
        _gpuRaster?.Dispose();
        _raster?.Dispose();
        _vector?.Dispose();
        _svgLoader?.Dispose();
        _gpuRaster = null;
        _gpuContext = null;
        _gpuUploadTried = false;
        _raster = null;
        _vector = null;
        _svgLoader = null;
    }
}