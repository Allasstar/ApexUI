namespace ApexUI.Tests;

public class LevelMeterTests
{
    [Fact]
    public void Value_and_peak_hold_clamp_to_valid_range()
    {
        var meter = new LevelMeter();
        meter.Value = 1.5f;
        Assert.Equal(1f, meter.Value);

        meter.Value = -0.2f;
        Assert.Equal(0f, meter.Value);

        meter.PeakHold = 2.0f;
        Assert.Equal(1f, meter.PeakHold);

        meter.PeakHold = -0.5f;
        Assert.Equal(-1f, meter.PeakHold);
    }

    [Fact]
    public void Orientation_controls_measured_dimensions()
    {
        var horiz = new LevelMeter { Orientation = Orientation.Horizontal };
        horiz.Measure(Size.Infinite);
        Assert.True(horiz.DesiredSize.Width > horiz.DesiredSize.Height);

        var vert = new LevelMeter { Orientation = Orientation.Vertical };
        vert.Measure(Size.Infinite);
        Assert.True(vert.DesiredSize.Height > vert.DesiredSize.Width);
    }

    [Fact]
    public void Bind_updates_value_from_bindable_source()
    {
        var level = new Bindable<float>(0.25f);
        var meter = new LevelMeter().Bind(level);
        var (_, platform) = TestPlatform.Show(meter, 140, 20);
        platform.Render().Dispose();

        Assert.Equal(0.25f, meter.Value, 3);
        level.Value = 0.85f;
        Assert.Equal(0.85f, meter.Value, 3);
    }

    [Fact]
    public void Drawing_segmented_and_continuous_meters_allocates_zero_bytes()
    {
        var segmented = new LevelMeter { Value = 0.78f, PeakHold = 0.92f, Segmented = true, SegmentCount = 16 };
        segmented.Measure(new Size(160f, 14f));
        segmented.Arrange(new Rect(0f, 0f, 160f, 14f));

        var smooth = new LevelMeter { Value = 0.85f, PeakHold = 0.95f, Segmented = false, Orientation = Orientation.Vertical };
        smooth.Measure(new Size(14f, 120f));
        smooth.Arrange(new Rect(0f, 0f, 14f, 120f));

        using var surface = SKSurface.Create(new SKImageInfo(200, 140));
        using var ctx = new DrawContext(surface.Canvas, Theme.Dark, 1f);

        Assert.Equal(0, TestCanvas.MinAllocatedBytes(() => segmented.Draw(ctx)));
        Assert.Equal(0, TestCanvas.MinAllocatedBytes(() => smooth.Draw(ctx)));
    }
}
