namespace ApexUI.Tests;

public class NodeGraphTests
{
    private static NodeGraph MakeSampleGraph(out List<GraphNodeView> nodes, out List<GraphLinkView> links)
    {
        var floatCol = new SKColor(0x60, 0xA5, 0xFA);
        var colorCol = new SKColor(0xFB, 0xBF, 0x24);

        nodes =
        [
            new GraphNodeView
            {
                Id = 1,
                Title = "Source",
                HeaderColor = new SKColor(0x2B, 0x5B, 0x84),
                X = 40f,
                Y = 40f,
                Width = 140f,
                Outputs =
                [
                    new("val", "Value", GraphPortDirection.Output, floatCol, "float"),
                    new("col", "Color", GraphPortDirection.Output, colorCol, "color", GraphPortShape.Square),
                ],
            },
            new GraphNodeView
            {
                Id = 2,
                Title = "Target",
                HeaderColor = new SKColor(0x7A, 0x2E, 0x3A),
                X = 280f,
                Y = 40f,
                Width = 140f,
                BodyHeight = 16f,
                Inputs =
                [
                    new("val", "Value", GraphPortDirection.Input, floatCol, "float", GraphPortShape.Diamond),
                    new("col", "Color", GraphPortDirection.Input, colorCol, "color", GraphPortShape.Square),
                ],
            },
        ];

        links =
        [
            new GraphLinkView(10, 1, "val", 2, "val"),
        ];

        var frames = new List<GraphFrameView>
        {
            new() { Id = 1, Title = "Group", X = 20f, Y = 10f, Width = 420f, Height = 160f, Color = floatCol },
        };

        var graph = new NodeGraph();
        graph.SetGraph(nodes, links, frames);
        return graph;
    }

    [Fact]
    public void Selecting_and_dragging_node_emits_move_and_right_click_cancels()
    {
        NodeGraph graph = MakeSampleGraph(out List<GraphNodeView> nodes, out _);
        var moves = new List<GraphNodeMove>();
        graph.NodesMoved += m => moves.AddRange(m);

        var (_, platform) = TestPlatform.Show(graph, 640, 320);
        platform.Render().Dispose();

        Rect r = graph.GetNodeScreenRect(1);
        float cx = r.X + r.Width * 0.5f;
        float cy = r.Y + 12f;

        // Drag and cancel with right-click.
        platform.Press(cx, cy);
        Assert.True(graph.IsNodeSelected(1));
        platform.Move(cx + 50f, cy + 30f);
        platform.Listener.PointerDown(cx + 50f, cy + 30f, PointerButton.Right, KeyModifiers.None);
        platform.Listener.PointerUp(cx + 50f, cy + 30f, PointerButton.Right, KeyModifiers.None);
        platform.Release(cx + 50f, cy + 30f);
        Assert.Empty(moves);
        Assert.Equal(40f, nodes[0].X);

        // Now drag and commit.
        platform.Press(cx, cy);
        platform.Move(cx + 60f, cy + 25f);
        platform.Release(cx + 60f, cy + 25f);

        GraphNodeMove move = Assert.Single(moves);
        Assert.Equal(1, move.NodeId);
        Assert.Equal(100f, move.ToX, 0.5f);
        Assert.Equal(65f, move.ToY, 0.5f);
        Assert.Equal(100f, nodes[0].X, 0.5f);
    }

