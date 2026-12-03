namespace ApexUI.Gallery.Examples;

public class ImageToggleExample : Widget
{
    public ImageToggleExample()
    {
        var rasterImage = Image.FromBitmap(CreateGradientBitmap()).WithSize(280, 180);
        var svgImage    = Image.FromSvgString(SvgSource).WithSize(280, 180);
        var pixelImage  = Image.FromBitmap(CreatePixelBitmap()).WithSize(96, 96).WithSmoothing(false);
        var nineSliceFill = NineSliceFill.Stretch;
        float nineSliceInset = 12f;
        float nineSliceScale = 1f;
        var nineSliceImage = Image.FromBitmap(CreateNineSliceFrameBitmap())
            .WithSize(260, 84)
            .WithNineSlice(nineSliceInset, nineSliceFill, nineSliceScale);
        var nineSliceStatus = new Label()
            .WithColor(SKColor.FromHex("#888888"))
            .WithSize(13f);
        void SyncNineSlice()
        {
            nineSliceImage.NineSlice = new NineSlice(nineSliceInset, nineSliceFill, nineSliceScale);
            nineSliceStatus.WithText($"Box: {nineSliceImage.Width:0}×{nineSliceImage.Height:0}  |  Inset: {nineSliceInset:0} px  |  Scale: {nineSliceScale:0.0}×  |  Fill: {nineSliceFill}");
        }
        SyncNineSlice();

        var dropped    = Image.FromBitmap(CreatePixelBitmap()).WithSize(160, 120);
        var dropStatus = new Label()
            .WithText("Drop image files anywhere on this tab")
            .WithColor(SKColor.FromHex("#888888"))
            .WithSize(13f);
        FilesDropped += e =>
        {
            dropStatus.WithText($"{e.Paths.Count} file(s): {string.Join(", ", e.Paths.Select(Path.GetFileName))}");
            foreach (var path in e.Paths)
            {
                using var bitmap = SKBitmap.Decode(path);
                if (bitmap is null) continue;
                dropped.SetBitmap(bitmap);
                break;
            }
            e.Handled = true;
        };

        var stretchStatus = new Label()
            .WithText("Stretch: Uniform")
            .WithColor(SKColor.FromHex("#888888"))
            .WithSize(13f);

        AddChild(new PaddingBox(
            new Column(
                new Label().WithText("Image & Toggle").WithSize(22).AsBold(),

                // Side-by-side image columns
                new Row(
                    new Column(
                        new Label().WithText("Raster Bitmap").WithSize(13).AsBold(),
                        rasterImage
                    ).WithSpacing(6),
                    new Column(
                        new Label().WithText("Vector SVG").WithSize(13).AsBold(),
                        svgImage
                    ).WithSpacing(6),
                    new Column(
                        new Label().WithText("8 x 8 pixels").WithSize(13).AsBold(),
                        pixelImage,
                        new Toggle(false, "Smoothing").OnChange(v => pixelImage.Smoothing = v)
                    ).WithSpacing(6)
                ).WithSpacing(24),

                // 9-slice image
                new Label().WithText("9-Slice Image").WithSize(16).AsBold(),
                nineSliceImage,
                nineSliceStatus,
                new Row(
                    new ToggleGroup<NineSliceFill>()
                        .AddOption(NineSliceFill.Stretch, "Stretch")
                        .AddOption(NineSliceFill.Tile, "Tile")
                        .WithSelected(NineSliceFill.Stretch)
                        .OnChange(v => { nineSliceFill = v; SyncNineSlice(); }),
                    new Label().WithText("W:").WithSize(12),
                    new Slider { Min = 20f, Max = 420f, Value = 260f, Width = 110f }.OnChange(v => { nineSliceImage.Width = v; SyncNineSlice(); }),
                    new Label().WithText("H:").WithSize(12),
                    new Slider { Min = 20f, Max = 180f, Value = 84f, Width = 100f }.OnChange(v => { nineSliceImage.Height = v; SyncNineSlice(); }),
                    new Label().WithText("Inset:").WithSize(12),
                    new Slider { Min = 2f, Max = 16f, Value = 12f, Width = 80f }.OnChange(v => { nineSliceInset = v; SyncNineSlice(); }),
                    new Label().WithText("Scale:").WithSize(12),
                    new Slider { Min = 0.5f, Max = 2.5f, Value = 1f, Width = 80f }.OnChange(v => { nineSliceScale = v; SyncNineSlice(); })
                ).WithSpacing(8),

                // File drop from the system
                new Label().WithText("Dropped files").WithSize(16).AsBold(),
                dropStatus,
                dropped,

                // Image controls
                new Label().WithText("Image Controls").WithSize(16).AsBold(),
                new Toggle(true, "Show images").OnChange(v =>
                {
                    rasterImage.IsVisible = v;
                    svgImage.IsVisible    = v;
                }),
                new Toggle(false, "Fill stretch (ignores aspect ratio)").OnChange(v =>
                {
                    var stretch         = v ? ImageStretch.Fill : ImageStretch.Uniform;
                    rasterImage.Stretch = stretch;
                    svgImage.Stretch    = stretch;
                    stretchStatus.WithText($"Stretch: {stretch}");
                }),
                stretchStatus,

                // Generic toggle demos
                new Label().WithText("Settings").WithSize(16).AsBold(),
                new Toggle(true,  "Notifications enabled"),
                new Toggle(false, "Dark mode"),
                new Toggle(true,  "Auto-save"),
                new Toggle(false, "High-quality rendering")
            ).WithSpacing(12),
            all: 24
        ));
    }

