namespace ApexUI.Tests;

public class DrawAllocationTests
{
    [Fact]
    public void Drawing_shapes_backgrounds_opacity_and_containers_allocates_nothing()
    {
        using var surface = SKSurface.Create(new SKImageInfo(300, 200));
        using var ctx     = new DrawContext(surface.Canvas, Theme.Light, 1f);
        var tree = new Column(
            new FixedBox(50, 20) { Background = SKColors.Red, CornerRadius = 4 },
            new FixedBox(50, 20) { Background = SKColors.Blue, Opacity = 0.5f },
            new ProgressBar { Value = 0.4f },
            new Separator(),
            new Slider { Value = 0.3f });
        tree.Measure(new Size(300, 200));
        tree.Arrange(new Rect(0, 0, 300, 200));

        long bytes = TestCanvas.MinAllocatedBytes(() =>
        {
            tree.Draw(ctx);
            ctx.StrokeRoundRect(new Rect(0, 0, 40, 40), 6, SKColors.Gray);
            ctx.DrawShadow(new Rect(0, 0, 40, 40), 6, 10, SKColors.Black);
            ctx.DrawChevron(20, 20, 4, pointUp: true, SKColors.Gray);
            ctx.DrawCheckmark(20, 20, 6, SKColors.Gray);
            ctx.FillTriangle(0, 0, 10, 0, 5, 8, SKColors.Gray);
        });

        Assert.Equal(0, bytes);
    }

    [Fact]
    public void Drawing_unchanged_labels_allocates_nothing()
    {
        using var surface = SKSurface.Create(new SKImageInfo(300, 200));
        using var ctx     = new DrawContext(surface.Canvas, Theme.Light, 1f);
        var tree = new Column(
            new Label { Text = "Hello world" },
            new Label { Text = "A longer sentence that wraps over several lines", WordWrap = true, Width = 120 });
        tree.Measure(new Size(300, 200));
        tree.Arrange(new Rect(0, 0, 300, 200));

        Assert.Equal(0, TestCanvas.MinAllocatedBytes(() => tree.Draw(ctx)));
    }

    [Fact]
    public void Walking_children_allocates_nothing()
    {
        var tree = new Column(new FixedBox(1, 1), new Row(new FixedBox(1, 1), new FixedBox(1, 1)));

        static int Count(Widget w)
        {
            int n = 1;
            foreach (var child in w.Children) n += Count(child);
            return n;
        }

        Assert.Equal(0, TestCanvas.MinAllocatedBytes(() => Count(tree)));
    }

    [Fact]
    public void Drawing_an_empty_text_input_allocates_nothing()
    {
        using var surface = SKSurface.Create(new SKImageInfo(300, 40));
        using var ctx     = new DrawContext(surface.Canvas, Theme.Light, 1f);
        var input = new TextInput();
        input.Measure(new Size(300, 40));
        input.Arrange(new Rect(0, 0, 300, 40));

        Assert.Equal(0, TestCanvas.MinAllocatedBytes(() => input.Draw(ctx)));
    }

    [Fact]
    public void Remeasuring_unchanged_labels_allocates_nothing()
    {
        var single  = new Label { Text = "Hello world" };
        var wrapped = new Label { Text = "A longer sentence that wraps over several lines", WordWrap = true };

        long bytes = TestCanvas.MinAllocatedBytes(() =>
        {
            single.Measure(new Size(500, 100));
            wrapped.Measure(new Size(80, 500));
        });

        Assert.Equal(0, bytes);
    }
}

public class TextCacheTests
{
    [Fact]
    public void Wrapped_label_height_follows_text_changes()
    {
        var label = new Label { Text = "one two three four five six seven eight", WordWrap = true };
        label.Measure(new Size(60, 1000));
        float manyLines = label.DesiredSize.Height;

        label.Text = "one";
        label.Measure(new Size(60, 1000));

        Assert.True(label.DesiredSize.Height < manyLines);
    }

    [Fact]
    public void Wrapped_label_height_follows_width_changes()
    {
        var label = new Label { Text = "one two three four five six seven eight", WordWrap = true };
        label.Measure(new Size(60, 1000));
        float narrow = label.DesiredSize.Height;

        label.Measure(new Size(1000, 1000));

        Assert.True(label.DesiredSize.Height < narrow);
    }

    [Fact]
    public void Label_width_follows_text_changes()
    {
        var label = new Label { Text = "short" };
        label.Measure(new Size(1000, 100));
        float shortWidth = label.DesiredSize.Width;

        label.Text = "a much longer piece of text";
        label.Measure(new Size(1000, 100));

        Assert.True(label.DesiredSize.Width > shortWidth);
    }

    [Fact]
    public void Clicking_places_the_caret_using_the_current_text()
    {
        var input = new TextInput { Width = 400, HAlign = HAlign.Left, VAlign = VAlign.Top };
        var (_, platform) = TestPlatform.Show(input);

        input.Value = "abc";
        platform.Click(399, 10);
        platform.Type("d");
        Assert.Equal("abcd", input.Value);

        platform.Click(0, 10);
        platform.Type("x");
        Assert.Equal("xabcd", input.Value);

        input.Value = "hello world";
        platform.Click(399, 10);
        platform.Type("!");
        Assert.Equal("hello world!", input.Value);
    }