    [Fact]
    public void Dragging_wire_between_ports_emits_link_and_respects_CanConnect()
    {
        NodeGraph graph = MakeSampleGraph(out _, out _);
        graph.CanConnect = (from, to) => from.PortName == to.PortName;

        GraphLinkRequest? linked = null;
        GraphCanvasDrop? dropped = null;
        graph.LinkRequested += req => linked = req;
        graph.LinkDroppedOnCanvas += d => dropped = d;

        var (_, platform) = TestPlatform.Show(graph, 640, 320);
        platform.Render().Dispose();

        Assert.True(graph.TryGetPortScreenPosition(new GraphPortRef(1, "col", GraphPortDirection.Output), out float sx, out float sy));
        Assert.True(graph.TryGetPortScreenPosition(new GraphPortRef(2, "val", GraphPortDirection.Input), out float badX, out float badY));
        Assert.True(graph.TryGetPortScreenPosition(new GraphPortRef(2, "col", GraphPortDirection.Input), out float okX, out float okY));

        // Incompatible port rejected by CanConnect.
        platform.Press(sx, sy);
        platform.Move(badX, badY);
        platform.Release(badX, badY);
        Assert.Null(linked);

        // Compatible port emits normalized Output -> Input link.
        platform.Press(sx, sy);
        platform.Move(okX, okY);
        platform.Release(okX, okY);
        Assert.Equal(new GraphLinkRequest(1, "col", 2, "col"), linked);

        // Dropping wire on empty canvas emits LinkDroppedOnCanvas.
        platform.Press(sx, sy);
        platform.Move(520f, 240f);
        platform.Release(520f, 240f);
        Assert.NotNull(dropped);
        Assert.Equal(new GraphPortRef(1, "col", GraphPortDirection.Output), dropped.Value.SourcePort);
    }

    [Fact]
    public void Alt_drag_knife_cuts_intersected_wires()
    {
        NodeGraph graph = MakeSampleGraph(out _, out _);
        var cutIds = new List<int>();
        graph.LinksCutRequested += ids => cutIds.AddRange(ids);

        var (_, platform) = TestPlatform.Show(graph, 640, 320);
        platform.Render().Dispose();

        Assert.True(graph.TryGetPortScreenPosition(new GraphPortRef(1, "val", GraphPortDirection.Output), out float x0, out float y0));
        Assert.True(graph.TryGetPortScreenPosition(new GraphPortRef(2, "val", GraphPortDirection.Input), out float x1, out float y1));
        float midX = (x0 + x1) * 0.5f;
        float midY = (y0 + y1) * 0.5f;

        platform.Listener.PointerDown(midX, midY - 30f, PointerButton.Left, KeyModifiers.Alt);
        platform.Listener.PointerMove(midX, midY + 30f, KeyModifiers.Alt);
        platform.Listener.PointerUp(midX, midY + 30f, PointerButton.Left, KeyModifiers.Alt);

        int cut = Assert.Single(cutIds);
        Assert.Equal(10, cut);
    }

    [Fact]
    public void Clicking_collapse_chevron_toggles_node_and_shrinks_bounds()
    {
        NodeGraph graph = MakeSampleGraph(out List<GraphNodeView> nodes, out _);
        (int Id, bool Collapsed)? toggled = null;
        graph.NodeCollapseToggled += (id, c) => toggled = (id, c);

        var (_, platform) = TestPlatform.Show(graph, 640, 320);
        platform.Render().Dispose();

        Rect before = graph.GetNodeScreenRect(1);
        platform.Click(before.X + 10f, before.Y + 13f);

        Assert.Equal((1, true), toggled);
        Assert.True(nodes[0].IsCollapsed);
        Assert.True(graph.GetNodeScreenRect(1).Height < before.Height);
    }

