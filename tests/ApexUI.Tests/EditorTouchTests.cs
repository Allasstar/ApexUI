namespace ApexUI.Tests;

public class EditorTouchTests
{
    private static readonly TimeSpan Rest = TimeSpan.FromMilliseconds(120);

    private static TimelineView Timeline(int trackCount = 1)
    {
        var timeline = new TimelineView
        {
            Height = 120f, TotalFrames = 100, PixelsPerFrame = 10f, HeaderColumnWidth = 100f, HeaderHeight = 26f, RowHeight = 24f,
        };
        var tracks = new List<TimelineTrack>();
        for (int i = 0; i < trackCount; i++) tracks.Add(new TimelineTrack { Id = i + 1, Label = "Track", Keyframes = [new(10)] });
        timeline.SetTracks(tracks);
        return timeline;
    }

    private static CurveGraph Curve()
    {
        var graph = new CurveGraph { Height = 240f, MinTime = 0f, MaxTime = 60f };
        graph.SetSeries([new CurveSeries { Id = 1, Label = "Value", Points = [new CurvePoint(0f, 0f), new CurvePoint(30f, 50f), new CurvePoint(60f, 20f)] }]);
        graph.SetViewRange(0f, 60f, 0f, 100f);
        return graph;
    }

    private static NodeGraph Nodes()
    {
        var graph = new NodeGraph { Height = 300f };
        graph.SetGraph([new GraphNodeView { Id = 1, Title = "Node", X = 40f, Y = 40f, Width = 140f }], [], []);
        return graph;
    }

    private static TestPlatform ShowInPage(Widget editor, out Scroll page)
    {
        page = new Scroll(new Column(editor, new FixedBox(300, 2000)));
        var (_, platform) = TestPlatform.Show(page, 420, 400);
        platform.Render().Dispose();
        return platform;
    }

    private static float Offset(Widget scroller) => -scroller.ChildTransform.OffsetY;

    private static void SwipeAndLift(TestPlatform platform, float x0, float y0, float x1, float y1)
    {
        platform.Swipe(x0, y0, x1, y1);
        platform.Touch(TouchPhase.Ended, x1, y1);
    }

    private static void Pinch(TestPlatform platform, float cx, float cy, float from, float to)
    {
        platform.Touch(TouchPhase.Began, cx - from, cy, 0);
        platform.Touch(TouchPhase.Began, cx + from, cy, 1);
        platform.Touch(TouchPhase.Moved, cx - to, cy, 0);
        platform.Touch(TouchPhase.Moved, cx + to, cy, 1);
        platform.Touch(TouchPhase.Ended, cx + to, cy, 1);
        platform.Touch(TouchPhase.Ended, cx - to, cy, 0);
    }

    [Fact]
    public void A_finger_scrubs_a_waveform_sideways_and_scrolls_the_page_over_it()
    {
        var waveform = new WaveformView { Height = 60f, Peaks = new float[32], Playhead = 0f };
        var platform = ShowInPage(waveform, out var page);

        SwipeAndLift(platform, 20, 30, 200, 30);
        Assert.InRange(waveform.Playhead, 0.4f, 0.6f);
        Assert.Equal(0f, Offset(page));

        float playhead = waveform.Playhead;
        platform.Swipe(20, 50, 20, 10);
        Assert.Equal(playhead, waveform.Playhead);
        Assert.Equal(40f, Offset(page), 0.01f);
    }

    [Fact]
    public void A_finger_drags_a_guide_out_of_a_ruler()
    {
        var ruler = new Ruler();
        int completed = 0;
        ruler.DragOutCompleted += _ => completed++;
        var platform = ShowInPage(ruler, out var page);

        SwipeAndLift(platform, 100, 10, 100, 150);

        Assert.Equal(1, completed);
        Assert.Equal(0f, Offset(page));
    }

    [Fact]
    public void A_finger_scrolls_a_history_list_without_activating_a_row()
    {
        var list = new HistoryList { Height = 100f };
        var items = new HistoryListItem[30];
        for (int i = 0; i < items.Length; i++) items[i] = new($"Step {i}");
        list.SetItems(items, currentIndex: 0, autoScrollToCurrent: false);
        var activated = new List<int>();
        list.ItemActivated += activated.Add;
        var (_, platform) = TestPlatform.Show(list, 260, 100);
        platform.Render().Dispose();

        platform.Touch(TouchPhase.Began, 50, 80);
        platform.Advance(Rest);
        platform.Touch(TouchPhase.Moved, 50, 80 - HistoryList.DefaultRowHeight);
        platform.Touch(TouchPhase.Moved, 50, 80 - 2 * HistoryList.DefaultRowHeight);
        platform.Advance(TimeSpan.FromMilliseconds(300));
        platform.Touch(TouchPhase.Ended, 50, 80 - 2 * HistoryList.DefaultRowHeight);
        Assert.Empty(activated);

        platform.Tap(50, HistoryList.DefaultRowHeight * 0.5f);
        Assert.Equal([2], activated);
    }

    [Fact]
    public void A_tap_runs_a_palette_command_once()
    {
        int runs = 0;
        var (host, platform) = TestPlatform.Show(new FixedBox(390, 600), 390, 600);
        var palette = new CommandPalette();
        palette.SetItems([new CommandPaletteItem { Id = "a", Title = "Only command", Execute = () => runs++ }]);
        palette.Open(host);
        platform.Render().Dispose();

        for (float y = 90; y < 600 && runs == 0 && palette.IsOpen; y += 18) platform.Tap(195, y);

        Assert.Equal(1, runs);
    }

