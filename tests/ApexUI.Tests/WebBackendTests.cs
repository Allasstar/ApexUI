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
}