    [Fact]
    public void Pan_zoom_marquee_and_keyboard_shortcuts_work()
    {
        NodeGraph graph = MakeSampleGraph(out _, out _);
        int deleted = 0;
        int copied = 0;
        int muted = 0;
        graph.DeleteSelectedRequested += () => deleted++;
        graph.CopyRequested += () => copied++;
        graph.MuteToggleRequested += () => muted++;

        var (_, platform) = TestPlatform.Show(graph, 640, 320);
        platform.Render().Dispose();

        // Wheel zoom increases Zoom around pointer.
        float beforeZoom = graph.Zoom;
        platform.Move(300f, 150f);
        platform.Listener.Wheel(0f, 1f, KeyModifiers.None);
        Assert.True(graph.Zoom > beforeZoom);

        // Middle-drag pan shifts PanX/PanY.
        float beforePanX = graph.PanX;
        platform.Listener.PointerDown(300f, 150f, PointerButton.Middle, KeyModifiers.None);
        platform.Listener.PointerMove(340f, 175f, KeyModifiers.None);
        platform.Listener.PointerUp(340f, 175f, PointerButton.Middle, KeyModifiers.None);
        Assert.Equal(beforePanX + 40f, graph.PanX, 0.5f);

        // FitAll brings nodes cleanly inside view.
        graph.FitAll();
        Rect r1 = graph.GetNodeScreenRect(1);
        Rect r2 = graph.GetNodeScreenRect(2);
        Assert.True(r1.X >= 0f && r2.Right <= 640f);

        // Marquee over node 1 selects only node 1.
        platform.Press(r1.X - 8f, r1.Y - 8f);
        platform.Move(r1.Right + 8f, r1.Bottom + 8f);
        platform.Release(r1.Right + 8f, r1.Bottom + 8f);
        Assert.True(graph.IsNodeSelected(1));
        Assert.False(graph.IsNodeSelected(2));

        // Keyboard shortcuts.
        platform.Key(Key.C, KeyGesture.PrimaryModifier);
        platform.Key(Key.M);
        platform.Key(Key.Delete);
        Assert.Equal(1, copied);
        Assert.Equal(1, muted);
        Assert.Equal(1, deleted);
    }

    [Fact]
    public void Renders_custom_body_and_both_themes_cleanly()
    {
        NodeGraph graph = MakeSampleGraph(out _, out _);
        int bodyDraws = 0;
        graph.DrawNodeBody = (ctx, node, rect) =>
        {
            bodyDraws++;
            ctx.FillRect(rect, ctx.Theme.Primary);
        };

        TestCanvas.Draw(graph, 640, 320, Theme.Dark);
        TestCanvas.Draw(graph, 640, 320, Theme.Light);
        Assert.Equal(2, bodyDraws);
    }

    [Fact]
    public void Pinned_nodes_and_ports_render_visibly_when_expanded_and_collapsed()
    {
        static SKBitmap Render(bool pinned, bool collapsed)
        {
            var floatCol = new SKColor(0x60, 0xA5, 0xFA);
            var nodes = new List<GraphNodeView>
            {
                new()
                {
                    Id = 1,
                    Title = "Noise",
                    HeaderColor = new SKColor(0x10, 0xB9, 0x81),
                    X = 40f,
                    Y = 40f,
                    Width = 188f,
                    IsCollapsed = collapsed,
                    IsPinned = pinned,
                    Inputs =
                    [
                        new("size", "Size", GraphPortDirection.Input, floatCol, "float", IsPinned: pinned),
                        new("seed", "Seed", GraphPortDirection.Input, floatCol, "float", IsPinned: pinned),
                    ],
                    Outputs =
                    [
                        new("val", "Value", GraphPortDirection.Output, floatCol, "float"),
                    ],
                },
            };

            var graph = new NodeGraph();
            graph.SetGraph(nodes, []);
            var (host, platform) = TestPlatform.Show(graph, 300, 160);
            host.Theme = Theme.Dark;
            return platform.Render();
        }

        static int CountDifferentPixels(SKBitmap a, SKBitmap b)
        {
            int diff = 0;
            for (int y = 0; y < a.Height; y++)
            {
                for (int x = 0; x < a.Width; x++)
                {
                    if (a.GetPixel(x, y) != b.GetPixel(x, y)) diff++;
                }
            }

            return diff;
        }

        using SKBitmap unpinnedExpanded = Render(pinned: false, collapsed: false);
        using SKBitmap pinnedExpanded = Render(pinned: true, collapsed: false);
        using SKBitmap unpinnedCollapsed = Render(pinned: false, collapsed: true);
        using SKBitmap pinnedCollapsed = Render(pinned: true, collapsed: true);

        Assert.True(CountDifferentPixels(unpinnedExpanded, pinnedExpanded) > 50);
        Assert.True(CountDifferentPixels(unpinnedCollapsed, pinnedCollapsed) > 15);
    }
}
