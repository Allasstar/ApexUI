using ApexUI.Desktop;

namespace ApexUI.Tests;

public sealed class WindowPlacementTests
{
    private static readonly ScreenRect Primary = new(0, 0, 1920, 1040);
    private static readonly ScreenRect LeftMonitor = new(-1920, 0, 1920, 1040);

    [Fact]
    public void IsValid_requires_positive_width_and_height()
    {
        Assert.True(new WindowPlacement(100, 100, 1280, 800).IsValid);
        Assert.False(new WindowPlacement(100, 100, 0, 800).IsValid);
        Assert.False(new WindowPlacement(100, 100, 1280, -1).IsValid);
    }

    [Fact]
    public void IsPositionVisible_accepts_window_on_primary_or_secondary_monitor()
    {
        ScreenRect[] monitors = [Primary, LeftMonitor];

        Assert.True(WindowPlacement.IsPositionVisible(100, 80, 1280, 800, monitors));
        Assert.True(WindowPlacement.IsPositionVisible(-1500, 100, 1280, 800, monitors));
    }

    [Fact]
    public void IsPositionVisible_rejects_disconnected_monitor_coordinates()
    {
        ScreenRect[] monitors = [Primary];

        Assert.False(WindowPlacement.IsPositionVisible(2500, 100, 1280, 800, monitors));
        Assert.False(WindowPlacement.IsPositionVisible(-2000, 100, 1280, 800, monitors));
    }

    [Fact]
    public void IsPositionVisible_rejects_title_bar_off_top_or_bottom()
    {
        ScreenRect[] monitors = [Primary];

        Assert.False(WindowPlacement.IsPositionVisible(100, -100, 1280, 800, monitors));
        Assert.False(WindowPlacement.IsPositionVisible(100, 1020, 1280, 800, monitors));
    }
}
