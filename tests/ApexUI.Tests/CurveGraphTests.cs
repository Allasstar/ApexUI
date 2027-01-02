namespace ApexUI.Tests;

public class CurveGraphTests
{
    private static CurveGraph MakeSampleGraph(out List<CurvePoint> points)
    {
        points =
        [
            new CurvePoint(0f, 0f, CurveInterpolation.Linear, 0.33f, 0.33f, 0.67f, 0.67f),
            new CurvePoint(30f, 100f, CurveInterpolation.EaseInOut, 0.42f, 0f, 0.58f, 1f),
            new CurvePoint(60f, 20f, CurveInterpolation.Linear, 0.33f, 0.33f, 0.67f, 0.67f),
        ];

        var graph = new CurveGraph
        {
            MinTime = 0f,
            MaxTime = 60f,
            ShowPresets = true,
            ShowTimeHeader = true,
        };
        graph.SetSeries([
            new CurveSeries
            {
                Id = 1,
                Label = "Value",
                Color = new SKColor(0x60, 0xA5, 0xFA),
                Points = points,
            },
        ]);
        graph.SetViewRange(0f, 60f, 0f, 100f);
        return graph;
    }

    [Fact]
    public void Selecting_and_dragging_point_emits_move_and_right_click_cancels()
    {
        var graph = MakeSampleGraph(out _);
        var moves = new List<CurvePointMove>();
        graph.PointsMoved += m => moves.AddRange(m);

        var (_, platform) = TestPlatform.Show(graph, 600, 240);
        platform.Render().Dispose();

        // Point 1 is at t=30, v=100.
        float px = graph.TimeToX(30f);
        float py = graph.ValueToY(100f);

        platform.Press(px, py);
        Assert.True(graph.IsPointSelected(new CurvePointId(1, 1)));

        // Drag and cancel with right click.
        platform.Move(px + 40f, py + 30f);
        platform.Listener.PointerDown(px + 40f, py + 30f, PointerButton.Right, KeyModifiers.None);
        platform.Listener.PointerUp(px + 40f, py + 30f, PointerButton.Right, KeyModifiers.None);
        platform.Release(px + 40f, py + 30f);
        Assert.Empty(moves);

        // Now drag and commit.
        platform.Press(px, py);
        platform.Move(graph.TimeToX(40f), graph.ValueToY(60f));
        platform.Release(graph.TimeToX(40f), graph.ValueToY(60f));

        CurvePointMove move = Assert.Single(moves);
        Assert.Equal(1, move.SeriesId);
        Assert.Equal(1, move.PointIndex);
        Assert.Equal(40f, move.ToTime, 0.5f);
        Assert.Equal(60f, move.ToValue, 1.5f);
    }

    [Fact]
    public void Dragging_tangent_handle_emits_tangent_change()
    {
        var graph = MakeSampleGraph(out _);
        CurveTangentChange? received = null;
        graph.TangentChanged += c => received = c;

        var (_, platform) = TestPlatform.Show(graph, 600, 240);
        platform.Render().Dispose();

        // Select point 0 so its outgoing tangent handle (0.33, 0.33) on segment [0..30, 0..100] is visible.
        graph.SelectPoint(new CurvePointId(1, 0));
        platform.Render().Dispose();

        float hx = graph.TimeToX(0f + 0.33f * 30f);
        float hy = graph.ValueToY(0f + 0.33f * 100f);
        float destX = graph.TimeToX(0f + 0.70f * 30f);
        float destY = graph.ValueToY(0f + 0.15f * 100f);

        platform.Press(hx, hy);
        platform.Move(destX, destY);
        platform.Release(destX, destY);

        Assert.NotNull(received);
        Assert.Equal(1, received.Value.SeriesId);
        Assert.Equal(0, received.Value.LeftPointIndex);
        Assert.InRange(received.Value.HandleOutX, 0.65f, 0.75f);
        Assert.InRange(received.Value.HandleOutY, 0.10f, 0.20f);
    }

