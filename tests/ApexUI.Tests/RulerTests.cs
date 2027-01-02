namespace ApexUI.Tests;

public class RulerTests
{
    [Fact]
    public void Adaptive_major_step_follows_1_2_5_progression_across_scales()
    {
        Assert.Equal(100, Ruler.ComputeMajorStep(pixelsPerUnit: 1.0, minSpacing: 56.0), 6);
        Assert.Equal(50, Ruler.ComputeMajorStep(pixelsPerUnit: 1.5, minSpacing: 56.0), 6);
        Assert.Equal(20, Ruler.ComputeMajorStep(pixelsPerUnit: 3.0, minSpacing: 56.0), 6);
        Assert.Equal(10, Ruler.ComputeMajorStep(pixelsPerUnit: 6.0, minSpacing: 56.0), 6);
        Assert.Equal(5, Ruler.ComputeMajorStep(pixelsPerUnit: 12.0, minSpacing: 56.0), 6);
        Assert.Equal(2, Ruler.ComputeMajorStep(pixelsPerUnit: 30.0, minSpacing: 56.0), 6);
        Assert.Equal(1, Ruler.ComputeMajorStep(pixelsPerUnit: 60.0, minSpacing: 56.0), 6);
        Assert.Equal(500, Ruler.ComputeMajorStep(pixelsPerUnit: 0.2, minSpacing: 56.0), 6);
        Assert.Equal(0.5, Ruler.ComputeMajorStep(pixelsPerUnit: 150.0, minSpacing: 56.0), 6);
    }

    [Fact]
    public void Coordinate_conversion_round_trips_for_both_orientations()
    {
        var horiz = new Ruler(Orientation.Horizontal) { Origin = 40f, Scale = 2.5f };
        horiz.Measure(new Size(400f, 22f));
        horiz.Arrange(new Rect(22f, 0f, 400f, 22f));

        float sx = horiz.ContentToScreen(100f);
        Assert.Equal(22f + 40f + 250f, sx, 0.01f);
        Assert.Equal(100f, horiz.ScreenToContent(sx), 0.01f);

        var vert = new Ruler(Orientation.Vertical) { Origin = -15f, Scale = 0.5f };
        vert.Measure(new Size(22f, 300f));
        vert.Arrange(new Rect(0f, 22f, 22f, 300f));

        float sy = vert.ContentToScreen(200f);
        Assert.Equal(22f - 15f + 100f, sy, 0.01f);
        Assert.Equal(200f, vert.ScreenToContent(sy), 0.01f);
    }

    [Fact]
    public void Measure_respects_orientation_and_thickness()
    {
        var horiz = new Ruler(Orientation.Horizontal).WithThickness(24f);
        horiz.Measure(new Size(500f, 300f));
        Assert.Equal(new Size(500f, 24f), horiz.DesiredSize);

        var vert = new Ruler(Orientation.Vertical).WithThickness(20f);
        vert.Measure(new Size(500f, 300f));
        Assert.Equal(new Size(20f, 300f), vert.DesiredSize);
    }

    [Fact]
    public void Drag_out_gesture_fires_started_moved_completed_and_reports_inside_state()
    {
        var ruler = new Ruler(Orientation.Horizontal) { Origin = 0f, Scale = 1f };
        int started = 0;
        int moved = 0;
        RulerDragEvent? completed = null;
        ruler.DragOutStarted += _ => started++;
        ruler.DragOutMoved += _ => moved++;
        ruler.DragOutCompleted += e => completed = e;

        var root = new Column(ruler, new FixedBox(400f, 200f));
        var (_, platform) = TestPlatform.Show(root, 400, 222);
        platform.Render().Dispose();

        platform.Press(100f, 10f);
        platform.Move(100f, 16f);
        Assert.Equal(1, started);
        Assert.True(ruler.IsDraggingOut);

        platform.Move(120f, 80f);
        platform.Release(120f, 80f);

        Assert.False(ruler.IsDraggingOut);
        Assert.Equal(1, started);
        Assert.True(moved >= 2);
        Assert.NotNull(completed);
        Assert.False(completed!.Value.IsInsideRuler);
        Assert.Equal(80f, completed.Value.WindowY, 0.5f);
        Assert.Equal(120f, completed.Value.AlongContent, 0.5f);
    }

    [Fact]
    public void Right_click_cancels_active_drag_out_without_completing()
    {
        var ruler = new Ruler(Orientation.Vertical);
        int cancelled = 0;
        int completed = 0;
        ruler.DragOutCancelled += () => cancelled++;
        ruler.DragOutCompleted += _ => completed++;

        var root = new Row(ruler, new FixedBox(300f, 200f));
        var (_, platform) = TestPlatform.Show(root, 322, 200);
        platform.Render().Dispose();

        platform.Press(10f, 60f);
        platform.Move(80f, 60f);
        Assert.True(ruler.IsDraggingOut);

        platform.Listener.PointerDown(80f, 60f, PointerButton.Right, KeyModifiers.None);
        platform.Listener.PointerUp(80f, 60f, PointerButton.Right, KeyModifiers.None);
        platform.Release(80f, 60f);

        Assert.False(ruler.IsDraggingOut);
        Assert.Equal(1, cancelled);
        Assert.Equal(0, completed);
    }

    [Fact]
    public void Steady_state_redraw_allocates_zero_bytes()
    {
        var horiz = new Ruler(Orientation.Horizontal)
        {
            Origin = 50f,
            Scale = 1.5f,
            CursorPosition = 120f,
            HighlightStart = 40f,
            HighlightEnd = 200f,
        };
        var vert = new Ruler(Orientation.Vertical)
        {
            Origin = 30f,
            Scale = 1.5f,
            CursorPosition = 85f,
            HighlightStart = 20f,
            HighlightEnd = 160f,
        };
        var root = new Column(
            horiz,
            new Row(vert, new FixedBox(400f, 240f)));

        root.Measure(new Size(422f, 262f));
        root.Arrange(new Rect(0f, 0f, 422f, 262f));

        using var surface = SKSurface.Create(new SKImageInfo(422, 262));
        using var ctx = new DrawContext(surface.Canvas, Theme.Dark, 1f);

        Assert.Equal(0, TestCanvas.MinAllocatedBytes(() =>
        {
            horiz.Draw(ctx);
            vert.Draw(ctx);
        }));
    }
}
