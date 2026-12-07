using ApexUI.Web;

namespace ApexUI.Tests;

public class WebBackendTests
{
    [Theory]
    [InlineData("KeyA", Key.A)]
    [InlineData("KeyZ", Key.Z)]
    [InlineData("Digit0", Key.D0)]
    [InlineData("Digit9", Key.D9)]
    [InlineData("F1", Key.F1)]
    [InlineData("F12", Key.F12)]
    [InlineData("Space", Key.Space)]
    [InlineData("Enter", Key.Enter)]
    [InlineData("ArrowLeft", Key.Left)]
    [InlineData("NumpadEnter", Key.KeypadEnter)]
    [InlineData("MetaLeft", Key.SuperLeft)]
    [InlineData("UnknownCode", Key.Unknown)]
    public void WebInput_maps_dom_key_codes(string code, Key expected)
    {
        Assert.Equal(expected, WebInput.MapKey(code));
    }

    [Fact]
    public void WebInput_maps_modifiers_and_buttons()
    {
        int packed = (1 << 4) | (2 << 4) | (8 << 4);
        Assert.Equal(KeyModifiers.Shift | KeyModifiers.Control | KeyModifiers.Super, WebInput.UnpackModifiers(packed));

        Assert.Equal(PointerButton.Left, WebInput.MapButton(0));
        Assert.Equal(PointerButton.Middle, WebInput.MapButton(1));
        Assert.Equal(PointerButton.Right, WebInput.MapButton(2));
        Assert.Equal(PointerButton.None, WebInput.MapButton(3));
    }

    [Fact]
    public void WebInput_normalizes_wheel_deltas_with_apexui_sign()
    {
        var (dxPx, dyPx) = WebInput.NormalizeWheel(0, 100, deltaMode: 0);
        Assert.Equal(0f, dxPx);
        Assert.Equal(-1f, dyPx);

        var (_, dyLine) = WebInput.NormalizeWheel(0, -3, deltaMode: 1);
        Assert.Equal(1f, dyLine);

        var (_, dyPage) = WebInput.NormalizeWheel(0, 1, deltaMode: 2);
        Assert.Equal(-3f, dyPage);
    }

    [Fact]
    public void WebCanvasSurface_renders_and_reads_pixels()
    {
        using var surface = new WebCanvasSurface();
        Assert.True(surface.EnsureSize(16, 16));

        var canvas = surface.Canvas;
        Assert.NotNull(canvas);
        canvas!.Clear(new SKColor(0x20, 0x60, 0xA0, 0xFF));
        surface.Flush();

        Assert.True(surface.TryReadPixel(4, 4, out var color));
        Assert.Equal(new SKColor(0x20, 0x60, 0xA0, 0xFF), color);
        Assert.False(surface.TryReadPixel(-1, 0, out _));
        Assert.False(surface.TryReadPixel(16, 0, out _));
    }

    [Fact]
    public void WebInput_maps_meta_to_control_on_mac_browsers()
    {
        int metaOnly = 8 << 4;
        int metaShift = (1 | 8) << 4;

        Assert.Equal(KeyModifiers.Super, WebInput.UnpackModifiers(metaOnly, mapMetaToControl: false));
        Assert.Equal(KeyModifiers.Control, WebInput.UnpackModifiers(metaOnly, mapMetaToControl: true));
        Assert.Equal(KeyModifiers.Control | KeyModifiers.Shift, WebInput.UnpackModifiers(metaShift, mapMetaToControl: true));
    }

    [Fact]
    public void WebDropStore_registers_retrieves_and_clears_virtual_files()
    {
        var store = new WebDropStore();
        byte[] pngBytes = [0x89, 0x50, 0x4E, 0x47];

        string path1 = store.Add("logo.png", "image/png", pngBytes);
        string path2 = store.Add("   ", "application/octet-stream", [1, 2]);

        Assert.StartsWith("webdrop://", path1);
        Assert.EndsWith("/logo.png", path1);
        Assert.EndsWith("/file", path2);
        Assert.NotEqual(path1, path2);

        Assert.True(store.TryGet(path1, out var dropped));
        Assert.Equal("logo.png", dropped.Name);
        Assert.Equal("image/png", dropped.ContentType);
        Assert.Equal(pngBytes, dropped.Data);

        store.Clear();
        Assert.False(store.TryGet(path1, out _));
    }

    [Fact]
    public void WebGlSurface_uninitialized_reports_not_ready_and_rejects_reads()
    {
        using var glSurface = new WebGlSurface();
        Assert.False(glSurface.IsReady);
        Assert.Null(glSurface.Canvas);
        Assert.False(glSurface.EnsureSize(16, 16, samples: 4, stencilBits: 8));
        Assert.False(glSurface.TryReadPixel(0, 0, out _));
        glSurface.HandleContextLost();
        Assert.False(glSurface.IsReady);
    }
}