    private static SKBitmap CreateNineSliceFrameBitmap()
    {
        const int S = 36, R = 10;
        var bmp = new SKBitmap(S, S);
        using var canvas = new SKCanvas(bmp);
        canvas.Clear(SKColors.Transparent);
        using var fill = new SKPaint { Color = new SKColor(0x31, 0x32, 0x44), IsAntialias = true };
        using var border = new SKPaint { Color = new SKColor(0x89, 0xB4, 0xFA), Style = SKPaintStyle.Stroke, StrokeWidth = 3f, IsAntialias = true };
        using var dot = new SKPaint { Color = new SKColor(0x58, 0x5B, 0x70), IsAntialias = true };
        canvas.DrawRoundRect(new SKRect(2, 2, S - 2, S - 2), R, R, fill);
        canvas.DrawRoundRect(new SKRect(2, 2, S - 2, S - 2), R, R, border);
        canvas.DrawCircle(S * 0.5f, S * 0.5f, 3f, dot);
        return bmp;
    }

    private static SKBitmap CreatePixelBitmap()
    {
        var bmp = new SKBitmap(8, 8);
        for (int y = 0; y < 8; y++)
        {
            for (int x = 0; x < 8; x++)
            {
                bool on = (x + y) % 3 == 0 || x == y;
                bmp.SetPixel(x, y, on ? new SKColor(0x89, 0xB4, 0xFA) : new SKColor(0x1E, 0x1E, 0x2E));
            }
        }

        return bmp;
    }

    private static SKBitmap CreateGradientBitmap()
    {
        const int W = 280, H = 180;
        var bmp = new SKBitmap(W, H);
        using var canvas = new SKCanvas(bmp);

        // Gradient background
        using (var p = new SKPaint
        {
            Shader = SKShader.CreateLinearGradient(
                new SKPoint(0, 0), new SKPoint(W, H),
                new[] { new SKColor(0x89, 0xB4, 0xFA), new SKColor(0xA6, 0xE3, 0xA1) },
                SKShaderTileMode.Clamp),
            IsAntialias = true
        })
            canvas.DrawRect(new SKRect(0, 0, W, H), p);

        // Decorative circles
        using (var p = new SKPaint { Color = new SKColor(0xFF, 0xFF, 0xFF, 0x50), IsAntialias = true })
        {
            canvas.DrawCircle(W * 0.28f, H * 0.40f, 45f, p);
            canvas.DrawCircle(W * 0.75f, H * 0.65f, 55f, p);
        }

        // Label
        using var font      = new SKFont(SKTypeface.Default, 16f);
        using var textPaint = new SKPaint { Color = SKColors.White, IsAntialias = true };
        canvas.DrawText("Raster",  W * 0.5f, H * 0.5f - 9f, SKTextAlign.Center, font, textPaint);
        canvas.DrawText("Bitmap",  W * 0.5f, H * 0.5f + 13f, SKTextAlign.Center, font, textPaint);

        return bmp;
    }

    private const string SvgSource = """
        <svg xmlns="http://www.w3.org/2000/svg" width="280" height="180" viewBox="0 0 280 180">
          <defs>
            <linearGradient id="g" x1="0" y1="0" x2="1" y2="1" gradientUnits="objectBoundingBox">
              <stop offset="0%"   stop-color="#F38BA8"/>
              <stop offset="100%" stop-color="#CBA6F7"/>
            </linearGradient>
          </defs>
          <rect width="280" height="180" fill="url(#g)"/>
          <circle cx="84"  cy="72"  r="45" fill="white" opacity="0.25"/>
          <circle cx="210" cy="117" r="55" fill="white" opacity="0.20"/>
          <text x="140" y="83"  text-anchor="middle" fill="white" font-size="16" font-family="Segoe UI">Vector</text>
          <text x="140" y="107" text-anchor="middle" fill="white" font-size="16" font-family="Segoe UI">SVG</text>
        </svg>
        """;
}