    [Fact]
    public void Password_input_caret_follows_masked_text()
    {
        var input = new TextInput { Width = 400, HAlign = HAlign.Left, VAlign = VAlign.Top }.AsPassword();
        var (_, platform) = TestPlatform.Show(input);

        input.Value = "secret";
        platform.Click(399, 10);
        platform.Type("!");

        Assert.Equal("secret!", input.Value);
    }
}

public class FontCacheTests
{
    [Fact]
    public void Same_request_returns_the_same_font()
    {
        using var cache = new FontCache();

        var first  = cache.Get(Theme.Light.FontFamily, 14, bold: false);
        var second = cache.Get(Theme.Light.FontFamily, 14, bold: false);
        var bold   = cache.Get(Theme.Light.FontFamily, 14, bold: true);

        Assert.Same(first, second);
        Assert.NotSame(first, bold);
    }

    [Fact]
    public void Context_with_shared_cache_does_not_dispose_it()
    {
        using var surface = SKSurface.Create(new SKImageInfo(10, 10));
        using var cache   = new FontCache();
        var font = cache.Get(Theme.Light.FontFamily, 14);

        new DrawContext(surface.Canvas, Theme.Light, 1f, fonts: cache).Dispose();

        Assert.Same(font, cache.Get(Theme.Light.FontFamily, 14));
        Assert.True(font.MeasureText("abc") > 0);
    }

    private static SKTypeface MakeSystemTypeface(bool bold = false)
        => SKTypeface.FromFamilyName(Theme.Light.FontFamily, bold ? SKFontStyle.Bold : SKFontStyle.Normal);

    [Fact]
    public void Registered_typeface_overrides_system_lookup()
    {
        using var cache = new FontCache((_, _) => throw new InvalidOperationException("System lookup should not run"));
        var registered = MakeSystemTypeface();
        cache.RegisterTypeface("BundledUI", registered);

        var resolved = cache.GetTypeface("BundledUI");

        Assert.Same(registered, resolved);
    }

    [Fact]
    public void Default_typeface_is_used_when_system_has_no_fonts()
    {
        using var cache = new FontCache((_, _) => null);
        var regular = MakeSystemTypeface(bold: false);
        var bold    = MakeSystemTypeface(bold: true);
        cache.RegisterDefault(regular, bold: false);
        cache.RegisterDefault(bold,    bold: true);

        Assert.Same(regular, cache.GetTypeface("MissingFamily", bold: false));
        Assert.Same(bold,    cache.GetTypeface("MissingFamily", bold: true));
    }

    [Fact]
    public void Regular_default_serves_bold_when_no_bold_default_is_registered()
    {
        using var cache = new FontCache((_, _) => null);
        var regular = MakeSystemTypeface(bold: false);
        cache.RegisterDefault(regular);

        Assert.Same(regular, cache.GetTypeface("MissingFamily", bold: true));
    }

    [Fact]
    public void Same_family_opposite_weight_beats_generic_default_when_system_has_no_fonts()
    {
        using var cache = new FontCache((_, _) => null);
        var familyRegular  = MakeSystemTypeface(bold: false);
        var defaultBold    = MakeSystemTypeface(bold: true);
        cache.RegisterTypeface("Custom", familyRegular, bold: false);
        cache.RegisterDefault(defaultBold, bold: true);

        Assert.Same(familyRegular, cache.GetTypeface("Custom", bold: true));
    }

    [Fact]
    public void Replacing_registered_typeface_invalidates_cached_fonts()
    {
        using var cache = new FontCache((_, _) => null);
        var first  = MakeSystemTypeface(bold: false);
        var second = MakeSystemTypeface(bold: true);
        cache.RegisterTypeface("Custom", first);

        var font1 = cache.Get("Custom", 14f);
        Assert.Same(first, font1.Typeface);

        cache.RegisterTypeface("Custom", second);
        var font2 = cache.Get("Custom", 14f);

        Assert.NotSame(font1, font2);
        Assert.Same(second, font2.Typeface);
    }

    [Fact]
    public void Invalid_or_empty_font_bytes_return_false()
    {
        using var cache = new FontCache((_, _) => null);

        Assert.False(cache.RegisterTypeface("Bad", ReadOnlySpan<byte>.Empty));
        Assert.False(cache.RegisterTypeface("Bad", new byte[] { 1, 2, 3, 4 }));
        Assert.False(cache.RegisterDefault(ReadOnlySpan<byte>.Empty));
        Assert.False(cache.RegisterDefault(new byte[] { 1, 2, 3, 4 }));
    }

    [Fact]
    public void DrawContext_MakeTextFont_uses_registered_typeface()
    {
        using var cache   = new FontCache((_, _) => null);
        var custom        = MakeSystemTypeface(bold: true);
        cache.RegisterDefault(custom);

        using var bitmap  = new SKBitmap(32, 32);
        using var canvas  = new SKCanvas(bitmap);
        using var ctx     = new DrawContext(canvas, Theme.Light with { FontFamily = "MissingFamily" }, 1f, cache);
        using var font    = ctx.MakeTextFont(16f);

        Assert.Equal(custom.Handle, font.Typeface.Handle);
    }
}