    [Fact]
    public void A_finger_scrolls_the_timeline_and_moves_only_the_key_it_lands_on()
    {
        var timeline = Timeline();
        var moves = new List<TimelineKeyMove>();
        timeline.KeyframesMoved += m => moves.AddRange(m);
        var platform = ShowInPage(timeline, out var page);

        // Key at x = 100 + 10 × 10, track row centre at y = 26 + 12; the finger is 10 units off.
        SwipeAndLift(platform, 210, 38, 260, 38);
        var move = Assert.Single(moves);
        Assert.Equal((10, 15), (move.FromFrame, move.ToFrame));
        Assert.Equal(0f, timeline.ScrollFrame);

        platform.Swipe(380, 38, 330, 38);
        Assert.Equal(5f, timeline.ScrollFrame, 0.01f);
        Assert.Single(moves);
        platform.Touch(TouchPhase.Cancelled, 330, 38);

        platform.Swipe(380, 90, 380, 60);
        Assert.Equal(30f, Offset(page), 0.01f);
    }

    [Fact]
    public void A_finger_scrolls_timeline_tracks_that_do_not_fit()
    {
        var timeline = Timeline(trackCount: 20);
        var platform = ShowInPage(timeline, out var page);

        platform.Swipe(380, 100, 380, 52);

        Assert.Equal(48f, timeline.ScrollY, 0.01f);
        Assert.Equal(0f, Offset(page));
    }

    [Fact]
    public void Two_fingers_zoom_the_editors()
    {
        var timeline = Timeline();
        Pinch(ShowInPage(timeline, out _), 250, 60, 30, 60);
        Assert.Equal(20f, timeline.PixelsPerFrame, 0.01f);

        var curve = Curve();
        Pinch(ShowInPage(curve, out _), 250, 180, 30, 60);
        Assert.Equal(30f, curve.ViewMaxTime - curve.ViewMinTime, 0.01f);

        var nodes = Nodes();
        Pinch(ShowInPage(nodes, out _), 300, 200, 30, 60);
        Assert.Equal(2f, nodes.Zoom, 0.01f);
    }

    [Fact]
    public void A_finger_drags_a_curve_point_and_pans_beside_it()
    {
        var graph = Curve();
        int moved = 0;
        graph.PointsMoved += _ => moved++;
        var platform = ShowInPage(graph, out var page);

        float x = graph.TimeToX(30f), y = graph.ValueToY(50f);
        SwipeAndLift(platform, x, y, x + 30, y - 30);
        Assert.Equal(1, moved);
        Assert.Equal(0f, graph.ViewMinTime);

        platform.Swipe(graph.TimeToX(45f), graph.ValueToY(85f), graph.TimeToX(45f) - 40, graph.ValueToY(85f));
        Assert.True(graph.ViewMinTime > 0f);
        Assert.Equal(1, moved);
        Assert.Equal(0f, Offset(page));
    }

    [Fact]
    public void A_finger_drags_a_node_and_pans_the_empty_canvas()
    {
        var graph = Nodes();
        int moved = 0;
        graph.NodesMoved += _ => moved++;
        var platform = ShowInPage(graph, out var page);

        SwipeAndLift(platform, 120, 52, 160, 92);
        Assert.Equal(1, moved);
        Assert.Equal(0f, graph.PanX);

        platform.Swipe(300, 250, 260, 220);
        Assert.Equal((-40f, -30f), (graph.PanX, graph.PanY));
        Assert.Equal(1, moved);
        Assert.Equal(0f, Offset(page));
    }

    [Fact]
    public void A_resting_finger_that_starts_to_pan_leaves_no_box_selection_behind()
    {
        var graph = Nodes();
        graph.SelectNode(1);
        var platform = ShowInPage(graph, out _);

        platform.Touch(TouchPhase.Began, 300, 250);
        platform.Advance(Rest);
        platform.Touch(TouchPhase.Moved, 280, 230);
        platform.Touch(TouchPhase.Ended, 280, 230);
        graph.ClearSelection();

        platform.Move(20, 20);
        Assert.Empty(graph.SelectedNodes);
    }

    [Fact]
    public void Holding_a_finger_opens_the_editors_context_menu()
    {
        int timelineMenus = 0, nodeMenus = 0, canvasMenus = 0;
        var timeline = Timeline();
        timeline.ContextMenuRequested += (_, _, _, _) => timelineMenus++;
        var platform = ShowInPage(timeline, out _);
        platform.Touch(TouchPhase.Began, 350, 38);
        platform.Advance(TimeSpan.FromMilliseconds(600));
        platform.Touch(TouchPhase.Ended, 350, 38);
        Assert.Equal(1, timelineMenus);

        var graph = Nodes();
        graph.NodeContextMenuRequested += (_, _, _) => nodeMenus++;
        graph.CanvasContextMenuRequested += (_, _, _, _) => canvasMenus++;
        platform = ShowInPage(graph, out _);
        foreach (var (x, y) in new[] { (120f, 52f), (300f, 250f) })
        {
            platform.Touch(TouchPhase.Began, x, y);
            platform.Advance(TimeSpan.FromMilliseconds(600));
            platform.Touch(TouchPhase.Ended, x, y);
        }
        Assert.Equal((1, 1), (nodeMenus, canvasMenus));
    }
}
