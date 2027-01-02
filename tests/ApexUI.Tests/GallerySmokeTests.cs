using ApexUI.Gallery.Examples;

namespace ApexUI.Tests;

public class GallerySmokeTests
{
    private const int PhoneWidth = 390;

    public static TheoryData<string> ThemeNames => new() { "light", "dark" };

    [Theory]
    [MemberData(nameof(ThemeNames))]
    public void Every_gallery_tab_lays_out_and_draws(string themeName)
    {
        var theme   = themeName == "dark" ? Theme.Dark : Theme.Light;
        var gallery = new TabsExample(new ThemeRegistry());
        TestCanvas.Draw(gallery, 900, 700, theme);
        var tabs = Assert.IsType<Tabs>(Navigation(gallery));

        Assert.True(tabs.TabCount > 0);
        for (int i = 0; i < tabs.TabCount; i++)
        {
            tabs.SelectedIndex = i;
            TestCanvas.Draw(gallery, 900, 700, theme);
        }
    }

    [Fact]
    public void Every_gallery_page_fits_a_phone()
    {
        var (gallery, platform) = ShowOnPhone();
        var navigation = Assert.IsType<PhoneNavigation>(Navigation(gallery));
        var tooWide = new List<string>();

        for (int i = 0; i < navigation.PageCount; i++)
        {
            navigation.Open(i);
            platform.Render().Dispose();
            CollectTooWide(navigation, $"page {i}", tooWide);
            CollectClippedLabels(navigation, $"page {i}", tooWide);
        }

        Assert.Empty(tooWide);
    }

    [Fact]
    public void Back_returns_from_a_phone_page_to_the_list()
    {
        var (gallery, platform) = ShowOnPhone();
        var navigation = Assert.IsType<PhoneNavigation>(Navigation(gallery));
        navigation.Open(2);

        Assert.True(platform.Listener.Back());
        Assert.Equal(-1, navigation.OpenPage);
        Assert.False(platform.Listener.Back());
    }

    [Fact]
    public void Turning_the_phone_keeps_the_open_page()
    {
        var (gallery, platform) = ShowOnPhone();
        Assert.IsType<PhoneNavigation>(Navigation(gallery)).Open(3);

        platform.Listener.Resize(844, 390, 1f);
        Assert.Equal(3, Assert.IsType<Tabs>(Navigation(gallery)).SelectedIndex);

        platform.Listener.Resize(PhoneWidth, 844, 1f);
        Assert.Equal(3, Assert.IsType<PhoneNavigation>(Navigation(gallery)).OpenPage);
    }

    private static (TabsExample, TestPlatform) ShowOnPhone()
    {
        var platform = new TestPlatform(PhoneWidth, 844) { PrefersTouch = true };
        var host     = new UiHost(platform);
        var gallery  = new TabsExample(host.Themes);
        host.Run(gallery);
        return (gallery, platform);
    }

    private static Widget? Navigation(TabsExample gallery) => Assert.IsType<Adaptive>(Assert.Single(gallery.Children)).Content;

    private static void CollectClippedLabels(Widget widget, string path, List<string> found)
    {
        if (!widget.IsVisible || widget is Viewport or Scroll { Direction: not ScrollDirection.Vertical }) return;
        if (widget is Label { WordWrap: false } label)
        {
            float shown = label.LayoutBounds.Width + label.Margin.Horizontal;
            label.Measure(Size.Infinite);
            if (label.DesiredSize.Width > shown + 1f) found.Add($"{path}: clipped \"{label.Text}\"");
        }
        foreach (var child in widget.Children) CollectClippedLabels(child, path, found);
    }

    private static void CollectTooWide(Widget widget, string path, List<string> found)
    {
        if (!widget.IsVisible) return;
        path = $"{path} > {widget.GetType().Name}{(widget is Label label ? $" \"{label.Text}\"" : "")}";
        if (widget.WindowBounds.Right > PhoneWidth + 0.5f) found.Add($"{path}: right edge {widget.WindowBounds.Right}");
        // Their content is larger than they are, and the user moves it.
        if (widget is Viewport or Scroll { Direction: not ScrollDirection.Vertical }) return;
        foreach (var child in widget.Children) CollectTooWide(child, path, found);
    }
}