    [Fact]
    public void Preset_bar_applies_interpolation_and_fit_button_frames_series()
    {
        var graph = MakeSampleGraph(out _);
        CurveInterpolation? picked = null;
        graph.PresetSelected += p => picked = p;

        var (_, platform) = TestPlatform.Show(graph, 600, 240);
        graph.SelectPoint(new CurvePointId(1, 0));
        graph.SetViewRange(-100f, 200f, -500f, 500f);
        platform.Render().Dispose();

        // Click first preset chip ("Linear") near top-left of preset bar.
        platform.Click(24f, 13f);
        Assert.Equal(CurveInterpolation.Linear, picked);

        // Click "Fit" button near top-right of preset bar.
        platform.Click(580f, 13f);
        Assert.InRange(graph.ViewMinTime, -10f, 0f);
        Assert.InRange(graph.ViewMaxTime, 60f, 70f);
        Assert.InRange(graph.ViewMinValue, -20f, 0f);
        Assert.InRange(graph.ViewMaxValue, 100f, 120f);
    }

    [Fact]
    public void Time_header_scrubbing_wheel_zoom_and_keyboard_delete_work()
    {
        var graph = MakeSampleGraph(out _);
        int scrubEnded = 0;
        int deleteRequested = 0;
        graph.ScrubEnded += () => scrubEnded++;
        graph.DeleteSelectedRequested += () => deleteRequested++;

        var (_, platform) = TestPlatform.Show(graph, 600, 240);
        platform.Render().Dispose();

        // Scrub time header (PresetBar=26, TimeHeader=22 -> center Y=37).
        float t15X = graph.TimeToX(15f);
        platform.Press(t15X, 37f);
        Assert.Equal(15f, graph.CurrentTime, 0.5f);
        platform.Release(t15X, 37f);
        Assert.Equal(1, scrubEnded);

        // Wheel zoom shrinks visible span.
        float beforeSpan = graph.ViewMaxTime - graph.ViewMinTime;
        platform.Move(graph.TimeToX(30f), graph.ValueToY(50f));
        platform.Listener.Wheel(0f, 1f, KeyModifiers.None);
        Assert.True((graph.ViewMaxTime - graph.ViewMinTime) < beforeSpan);

        // Keyboard delete when a point is selected.
        graph.SelectPoint(new CurvePointId(1, 1));
        platform.Key(Key.Delete);
        Assert.Equal(1, deleteRequested);
    }

    [Fact]
    public void Double_click_requests_point_add_and_easing_math_matches_endpoints()
    {
        var graph = MakeSampleGraph(out _);
        (int seriesId, float time, float value) added = default;
        graph.PointAddRequested += (sid, t, v) => added = (sid, t, v);

        var (_, platform) = TestPlatform.Show(graph, 600, 240);
        platform.Render().Dispose();

        float tx = graph.TimeToX(20f);
        float ty = graph.ValueToY(50f);
        platform.Click(tx, ty);
        platform.Click(tx, ty);
        Assert.Equal(1, added.seriesId);
        Assert.Equal(20f, added.time, 1f);
        Assert.Equal(50f, added.value, 2f);

        Assert.Equal(0f, CurvePoint.EvaluateEasing(CurveInterpolation.EaseInOut, 0.42f, 0f, 0.58f, 1f, 0f), 4);
        Assert.Equal(0.5f, CurvePoint.EvaluateEasing(CurveInterpolation.EaseInOut, 0.42f, 0f, 0.58f, 1f, 0.5f), 2);
        Assert.Equal(1f, CurvePoint.EvaluateEasing(CurveInterpolation.EaseInOut, 0.42f, 0f, 0.58f, 1f, 1f), 4);
        Assert.True(CurvePoint.EvaluateEasing(CurveInterpolation.Back, 0.34f, 1.56f, 0.64f, 1f, 0.5f) > 0.8f);
        Assert.InRange(CurvePoint.EvaluateEasing(CurveInterpolation.Bounce, 0.33f, 0.33f, 0.67f, 0.67f, 0.5f), 0.7f, 0.9f);
    }
}
