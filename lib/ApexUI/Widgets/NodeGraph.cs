namespace ApexUI.Widgets;

public sealed class NodeGraph : Widget, ITouchScrollable, ITouchZoomable
{
    private const float DefaultWidth = 480f;
    private const float DefaultHeight = 280f;
    private const float MinZoomLimit = 0.25f;
    private const float MaxZoomLimit = 2.5f;
    private const float ZoomStep = 1.15f;
    private const float PanDragThreshold = 4f;
    private const float PortHitRadius = 11f;
    private const float TouchPortHitRadius = 18f;
    private const float LinkHitTolerance = 8f;
    private const float NodePadBottom = 8f;
    private const float NodePadTop = 6f;
    private const float HeaderChevronPad = 14f;
    private const float FrameTitleHeight = 22f;
    private const float FrameBorderHit = 5f;
    private const float FrameResizeGrip = 14f;
    private const float FrameMinWidth = 160f;
    private const float FrameMinHeight = 100f;
    private const float FrameAutoPadX = 24f;
    private const float FrameAutoPadTop = 42f;
    private const float FrameAutoPadBottom = 24f;
    private const int BezierHitSamples = 16;
    private const string PinIconSvg = "M12 17v5 M9 3h6l-1 6 3 3H7l3-3z";
    private static readonly string[] SmallCounts = BuildSmallCounts();

    private enum DragMode
    {
        None,
        Pan,
        Nodes,
        FrameResize,
        Wire,
        Marquee,
        Knife,
    }

    private readonly List<GraphNodeView> _nodes = [];
    private readonly List<GraphLinkView> _links = [];
    private readonly List<GraphFrameView> _frames = [];
    private readonly Dictionary<int, int> _nodeIndexById = [];
    private readonly Dictionary<int, int> _frameIndexById = [];
    private readonly HashSet<int> _selectedNodes = [];
    private readonly HashSet<int> _selectedFrames = [];
    private readonly HashSet<int> _marqueeBase = [];
    private readonly HashSet<int> _dragMovingNodeIds = [];
    private readonly HashSet<int> _dragMovingFrameIds = [];
    private readonly List<(int FrameId, List<int> MemberIds)> _dragAutoResizeFrames = [];
    private readonly List<int> _selectedOrder = [];
    private readonly List<(int Id, bool IsFrame, float FromX, float FromY)> _dragInitialPositions = [];
    private readonly List<GraphNodeMove> _dragMoves = [];
    private readonly List<int> _cutLinkIds = [];
    private readonly HashSet<int> _cutLinkSet = [];
    private readonly List<SKPath> _cachedLinkPaths = [];
    private SKPoint[] _gridPoints = [];
    private SKPaint? _gridDotPaint;

    private float _panX;
    private float _panY;
    private float _zoom = 1f;
    private int _linkPathVersion = 1;
    private int _builtLinkPathVersion;
    private float _builtDragDx;
    private float _builtDragDy;
    private bool _builtHadNodeDrag;

    private DragMode _dragMode;
    private float _dragStartScreenX;
    private float _dragStartScreenY;
    private float _dragStartPanX;
    private float _dragStartPanY;
    private float _dragDeltaGraphX;
    private float _dragDeltaGraphY;
    private float _pointerScreenX;
    private float _pointerScreenY;
    private bool _panMoved;
    private bool _rightPanCandidate;
    private bool _spaceDown;
    private bool _spacePanned;
    private bool _swallowingRightUp;
    private SKPath? _unitDiamond;
    private SKPath? _pinIcon;

    private int? _selectedLinkId;
    private int? _hoverNodeId;
    private int? _hoverFrameId;
    private bool _hoverFrameResize;
    private int? _hoverLinkId;
    private int _resizingFrameId;
    private float _resizeStartW;
    private float _resizeStartH;
    private float _resizeCurrentW;
    private float _resizeCurrentH;
    private GraphPortRef? _hoverPort;
    private GraphPortRef? _wireStartPort;
    private GraphPortRef? _wireSnapPort;
    private SKColor _wireDragColor;
    private float _lastHeaderHeight = 26f;
    private float _lastPortRowHeight = 22f;
    private float _lastPortRadius = 5f;

    public NodeGraph()
    {
        Focusable = true;
    }

    public float PanX
    {
        get => _panX;
        set
        {
            if (MathF.Abs(_panX - value) < 1e-4f) return;
            _panX = value;
            ViewChanged?.Invoke();
            Invalidate();
        }
    }

    public float PanY
    {
        get => _panY;
        set
        {
            if (MathF.Abs(_panY - value) < 1e-4f) return;
            _panY = value;
            ViewChanged?.Invoke();
            Invalidate();
        }
    }

    public float Zoom
    {
        get => _zoom;
        set
        {
            float clamped = Math.Clamp(value, MinZoom, MaxZoom);
            if (MathF.Abs(_zoom - clamped) < 1e-4f) return;
            _zoom = clamped;
            ViewChanged?.Invoke();
            Invalidate();
        }
    }

    public float MinZoom { get; set; } = MinZoomLimit;

    public float MaxZoom { get; set; } = MaxZoomLimit;

    public bool SnapToGrid { get; set; }

    public float GridSnapStep { get; set; } = 16f;

    public bool ShowGrid { get; set; } = true;

    public string EmptyText { get; set; } = "No nodes";

    public Func<GraphPortRef, GraphPortRef, bool>? CanConnect { get; set; }

    public Action<DrawContext, GraphNodeView, Rect>? DrawNodeBody { get; set; }

    public IReadOnlyList<GraphNodeView> Nodes => _nodes;

    public IReadOnlyList<GraphLinkView> Links => _links;

    public IReadOnlyList<GraphFrameView> Frames => _frames;

    public IReadOnlyCollection<int> SelectedNodes => _selectedNodes;

    public IReadOnlyCollection<int> SelectedFrames => _selectedFrames;

    public int? SelectedLinkId => _selectedLinkId;

    public event Action? SelectionChanged;

    public event Action? ViewChanged;

    public event Action<IReadOnlyList<GraphNodeMove>>? NodesMoved;

    public event Action<GraphFrameResize>? FrameResized;

    public event Action? GroupInFrameRequested;

    public event Action<GraphLinkRequest>? LinkRequested;

    public event Action<GraphCanvasDrop>? LinkDroppedOnCanvas;

    public event Action<IReadOnlyList<int>>? LinksCutRequested;

    public event Action<int, bool>? NodeCollapseToggled;

    public event Action? DeleteSelectedRequested;

    public event Action? CopyRequested;

    public event Action? PasteRequested;

    public event Action? DuplicateRequested;

    public event Action? MuteToggleRequested;

    public event Action<float, float, float, float>? CanvasContextMenuRequested;

    public event Action<int, float, float>? NodeContextMenuRequested;

    public event Action<float, float, float, float>? QuickAddRequested;

    public void SetGraph(
        IReadOnlyList<GraphNodeView> nodes,
        IReadOnlyList<GraphLinkView> links,
        IReadOnlyList<GraphFrameView>? frames = null)
    {
        _nodes.Clear();
        _nodeIndexById.Clear();
        for (int i = 0; i < nodes.Count; i++)
        {
            GraphNodeView n = nodes[i];
            _nodeIndexById[n.Id] = _nodes.Count;
            _nodes.Add(n);
        }

        _links.Clear();
        for (int i = 0; i < links.Count; i++)
            _links.Add(links[i]);

        _frames.Clear();
        _frameIndexById.Clear();
        if (frames is not null)
        {
            for (int i = 0; i < frames.Count; i++)
            {
                GraphFrameView f = frames[i];
                _frameIndexById[f.Id] = _frames.Count;
                _frames.Add(f);
            }
        }

        PruneSelection();
        InvalidateLinks();
    }

    public bool IsNodeSelected(int nodeId) => _selectedNodes.Contains(nodeId);

    public bool IsFrameSelected(int frameId) => _selectedFrames.Contains(frameId);

    public void SelectNode(int nodeId, bool additive = false)
    {
        if (!_nodeIndexById.ContainsKey(nodeId))
        {
            if (_frameIndexById.ContainsKey(nodeId)) SelectFrame(nodeId, additive);
            return;
        }

        bool changed = false;
        if (!additive)
        {
            if (_selectedNodes.Count != 1 || !_selectedNodes.Contains(nodeId) || _selectedFrames.Count > 0 || _selectedLinkId is not null)
            {
                _selectedNodes.Clear();
                _selectedFrames.Clear();
                _selectedNodes.Add(nodeId);
                _selectedLinkId = null;
                changed = true;
            }
        }
        else if (_selectedNodes.Add(nodeId))
        {
            _selectedLinkId = null;
            changed = true;
        }

        if (changed)
        {
            SelectionChanged?.Invoke();
            Invalidate();
        }
    }

    public void SelectFrame(int frameId, bool additive = false)
    {
        if (!_frameIndexById.ContainsKey(frameId)) return;
        bool changed = false;
        if (!additive)
        {
            if (_selectedFrames.Count != 1 || !_selectedFrames.Contains(frameId) || _selectedNodes.Count > 0 || _selectedLinkId is not null)
            {
                _selectedNodes.Clear();
                _selectedFrames.Clear();
                _selectedFrames.Add(frameId);
                _selectedLinkId = null;
                changed = true;
            }
        }
        else if (_selectedFrames.Add(frameId))
        {
            _selectedLinkId = null;
            changed = true;
        }

        if (changed)
        {
            SelectionChanged?.Invoke();
            Invalidate();
        }
    }

    public void SelectNodes(IEnumerable<int> nodeIds)
    {
        _selectedOrder.Clear();
        foreach (int id in nodeIds)
        {
            if (_nodeIndexById.ContainsKey(id)) _selectedOrder.Add(id);
        }

        bool changed = _selectedLinkId is not null || _selectedFrames.Count > 0 || _selectedNodes.Count != _selectedOrder.Count;
        if (!changed)
        {
            for (int i = 0; i < _selectedOrder.Count; i++)
            {
                if (!_selectedNodes.Contains(_selectedOrder[i]))
                {
                    changed = true;
                    break;
                }
            }
        }

        if (!changed) return;
        _selectedNodes.Clear();
        _selectedFrames.Clear();
        for (int i = 0; i < _selectedOrder.Count; i++) _selectedNodes.Add(_selectedOrder[i]);
        _selectedLinkId = null;
        SelectionChanged?.Invoke();
        Invalidate();
    }

    public void ClearSelection()
    {
        if (_selectedNodes.Count == 0 && _selectedFrames.Count == 0 && _selectedLinkId is null) return;
        _selectedNodes.Clear();
        _selectedFrames.Clear();
        _selectedLinkId = null;
        SelectionChanged?.Invoke();
        Invalidate();
    }

    public (float ScreenX, float ScreenY) GraphToScreen(float graphX, float graphY)
    {
        Rect b = LayoutBounds;
        return (b.X + _panX + graphX * _zoom, b.Y + _panY + graphY * _zoom);
    }

    public (float GraphX, float GraphY) ScreenToGraph(float screenX, float screenY)
    {
        Rect b = LayoutBounds;
        float invZoom = 1f / MathF.Max(_zoom, 1e-4f);
        return ((screenX - b.X - _panX) * invZoom, (screenY - b.Y - _panY) * invZoom);
    }

    public void ResetView()
    {
        _panX = 0f;
        _panY = 0f;
        _zoom = 1f;
        ViewChanged?.Invoke();
        Invalidate();
    }

    public void FitAll(float padding = 36f)
    {
        if (_nodes.Count == 0 && _frames.Count == 0)
        {
            ResetView();
            return;
        }

        float minX = float.PositiveInfinity;
        float minY = float.PositiveInfinity;
        float maxX = float.NegativeInfinity;
        float maxY = float.NegativeInfinity;

        for (int i = 0; i < _nodes.Count; i++)
        {
            Rect r = NodeRect(_nodes[i]);
            if (r.X < minX) minX = r.X;
            if (r.Y < minY) minY = r.Y;
            if (r.Right > maxX) maxX = r.Right;
            if (r.Bottom > maxY) maxY = r.Bottom;
        }

        for (int i = 0; i < _frames.Count; i++)
        {
            GraphFrameView f = _frames[i];
            if (f.X < minX) minX = f.X;
            if (f.Y < minY) minY = f.Y;
            if (f.X + f.Width > maxX) maxX = f.X + f.Width;
            if (f.Y + f.Height > maxY) maxY = f.Y + f.Height;
        }

        FrameBounds(minX, minY, maxX, maxY, padding);
    }

    public void FrameNodes(IReadOnlyCollection<int> nodeIds, float padding = 36f)
    {
        float minX = float.PositiveInfinity;
        float minY = float.PositiveInfinity;
        float maxX = float.NegativeInfinity;
        float maxY = float.NegativeInfinity;
        bool any = false;

        foreach (int id in nodeIds)
        {
            if (!_nodeIndexById.TryGetValue(id, out int idx)) continue;
            Rect r = NodeRect(_nodes[idx]);
            if (r.X < minX) minX = r.X;
            if (r.Y < minY) minY = r.Y;
            if (r.Right > maxX) maxX = r.Right;
            if (r.Bottom > maxY) maxY = r.Bottom;
            any = true;
        }

        if (!any)
        {
            FitAll(padding);
            return;
        }

        FrameBounds(minX, minY, maxX, maxY, padding);
    }

    public bool TryGetPortScreenPosition(GraphPortRef port, out float screenX, out float screenY)
    {
        if (!TryGetPortGraphPosition(port, out float gx, out float gy))
        {
            screenX = 0f;
            screenY = 0f;
            return false;
        }

        (screenX, screenY) = GraphToScreen(gx, gy);
        return true;
    }

    public Rect GetNodeScreenRect(int nodeId)
    {
        if (!_nodeIndexById.TryGetValue(nodeId, out int idx)) return default;
        Rect gr = NodeRect(_nodes[idx]);
        (float sx, float sy) = GraphToScreen(gr.X, gr.Y);
        return new Rect(sx, sy, gr.Width * _zoom, gr.Height * _zoom);
    }

    protected override Size MeasureCore(Size available)
    {
        float w = float.IsFinite(available.Width) ? available.Width : DefaultWidth;
        float h = float.IsFinite(available.Height) ? available.Height : DefaultHeight;
        return new Size(MathF.Max(160f, w), MathF.Max(120f, h));
    }

    protected override void OnDetached()
    {
        DisposeCachedPaths();
        _unitDiamond?.Dispose();
        _unitDiamond = null;
        _pinIcon?.Dispose();
        _pinIcon = null;
        _gridDotPaint?.Dispose();
        _gridDotPaint = null;
        base.OnDetached();
    }

    // ── Drawing ───────────────────────────────────────────────────────────────

    protected override void DrawCore(DrawContext ctx)
    {
        Theme theme = ctx.Theme;
        Rect bounds = LayoutBounds;
        _lastHeaderHeight = theme.NodeHeaderHeight;
        _lastPortRowHeight = theme.NodePortRowHeight;
        _lastPortRadius = theme.NodePortRadius;

        ctx.FillRoundRect(bounds, theme.CornerRadiusSmall, theme.Background);

        using (ctx.PushClip(bounds, theme.CornerRadiusSmall))
        {
            if (ShowGrid) DrawGrid(ctx, theme, bounds);

            if (_nodes.Count == 0 && _frames.Count == 0)
            {
                if (!string.IsNullOrEmpty(EmptyText))
                    ctx.DrawText(EmptyText, bounds, theme.OnSurfaceMuted, theme.FontSizeBody, align: SKTextAlign.Center);
            }
            else
            {
                (float visMinX, float visMinY) = ScreenToGraph(bounds.X - 32f, bounds.Y - 32f);
                (float visMaxX, float visMaxY) = ScreenToGraph(bounds.Right + 32f, bounds.Bottom + 32f);
                var visibleGraph = new Rect(visMinX, visMinY, visMaxX - visMinX, visMaxY - visMinY);

                ctx.Canvas.Save();
                ctx.Canvas.Translate(bounds.X + _panX, bounds.Y + _panY);
                ctx.Canvas.Scale(_zoom);

                DrawFrames(ctx, theme, visibleGraph);
                DrawLinks(ctx, theme, visibleGraph);
                DrawActiveWire(ctx, theme);
                DrawNodes(ctx, theme, visibleGraph);

                ctx.Canvas.Restore();
            }

            if (_dragMode == DragMode.Marquee)
            {
                Rect m = MarqueeRect();
                ctx.FillRect(m, theme.Primary.WithAlpha(36));
                ctx.StrokeRoundRect(m, 0f, theme.Primary, 1f);
            }
            else if (_dragMode == DragMode.Knife)
            {
                DrawKnifeLine(ctx, theme);
            }
        }

        SKColor borderColor = IsFocused ? theme.FocusRing : theme.Border;
        ctx.StrokeRoundRect(bounds, theme.CornerRadiusSmall, borderColor, IsFocused ? 1.5f : 1f);
    }

    private void DrawGrid(DrawContext ctx, Theme theme, Rect bounds)
    {
        float spacing = MathF.Max(8f, theme.NodeGridSpacing);
        float screenStep = spacing * _zoom;
        while (screenStep < 14f)
        {
            spacing *= 2f;
            screenStep = spacing * _zoom;
        }

        (float minGx, float minGy) = ScreenToGraph(bounds.X, bounds.Y);
        (float maxGx, float maxGy) = ScreenToGraph(bounds.Right, bounds.Bottom);

        float startX = MathF.Floor(minGx / spacing) * spacing;
        float startY = MathF.Floor(minGy / spacing) * spacing;
        int cols = Math.Max(0, (int)MathF.Floor((maxGx - startX) / spacing) + 2);
        int rows = Math.Max(0, (int)MathF.Floor((maxGy - startY) / spacing) + 2);
        int maxPoints = cols * rows;
        if (maxPoints <= 0) return;

        int count = 0;
        for (float gy = startY; gy <= maxGy + spacing * 0.5f; gy += spacing)
        {
            float sy = bounds.Y + _panY + gy * _zoom;
            if (sy < bounds.Y - 2f || sy > bounds.Bottom + 2f) continue;

            for (float gx = startX; gx <= maxGx + spacing * 0.5f; gx += spacing)
            {
                float sx = bounds.X + _panX + gx * _zoom;
                if (sx < bounds.X - 2f || sx > bounds.Right + 2f) continue;
                count++;
            }
        }

        if (count == 0) return;
        if (_gridPoints.Length != count) _gridPoints = new SKPoint[count];

        int idx = 0;
        for (float gy = startY; gy <= maxGy + spacing * 0.5f; gy += spacing)
        {
            float sy = bounds.Y + _panY + gy * _zoom;
            if (sy < bounds.Y - 2f || sy > bounds.Bottom + 2f) continue;

            for (float gx = startX; gx <= maxGx + spacing * 0.5f; gx += spacing)
            {
                float sx = bounds.X + _panX + gx * _zoom;
                if (sx < bounds.X - 2f || sx > bounds.Right + 2f) continue;
                _gridPoints[idx++] = new SKPoint(sx, sy);
            }
        }

        float dotDiameter = Math.Clamp(2.2f * MathF.Sqrt(_zoom), 1.5f, 3.5f);
        _gridDotPaint ??= new SKPaint { IsAntialias = true, StrokeCap = SKStrokeCap.Round };
        _gridDotPaint.Color = theme.NodeGridDot;
        _gridDotPaint.StrokeWidth = dotDiameter;
        ctx.Canvas.DrawPoints(SKPointMode.Points, _gridPoints, _gridDotPaint);
    }

    private void DrawFrames(DrawContext ctx, Theme theme, Rect visibleGraph)
    {
        for (int i = 0; i < _frames.Count; i++)
        {
            GraphFrameView frame = _frames[i];
            Rect r = EffectiveFrameRect(frame);
            if (!RectsOverlap(r, visibleGraph)) continue;

            bool selected = _selectedFrames.Contains(frame.Id);
            bool hovered = _hoverFrameId == frame.Id;
            SKColor accent = frame.Color == SKColor.Empty ? theme.Border : frame.Color;

            ctx.FillRoundRect(r, theme.CornerRadiusControl, accent.WithAlpha(selected ? (byte)36 : (byte)22));

            var headerRect = new Rect(r.X, r.Y, r.Width, MathF.Min(FrameTitleHeight, r.Height));
            using (ctx.PushClip(r, theme.CornerRadiusControl))
            {
                ctx.FillRect(headerRect, accent.WithAlpha(selected ? (byte)76 : hovered ? (byte)56 : (byte)42));
                ctx.DrawLine(r.X, headerRect.Bottom, r.Right, headerRect.Bottom, accent.WithAlpha(90), 1f, SKStrokeCap.Butt);
            }

            if (!string.IsNullOrEmpty(frame.Title))
            {
                var titleRect = new Rect(r.X + 10f, r.Y + 1f, MathF.Max(0f, r.Width - 20f), FrameTitleHeight - 2f);
                using (ctx.PushClip(titleRect))
                {
                    ctx.DrawText(frame.Title, titleRect, selected ? theme.OnSurface : accent.WithAlpha(235), theme.FontSizeSmall, bold: true);
                }
            }

            SKColor border = selected ? theme.Primary : hovered ? accent.WithAlpha(210) : accent.WithAlpha(120);
            ctx.StrokeRoundRect(r, theme.CornerRadiusControl, border, selected ? 2f : 1f);

            // Bottom-right resize grip indicator when hovered or selected.
            if (selected || hovered)
            {
                SKColor gripColor = (hovered && _hoverFrameResize) || (_dragMode == DragMode.FrameResize && _resizingFrameId == frame.Id)
                    ? theme.Primary
                    : accent.WithAlpha(185);
                ctx.DrawLine(r.Right - 11f, r.Bottom - 3f, r.Right - 3f, r.Bottom - 11f, gripColor, 1.4f);
                ctx.DrawLine(r.Right - 6f, r.Bottom - 3f, r.Right - 3f, r.Bottom - 6f, gripColor, 1.4f);
            }
        }
    }

    private void DrawLinks(DrawContext ctx, Theme theme, Rect visibleGraph)
    {
        EnsureLinkPaths();
        float baseWidth = theme.NodeWireThickness;

        for (int i = 0; i < _links.Count && i < _cachedLinkPaths.Count; i++)
        {
            GraphLinkView link = _links[i];
            SKPath path = _cachedLinkPaths[i];
            if (path.IsEmpty) continue;

            SKRect pb = path.TightBounds;
            var linkRect = new Rect(pb.Left - 8f, pb.Top - 8f, pb.Width + 16f, pb.Height + 16f);
            if (!RectsOverlap(linkRect, visibleGraph)) continue;

            bool cut = _dragMode == DragMode.Knife && _cutLinkSet.Contains(link.Id);
            bool selected = _selectedLinkId == link.Id;
            bool hovered = _hoverLinkId == link.Id;

            SKColor color = ResolveLinkColor(link, theme);
            if (cut) color = theme.Danger;
            else if (selected) color = theme.Primary;
            else if (hovered) color = Lighten(color, 1.25f);

            float width = cut || selected ? baseWidth + 1.25f : hovered ? baseWidth + 0.6f : baseWidth;

            if (selected)
                ctx.StrokePath(path, theme.Primary.WithAlpha(80), width + 4f, SKStrokeCap.Round);

            ctx.StrokePath(path, color, width, SKStrokeCap.Round);
        }
    }

    private void DrawActiveWire(DrawContext ctx, Theme theme)
    {
        if (_dragMode != DragMode.Wire || _wireStartPort is not { } startPort) return;
        if (!TryGetPortGraphPosition(startPort, out float ax, out float ay)) return;

        float bx;
        float by;
        if (_wireSnapPort is { } snap && TryGetPortGraphPosition(snap, out float sx, out float sy))
        {
            bx = sx;
            by = sy;
        }
        else
        {
            (bx, by) = ScreenToGraph(_pointerScreenX, _pointerScreenY);
        }

        float x0 = startPort.Direction == GraphPortDirection.Output ? ax : bx;
        float y0 = startPort.Direction == GraphPortDirection.Output ? ay : by;
        float x1 = startPort.Direction == GraphPortDirection.Output ? bx : ax;
        float y1 = startPort.Direction == GraphPortDirection.Output ? by : ay;

        SKPathBuilder builder = ctx.EmptyPathBuilder();
        AppendWireCubic(builder, x0, y0, x1, y1);
        using SKPath preview = builder.Detach();

        SKColor col = _wireDragColor == SKColor.Empty ? theme.Primary : _wireDragColor;
        if (_wireSnapPort is not null)
            ctx.StrokePath(preview, col.WithAlpha(85), theme.NodeWireThickness + 4f, SKStrokeCap.Round);
        ctx.StrokePath(preview, col, theme.NodeWireThickness + 0.5f, SKStrokeCap.Round);
    }

    private void DrawNodes(DrawContext ctx, Theme theme, Rect visibleGraph)
    {
        // Draw unselected nodes first, then selected nodes on top.
        for (int pass = 0; pass < 2; pass++)
        {
            bool drawSelected = pass == 1;
            for (int i = 0; i < _nodes.Count; i++)
            {
                GraphNodeView node = _nodes[i];
                bool selected = _selectedNodes.Contains(node.Id);
                if (selected != drawSelected) continue;

                Rect rect = EffectiveNodeRect(node);
                if (!RectsOverlap(rect, visibleGraph)) continue;

                DrawNode(ctx, theme, node, rect, selected);
            }
        }
    }

    private void DrawNode(DrawContext ctx, Theme theme, GraphNodeView node, Rect rect, bool selected)
    {
        float radius = theme.CornerRadiusControl;
        float headerH = theme.NodeHeaderHeight;
        bool hovered = _hoverNodeId == node.Id;

        // Soft elevation shadow.
        ctx.DrawShadow(new Rect(rect.X, rect.Y + 3f, rect.Width, rect.Height), radius, 6f, theme.Shadow.WithAlpha(90));

        // Card body.
        SKColor bg = node.IsMuted ? theme.Surface.WithAlpha(165) : theme.Surface;
        ctx.FillRoundRect(rect, radius, bg);

        // Header fill clipped to card rounded rect.
        var headerRect = new Rect(rect.X, rect.Y, rect.Width, headerH);
        using (ctx.PushClip(rect, radius))
        {
            SKColor headerFill = node.HeaderColor == SKColor.Empty ? theme.SurfaceHover : node.HeaderColor;
            if (node.IsMuted) headerFill = headerFill.WithAlpha(135);
            ctx.FillRect(headerRect, headerFill);
            ctx.DrawLine(rect.X, rect.Y + headerH, rect.Right, rect.Y + headerH, theme.BorderSubtle, 1f, SKStrokeCap.Butt);
        }

        // Collapse chevron & title.
        SKColor headerTextColor = node.HeaderColor == SKColor.Empty
            ? theme.OnSurface
            : PickContrastColor(node.HeaderColor, theme);
        if (node.IsMuted) headerTextColor = headerTextColor.WithAlpha(160);

        float chevX = rect.X + HeaderChevronPad * 0.75f;
        float chevY = rect.Y + headerH * 0.5f;
        ctx.DrawChevron(chevX, chevY, 3.5f, pointUp: node.IsCollapsed, headerTextColor.WithAlpha(200), 1.4f);

        int pinnedCount = CountPinnedPorts(node);
        bool hasPinBadge = node.IsPinned || pinnedCount > 0;
        float rightReserve = 8f;
        if (hasPinBadge)
        {
            float badgeW = DrawHeaderPinBadge(ctx, theme, node, rect, headerH, headerTextColor, pinnedCount);
            rightReserve = badgeW + 10f;
        }

        var titleRect = new Rect(rect.X + HeaderChevronPad + 6f, rect.Y, MathF.Max(0f, rect.Width - HeaderChevronPad - 6f - rightReserve), headerH);
        using (ctx.PushClip(titleRect))
        {
            ctx.DrawText(node.Title, titleRect, headerTextColor, theme.FontSizeSmall, bold: true);
        }

        if (!node.IsCollapsed)
        {
            DrawNodePorts(ctx, theme, node, rect);

            if (node.BodyHeight > 0f && DrawNodeBody is not null)
            {
                float bodyY = rect.Y + headerH + NodePadTop + PortRowsCount(node) * theme.NodePortRowHeight + 4f;
                var bodyRect = new Rect(rect.X + 8f, bodyY, MathF.Max(0f, rect.Width - 16f), node.BodyHeight);
                using (ctx.PushClip(bodyRect))
                {
                    DrawNodeBody(ctx, node, bodyRect);
                }
            }
        }
        else
        {
            // Collapsed nodes keep sockets docked along the header sides so wires remain anchored cleanly.
            DrawCollapsedPortStubs(ctx, theme, node, rect);
        }

        // Outer border (error > selected > hovered > default).
        SKColor border = node.HasError
            ? theme.Danger
            : selected
                ? theme.Primary
                : hovered
                    ? theme.OnSurfaceMuted
                    : theme.Border;
        float borderWidth = node.HasError || selected ? 2f : 1f;
        ctx.StrokeRoundRect(rect, radius, border, borderWidth);
    }

    private void DrawNodePorts(DrawContext ctx, Theme theme, GraphNodeView node, Rect rect)
    {
        float rowH = theme.NodePortRowHeight;
        float r = theme.NodePortRadius;
        float baseY = rect.Y + theme.NodeHeaderHeight + NodePadTop;
        float halfW = rect.Width * 0.5f;

        for (int i = 0; i < node.Inputs.Count; i++)
        {
            GraphPortView p = node.Inputs[i];
            float cy = baseY + i * rowH + rowH * 0.5f;
            var pref = new GraphPortRef(node.Id, p.Name, GraphPortDirection.Input);
            DrawPortSocket(ctx, theme, rect.X, cy, r, p, pref, showPinRing: true);
            DrawPortLabel(ctx, theme, node, rect, p, isInput: true, hasOpposite: i < node.Outputs.Count, cy, rowH, r, halfW);
        }

        for (int i = 0; i < node.Outputs.Count; i++)
        {
            GraphPortView p = node.Outputs[i];
            float cy = baseY + i * rowH + rowH * 0.5f;
            var pref = new GraphPortRef(node.Id, p.Name, GraphPortDirection.Output);
            DrawPortSocket(ctx, theme, rect.Right, cy, r, p, pref, showPinRing: true);
            DrawPortLabel(ctx, theme, node, rect, p, isInput: false, hasOpposite: i < node.Inputs.Count, cy, rowH, r, halfW);
        }
    }

    private void DrawPortLabel(
        DrawContext ctx,
        Theme theme,
        GraphNodeView node,
        Rect rect,
        GraphPortView port,
        bool isInput,
        bool hasOpposite,
        float cy,
        float rowH,
        float r,
        float halfW)
    {
        SKColor textColor = node.IsMuted ? theme.OnSurfaceMuted : theme.OnSurface;
        SKTextAlign align = isInput ? SKTextAlign.Left : SKTextAlign.Right;

        if (!port.IsPinned)
        {
            Rect labelRect = isInput
                ? new Rect(rect.X + r + 7f, cy - rowH * 0.5f, MathF.Max(0f, halfW - r - 6f), rowH)
                : new Rect(rect.X + halfW, cy - rowH * 0.5f, MathF.Max(0f, halfW - r - 7f), rowH);
            using (ctx.PushClip(labelRect))
                ctx.DrawText(port.Label, labelRect, textColor, theme.FontSizeSmall, align: align);
            return;
        }

        const float pinSize = 10f;
        const float pinGap = 4f;
        float availW = hasOpposite
            ? MathF.Max(0f, halfW - r - (isInput ? 6f : 7f))
            : MathF.Max(0f, rect.Width - r - 15f);
        float maxTextW = MathF.Max(0f, availW - pinSize - pinGap - 5f);
        float textW = MathF.Min(ctx.MeasureText(port.Label, theme.FontSizeSmall), maxTextW);
        float pillH = MathF.Max(0f, rowH - 4f);
        float pillW = MathF.Min(availW + 3.5f, 3.5f + textW + pinGap + pinSize + 4.5f);
        SKColor pillBg = theme.Primary.WithAlpha(node.IsMuted ? (byte)20 : (byte)34);
        SKColor pinCol = node.IsMuted ? theme.Primary.WithAlpha(140) : theme.Primary;

        float pillX = isInput ? rect.X + r + 3.5f : rect.Right - r - 3.5f - pillW;
        ctx.FillRoundRect(new Rect(pillX, cy - pillH * 0.5f, MathF.Max(0f, pillW), pillH), 4f, pillBg);

        float textLeft = isInput ? rect.X + r + 7f : rect.Right - r - 7f - maxTextW;
        var pinnedLabelRect = new Rect(textLeft, cy - rowH * 0.5f, maxTextW, rowH);
        using (ctx.PushClip(pinnedLabelRect))
            ctx.DrawText(port.Label, pinnedLabelRect, textColor, theme.FontSizeSmall, align: align);

        float pinX = isInput ? rect.X + r + 7f + textW + pinGap : rect.Right - r - 7f - textW - pinGap - pinSize;
        DrawPinIcon(ctx, pinX, cy - pinSize * 0.5f, pinSize, pinCol, 2.2f);
    }

    private void DrawCollapsedPortStubs(DrawContext ctx, Theme theme, GraphNodeView node, Rect rect)
    {
        float r = theme.NodePortRadius * 0.85f;
        float cy = rect.Y + theme.NodeHeaderHeight * 0.5f;
        if (node.Inputs.Count > 0)
        {
            GraphPortView first = node.Inputs[0];
            DrawPortSocket(ctx, theme, rect.X, cy, r, first, new GraphPortRef(node.Id, first.Name, GraphPortDirection.Input), showPinRing: false);
        }

        if (node.Outputs.Count > 0)
        {
            GraphPortView first = node.Outputs[0];
            DrawPortSocket(ctx, theme, rect.Right, cy, r, first, new GraphPortRef(node.Id, first.Name, GraphPortDirection.Output), showPinRing: false);
        }
    }

    private void DrawPortSocket(
        DrawContext ctx,
        Theme theme,
        float cx,
        float cy,
        float radius,
        GraphPortView port,
        GraphPortRef portRef,
        bool showPinRing)
    {
        bool hovered = _hoverPort == portRef || _wireSnapPort == portRef;
        bool draggingWire = _dragMode == DragMode.Wire && _wireStartPort is not null;
        bool compatible = !draggingWire || _wireStartPort == portRef || IsConnectionAllowed(_wireStartPort!.Value, portRef);

        float drawR = hovered ? radius + 1.5f : radius;
        if (draggingWire && compatible && _wireStartPort != portRef) drawR += 0.75f;

        SKColor fill = port.Color == SKColor.Empty ? theme.Primary : port.Color;
        if (!compatible) fill = fill.WithAlpha(65);
        SKColor stroke = hovered ? theme.OnPrimary : theme.Background;

        if (port.Shape == GraphPortShape.Square)
        {
            var sq = new Rect(cx - drawR, cy - drawR, drawR * 2f, drawR * 2f);
            ctx.FillRoundRect(sq, 2f, fill);
            ctx.StrokeRoundRect(sq, 2f, stroke, 1.4f);
        }
        else if (port.Shape == GraphPortShape.Diamond)
        {
            DrawDiamond(ctx, cx, cy, drawR * 1.15f, fill, stroke, 1.4f);
        }
        else
        {
            ctx.FillCircle(cx, cy, drawR, fill);
            ctx.StrokeCircle(cx, cy, drawR, stroke, 1.4f);
        }

        if (showPinRing && port.IsPinned)
        {
            SKColor pinRing = compatible ? theme.Primary.WithAlpha(210) : theme.Primary.WithAlpha(75);
            float ringR = drawR + 2.2f;
            if (port.Shape == GraphPortShape.Square)
            {
                var ringSq = new Rect(cx - ringR, cy - ringR, ringR * 2f, ringR * 2f);
                ctx.StrokeRoundRect(ringSq, 3f, pinRing, 1.3f);
            }
            else if (port.Shape == GraphPortShape.Diamond)
            {
                DrawDiamond(ctx, cx, cy, ringR * 1.15f, SKColor.Empty, pinRing, 1.3f);
            }
            else
            {
                ctx.StrokeCircle(cx, cy, ringR, pinRing, 1.3f);
            }
        }
    }

    private void DrawDiamond(DrawContext ctx, float cx, float cy, float scale, SKColor fill, SKColor stroke, float strokeWidth)
    {
        _unitDiamond ??= CreateUnitDiamond();
        var m = new SKMatrix(scale, 0f, cx, 0f, scale, cy, 0f, 0f, 1f);
        ctx.Canvas.Save();
        ctx.Canvas.Concat(in m);
        if (fill != SKColor.Empty) ctx.FillPath(_unitDiamond, fill);
        ctx.StrokePath(_unitDiamond, stroke, strokeWidth / scale);
        ctx.Canvas.Restore();
    }

    private float DrawHeaderPinBadge(
        DrawContext ctx,
        Theme theme,
        GraphNodeView node,
        Rect rect,
        float headerH,
        SKColor headerTextColor,
        int pinnedCount)
    {
        float badgeH = MathF.Min(headerH - 8f, 16f);
        const float iconSize = 10.5f;
        string? countLabel = pinnedCount > 1 ? FormatCount(pinnedCount) : null;
        float countFontSize = MathF.Max(9f, theme.FontSizeSmall - 2f);
        float countW = countLabel is not null ? ctx.MeasureText(countLabel, countFontSize, bold: true) : 0f;
        float badgeW = countLabel is not null ? 4f + iconSize + 2.5f + countW + 5f : 18f;
        var badgeRect = new Rect(rect.Right - 6f - badgeW, rect.Y + (headerH - badgeH) * 0.5f, badgeW, badgeH);

        SKColor badgeBg;
        SKColor badgeFg;
        if (node.HeaderColor == SKColor.Empty)
        {
            badgeBg = theme.Primary.WithAlpha(node.IsMuted ? (byte)22 : (byte)36);
            badgeFg = node.IsMuted ? theme.Primary.WithAlpha(150) : theme.Primary;
        }
        else
        {
            badgeBg = headerTextColor.Red > 128
                ? new SKColor(0, 0, 0, node.IsMuted ? (byte)38 : (byte)64)
                : new SKColor(0, 0, 0, node.IsMuted ? (byte)18 : (byte)28);
            badgeFg = headerTextColor;
        }

        ctx.FillRoundRect(badgeRect, badgeH * 0.5f, badgeBg);
        if (countLabel is not null)
        {
            DrawPinIcon(ctx, badgeRect.X + 4f, badgeRect.CenterY - iconSize * 0.5f, iconSize, badgeFg, 2.2f);
            var countRect = new Rect(badgeRect.X + 4f + iconSize + 2.5f, badgeRect.Y, countW + 1f, badgeRect.Height);
            ctx.DrawText(countLabel, countRect, badgeFg, countFontSize, bold: true);
        }
        else
        {
            DrawPinIcon(ctx, badgeRect.CenterX - iconSize * 0.5f, badgeRect.CenterY - iconSize * 0.5f, iconSize, badgeFg, 2.2f);
        }

        return badgeW;
    }

    private void DrawPinIcon(DrawContext ctx, float x, float y, float size, SKColor color, float strokeWidth)
    {
        _pinIcon ??= SKPath.ParseSvgPathData(PinIconSvg);
        if (_pinIcon is null) return;
        ctx.Canvas.Save();
        ctx.Canvas.Translate(x, y);
        ctx.Canvas.Scale(size / 24f);
        ctx.StrokePath(_pinIcon, color, strokeWidth, SKStrokeCap.Round, SKStrokeJoin.Round);
        ctx.Canvas.Restore();
    }

    private static int CountPinnedPorts(GraphNodeView node)
    {
        int count = 0;
        for (int i = 0; i < node.Inputs.Count; i++)
        {
            if (node.Inputs[i].IsPinned) count++;
        }

        for (int i = 0; i < node.Outputs.Count; i++)
        {
            if (node.Outputs[i].IsPinned) count++;
        }

        return count;
    }

    private static string FormatCount(int count) =>
        (uint)count < (uint)SmallCounts.Length
            ? SmallCounts[count]
            : count.ToString(System.Globalization.CultureInfo.InvariantCulture);

    private static string[] BuildSmallCounts()
    {
        var arr = new string[65];
        for (int i = 0; i < arr.Length; i++)
            arr[i] = i.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return arr;
    }

    private void DrawKnifeLine(DrawContext ctx, Theme theme)
    {
        SKPathBuilder b = ctx.EmptyPathBuilder();
        b.MoveTo(_dragStartScreenX, _dragStartScreenY);
        b.LineTo(_pointerScreenX, _pointerScreenY);
        using SKPath knife = b.Detach();
        ctx.StrokeDashedPath(knife, theme.Danger, 2f, 6f, 4f);
    }

    // ── Input ─────────────────────────────────────────────────────────────────

    // Elsewhere a finger pans; the box selection is left to the mouse.
    protected internal override Axes TouchDragAt(float x, float y)
    {
        (float gx, float gy) = ScreenToGraph(x, y);
        bool drags = HitTestPort(gx, gy, out _, out _)
                     || HitTestNode(gx, gy, out _, out _, out _)
                     || (!HitTestLink(gx, gy, out _) && HitTestFrame(gx, gy, out _, out _));
        return drags ? Axes.Both : Axes.None;
    }

    bool ITouchScrollable.CanScroll(Axes axis) => true;

    bool ITouchScrollable.ScrollByTouch(float dx, float dy)
    {
        _panX += dx;
        _panY += dy;
        ViewChanged?.Invoke();
        Invalidate();
        return true;
    }

    void ITouchZoomable.ZoomByTouch(float x, float y, float factor, float dx, float dy)
    {
        ((ITouchScrollable)this).ScrollByTouch(dx, dy);
        ZoomAt(x, y, factor);
    }

    protected override void OnPointerCaptureLost()
    {
        if (_dragMode != DragMode.None) CancelActiveDrag();
    }

    protected override void OnPointerPressed(PointerEventArgs e)
    {
        Focus();
        _pointerScreenX = e.X;
        _pointerScreenY = e.Y;

        // Right-click cancels any active left-button drag immediately.
        if (e.Button == PointerButton.Right && _dragMode != DragMode.None)
        {
            CancelActiveDrag();
            // A held finger has already pressed the canvas when its right click comes: that one opens the menu.
            if (e.Kind != PointerKind.Touch)
            {
                _swallowingRightUp = true;
                e.Handled = true;
                return;
            }
        }

        // Middle-drag or Space+LeftDrag pans immediately.
        if (e.Button == PointerButton.Middle || (e.Button == PointerButton.Left && _spaceDown))
        {
            if (_spaceDown) _spacePanned = true;
            BeginPan(e.X, e.Y, isRightCandidate: false);
            e.Handled = true;
            return;
        }

        // Right-drag pans; plain right-click opens context menu on release.
        if (e.Button == PointerButton.Right)
        {
            if (e.Ctrl)
            {
                BeginKnife(e.X, e.Y);
            }
            else
            {
                BeginPan(e.X, e.Y, isRightCandidate: true);
            }

            e.Handled = true;
            return;
        }

        if (e.Button != PointerButton.Left) return;

        // Alt+LeftDrag activates wire-cutting knife.
        if (e.Alt)
        {
            BeginKnife(e.X, e.Y);
            e.Handled = true;
            return;
        }

        (float gx, float gy) = ScreenToGraph(e.X, e.Y);

        // 1. Port sockets have highest hit priority.
        if (HitTestPort(gx, gy, out GraphPortRef hitPort, out SKColor portColor))
        {
            _dragMode = DragMode.Wire;
            _wireStartPort = hitPort;
            _wireSnapPort = null;
            _wireDragColor = portColor;
            CapturePointer();
            Invalidate();
            e.Handled = true;
            return;
        }

        // 2. Node hit test (topmost selected node first, then reverse list order).
        if (HitTestNode(gx, gy, out GraphNodeView? hitNode, out bool onHeader, out bool onChevron))
        {
            if (onChevron || (onHeader && e.ClickCount >= 2))
            {
                bool nextCollapsed = !hitNode!.IsCollapsed;
                hitNode.IsCollapsed = nextCollapsed;
                NodeCollapseToggled?.Invoke(hitNode.Id, nextCollapsed);
                InvalidateLinks();
                e.Handled = true;
                return;
            }

            int id = hitNode!.Id;
            if (e.Ctrl)
            {
                if (!_selectedNodes.Add(id)) _selectedNodes.Remove(id);
                _selectedLinkId = null;
                SelectionChanged?.Invoke();
                Invalidate();
                e.Handled = true;
                return;
            }

            if (e.Shift)
            {
                _selectedNodes.Add(id);
                _selectedLinkId = null;
                SelectionChanged?.Invoke();
                Invalidate();
            }
            else if (!_selectedNodes.Contains(id) || _selectedFrames.Count > 0)
            {
                _selectedNodes.Clear();
                _selectedFrames.Clear();
                _selectedNodes.Add(id);
                _selectedLinkId = null;
                SelectionChanged?.Invoke();
                Invalidate();
            }

            BeginNodeDrag(e.X, e.Y, moveFrameChildren: false);
            e.Handled = true;
            return;
        }

        // 3. Wire hit test.
        if (HitTestLink(gx, gy, out int hitLinkId))
        {
            if (_selectedLinkId != hitLinkId || _selectedNodes.Count > 0 || _selectedFrames.Count > 0)
            {
                _selectedNodes.Clear();
                _selectedFrames.Clear();
                _selectedLinkId = hitLinkId;
                SelectionChanged?.Invoke();
                Invalidate();
            }

            e.Handled = true;
            return;
        }

        // 4. Frame group header / border / resize grip hit test.
        if (HitTestFrame(gx, gy, out GraphFrameView? hitFrame, out bool onResizeGrip))
        {
            int fid = hitFrame!.Id;
            if (onResizeGrip)
            {
                if (!_selectedFrames.Contains(fid) || _selectedNodes.Count > 0)
                {
                    _selectedNodes.Clear();
                    _selectedFrames.Clear();
                    _selectedFrames.Add(fid);
                    _selectedLinkId = null;
                    SelectionChanged?.Invoke();
                }

                BeginFrameResize(hitFrame, e.X, e.Y);
                e.Handled = true;
                return;
            }

            if (e.Ctrl)
            {
                if (!_selectedFrames.Add(fid)) _selectedFrames.Remove(fid);
                _selectedLinkId = null;
                SelectionChanged?.Invoke();
                Invalidate();
                e.Handled = true;
                return;
            }

            if (e.Shift)
            {
                _selectedFrames.Add(fid);
                _selectedLinkId = null;
                SelectionChanged?.Invoke();
                Invalidate();
            }
            else if (!_selectedFrames.Contains(fid) || _selectedNodes.Count > 0)
            {
                _selectedNodes.Clear();
                _selectedFrames.Clear();
                _selectedFrames.Add(fid);
                _selectedLinkId = null;
                SelectionChanged?.Invoke();
                Invalidate();
            }

            BeginNodeDrag(e.X, e.Y, moveFrameChildren: !e.Alt);
            e.Handled = true;
            return;
        }

        // 5. Empty canvas marquee select.
        _marqueeBase.Clear();
        if (e.Shift)
        {
            foreach (int id in _selectedNodes) _marqueeBase.Add(id);
        }
        else if (_selectedNodes.Count > 0 || _selectedFrames.Count > 0 || _selectedLinkId is not null)
        {
            _selectedNodes.Clear();
            _selectedFrames.Clear();
            _selectedLinkId = null;
            SelectionChanged?.Invoke();
        }

        _dragMode = DragMode.Marquee;
        _dragStartScreenX = e.X;
        _dragStartScreenY = e.Y;
        CapturePointer();
        Invalidate();
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        _pointerScreenX = e.X;
        _pointerScreenY = e.Y;

        switch (_dragMode)
        {
            case DragMode.Pan:
            {
                float dx = e.X - _dragStartScreenX;
                float dy = e.Y - _dragStartScreenY;
                if (!_panMoved && MathF.Abs(dx) + MathF.Abs(dy) >= PanDragThreshold)
                    _panMoved = true;

                if (_panMoved)
                {
                    _panX = _dragStartPanX + dx;
                    _panY = _dragStartPanY + dy;
                    ViewChanged?.Invoke();
                    Invalidate();
                }

                e.Handled = true;
                return;
            }

            case DragMode.Nodes:
            {
                float invZoom = 1f / MathF.Max(_zoom, 1e-4f);
                float dx = (e.X - _dragStartScreenX) * invZoom;
                float dy = (e.Y - _dragStartScreenY) * invZoom;

                bool snap = SnapToGrid ^ e.Shift;
                if (snap && GridSnapStep > 0.5f && _dragInitialPositions.Count > 0)
                {
                    float baseX = _dragInitialPositions[0].FromX;
                    float baseY = _dragInitialPositions[0].FromY;
                    dx = MathF.Round((baseX + dx) / GridSnapStep) * GridSnapStep - baseX;
                    dy = MathF.Round((baseY + dy) / GridSnapStep) * GridSnapStep - baseY;
                }

                if (MathF.Abs(dx - _dragDeltaGraphX) > 1e-3f || MathF.Abs(dy - _dragDeltaGraphY) > 1e-3f)
                {
                    _dragDeltaGraphX = dx;
                    _dragDeltaGraphY = dy;
                    Invalidate();
                }

                e.Handled = true;
                return;
            }

            case DragMode.FrameResize:
            {
                float invZoom = 1f / MathF.Max(_zoom, 1e-4f);
                float dx = (e.X - _dragStartScreenX) * invZoom;
                float dy = (e.Y - _dragStartScreenY) * invZoom;
                float nextW = MathF.Max(FrameMinWidth, _resizeStartW + dx);
                float nextH = MathF.Max(FrameMinHeight, _resizeStartH + dy);
                bool snap = SnapToGrid ^ e.Shift;
                if (snap && GridSnapStep > 0.5f)
                {
                    nextW = MathF.Max(FrameMinWidth, MathF.Round(nextW / GridSnapStep) * GridSnapStep);
                    nextH = MathF.Max(FrameMinHeight, MathF.Round(nextH / GridSnapStep) * GridSnapStep);
                }

                if (MathF.Abs(nextW - _resizeCurrentW) > 1e-3f || MathF.Abs(nextH - _resizeCurrentH) > 1e-3f)
                {
                    _resizeCurrentW = nextW;
                    _resizeCurrentH = nextH;
                    Invalidate();
                }

                e.Handled = true;
                return;
            }

            case DragMode.Wire:
            {
                (float gx, float gy) = ScreenToGraph(e.X, e.Y);
                GraphPortRef? nextSnap = null;
                if (_wireStartPort is { } startPort
                    && HitTestPort(gx, gy, out GraphPortRef candidate, out _)
                    && IsConnectionAllowed(startPort, candidate))
                {
                    nextSnap = candidate;
                }

                _wireSnapPort = nextSnap;
                Invalidate();
                e.Handled = true;
                return;
            }

            case DragMode.Marquee:
            {
                UpdateMarqueeSelection();
                Invalidate();
                e.Handled = true;
                return;
            }

            case DragMode.Knife:
            {
                UpdateKnifeHits();
                Invalidate();
                e.Handled = true;
                return;
            }
        }

        UpdateHover(e.X, e.Y);
    }

    protected override void OnPointerReleased(PointerEventArgs e)
    {
        _pointerScreenX = e.X;
        _pointerScreenY = e.Y;

        if (e.Button == PointerButton.Right && _swallowingRightUp)
        {
            _swallowingRightUp = false;
            e.Handled = true;
            return;
        }

        if (_dragMode == DragMode.None) return;

        DragMode finished = _dragMode;
        bool wasRightPanCandidate = _rightPanCandidate;
        bool moved = _panMoved;
        _dragMode = DragMode.None;
        _rightPanCandidate = false;
        _panMoved = false;
        ReleasePointerCapture();

        switch (finished)
        {
            case DragMode.Pan:
                if (wasRightPanCandidate && !moved && e.Button == PointerButton.Right)
                {
                    (float gx, float gy) = ScreenToGraph(e.X, e.Y);
                    if (HitTestNode(gx, gy, out GraphNodeView? hitNode, out _, out _))
                    {
                        if (!_selectedNodes.Contains(hitNode!.Id)) SelectNode(hitNode.Id);
                        NodeContextMenuRequested?.Invoke(hitNode.Id, e.WindowX, e.WindowY);
                    }
                    else if (HitTestFrame(gx, gy, out GraphFrameView? hitFrame, out _))
                    {
                        if (!_selectedFrames.Contains(hitFrame!.Id)) SelectFrame(hitFrame.Id);
                        NodeContextMenuRequested?.Invoke(hitFrame.Id, e.WindowX, e.WindowY);
                    }
                    else
                    {
                        CanvasContextMenuRequested?.Invoke(gx, gy, e.WindowX, e.WindowY);
                    }
                }
                break;

            case DragMode.Nodes:
                CommitNodeDrag();
                break;

            case DragMode.FrameResize:
                CommitFrameResize();
                break;

            case DragMode.Wire:
                CommitWireDrag(e);
                break;

            case DragMode.Marquee:
                _marqueeBase.Clear();
                Invalidate();
                break;

            case DragMode.Knife:
                if (_cutLinkIds.Count > 0)
                {
                    LinksCutRequested?.Invoke(_cutLinkIds);
                }

                _cutLinkIds.Clear();
                _cutLinkSet.Clear();
                Invalidate();
                break;
        }

        e.Handled = true;
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        if (_dragMode == DragMode.None && (_hoverNodeId is not null || _hoverFrameId is not null || _hoverLinkId is not null || _hoverPort is not null))
        {
            _hoverNodeId = null;
            _hoverFrameId = null;
            _hoverFrameResize = false;
            _hoverLinkId = null;
            _hoverPort = null;
            Cursor = CursorShape.Arrow;
            Invalidate();
        }
    }

    protected override void OnWheel(WheelEventArgs e)
    {
        if (MathF.Abs(e.DeltaY) < 1e-4f) return;

        if (ZoomAt(e.X, e.Y, e.DeltaY > 0f ? ZoomStep : 1f / ZoomStep)) e.Handled = true;
    }

    private bool ZoomAt(float x, float y, float factor)
    {
        float nextZoom = Math.Clamp(_zoom * factor, MinZoom, MaxZoom);
        if (MathF.Abs(nextZoom - _zoom) < 1e-4f) return false;

        Rect b = LayoutBounds;
        float localX = x - b.X;
        float localY = y - b.Y;
        float graphX = (localX - _panX) / _zoom;
        float graphY = (localY - _panY) / _zoom;

        _zoom = nextZoom;
        _panX = localX - graphX * _zoom;
        _panY = localY - graphY * _zoom;

        ViewChanged?.Invoke();
        Invalidate();
        return true;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Space)
        {
            if (!_spaceDown) _spacePanned = false;
            _spaceDown = true;
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Escape)
        {
            if (_dragMode != DragMode.None)
            {
                CancelActiveDrag();
                e.Handled = true;
                return;
            }

            if (_selectedNodes.Count > 0 || _selectedFrames.Count > 0 || _selectedLinkId is not null)
            {
                ClearSelection();
                e.Handled = true;
            }

            return;
        }

        if (e.Key is Key.Delete or Key.Backspace)
        {
            if (_selectedNodes.Count > 0 || _selectedFrames.Count > 0 || _selectedLinkId is not null)
            {
                DeleteSelectedRequested?.Invoke();
                e.Handled = true;
            }

            return;
        }

        bool primary = (e.Modifiers & KeyGesture.PrimaryModifier) != 0;

        if (primary && e.Key == Key.A)
        {
            _selectedNodes.Clear();
            for (int i = 0; i < _nodes.Count; i++) _selectedNodes.Add(_nodes[i].Id);
            _selectedLinkId = null;
            SelectionChanged?.Invoke();
            Invalidate();
            e.Handled = true;
            return;
        }

        if (primary && e.Key == Key.C && _selectedNodes.Count > 0)
        {
            CopyRequested?.Invoke();
            e.Handled = true;
            return;
        }

        if (primary && e.Key == Key.V)
        {
            PasteRequested?.Invoke();
            e.Handled = true;
            return;
        }

        if (primary && e.Key == Key.D && _selectedNodes.Count > 0)
        {
            DuplicateRequested?.Invoke();
            e.Handled = true;
            return;
        }

        if (primary && e.Key == Key.G && _selectedNodes.Count > 0 && GroupInFrameRequested is not null)
        {
            GroupInFrameRequested.Invoke();
            e.Handled = true;
            return;
        }

        if (e.Shift && e.Key == Key.A && QuickAddRequested is not null)
        {
            (float gx, float gy) = ScreenToGraph(_pointerScreenX, _pointerScreenY);
            QuickAddRequested.Invoke(gx, gy, LayoutBounds.X + _panX + gx * _zoom, LayoutBounds.Y + _panY + gy * _zoom);
            e.Handled = true;
            return;
        }

        if (!primary && !e.Alt && e.Key == Key.F)
        {
            if (_selectedNodes.Count > 0) FrameNodes(_selectedNodes);
            else FitAll();
            e.Handled = true;
            return;
        }

        if (!primary && !e.Alt && e.Key == Key.M && _selectedNodes.Count > 0)
        {
            MuteToggleRequested?.Invoke();
            e.Handled = true;
        }
    }

    protected override void OnKeyUp(KeyEventArgs e)
    {
        if (e.Key == Key.Space)
        {
            bool triggerQuickAdd = _spaceDown && !_spacePanned && _dragMode == DragMode.None && QuickAddRequested is not null;
            _spaceDown = false;
            _spacePanned = false;
            if (triggerQuickAdd)
            {
                (float gx, float gy) = ScreenToGraph(_pointerScreenX, _pointerScreenY);
                QuickAddRequested?.Invoke(gx, gy, _pointerScreenX, _pointerScreenY);
            }

            e.Handled = true;
        }
    }

    // ── Drag Helpers ──────────────────────────────────────────────────────────

    private void BeginPan(float screenX, float screenY, bool isRightCandidate)
    {
        _dragMode = DragMode.Pan;
        _dragStartScreenX = screenX;
        _dragStartScreenY = screenY;
        _dragStartPanX = _panX;
        _dragStartPanY = _panY;
        _panMoved = false;
        _rightPanCandidate = isRightCandidate;
        CapturePointer();
    }

    private void BeginKnife(float screenX, float screenY)
    {
        _dragMode = DragMode.Knife;
        _dragStartScreenX = screenX;
        _dragStartScreenY = screenY;
        _cutLinkIds.Clear();
        _cutLinkSet.Clear();
        CapturePointer();
        Invalidate();
    }

    private void BeginNodeDrag(float screenX, float screenY, bool moveFrameChildren = true)
    {
        _dragInitialPositions.Clear();
        _dragMovingNodeIds.Clear();
        _dragMovingFrameIds.Clear();

        for (int i = 0; i < _frames.Count; i++)
        {
            GraphFrameView f = _frames[i];
            if (!_selectedFrames.Contains(f.Id)) continue;
            if (_dragMovingFrameIds.Add(f.Id))
                _dragInitialPositions.Add((f.Id, true, f.X, f.Y));

            if (!moveFrameChildren) continue;
            var frameRect = new Rect(f.X, f.Y, f.Width, f.Height);
            for (int n = 0; n < _nodes.Count; n++)
            {
                GraphNodeView child = _nodes[n];
                Rect nr = NodeRect(child);
                if (frameRect.Contains(nr.CenterX, nr.CenterY) && _dragMovingNodeIds.Add(child.Id))
                    _dragInitialPositions.Add((child.Id, false, child.X, child.Y));
            }
        }

        for (int i = 0; i < _nodes.Count; i++)
        {
            GraphNodeView n = _nodes[i];
            if (_selectedNodes.Contains(n.Id) && _dragMovingNodeIds.Add(n.Id))
                _dragInitialPositions.Add((n.Id, false, n.X, n.Y));
        }

        if (_dragInitialPositions.Count == 0) return;

        _dragAutoResizeFrames.Clear();
        if (_dragMovingFrameIds.Count == 0 && _dragMovingNodeIds.Count > 0)
        {
            for (int i = 0; i < _frames.Count; i++)
            {
                GraphFrameView f = _frames[i];
                if (!f.AutoResize) continue;
                var frameRect = new Rect(f.X, f.Y, f.Width, f.Height);
                List<int>? members = null;
                bool hasMovedMember = false;
                for (int n = 0; n < _nodes.Count; n++)
                {
                    GraphNodeView child = _nodes[n];
                    Rect nr = NodeRect(child);
                    if (!frameRect.Contains(nr.CenterX, nr.CenterY)) continue;
                    members ??= [];
                    members.Add(child.Id);
                    if (_dragMovingNodeIds.Contains(child.Id)) hasMovedMember = true;
                }

                if (hasMovedMember && members is not null)
                    _dragAutoResizeFrames.Add((f.Id, members));
            }
        }

        _dragMode = DragMode.Nodes;
        _dragStartScreenX = screenX;
        _dragStartScreenY = screenY;
        _dragDeltaGraphX = 0f;
        _dragDeltaGraphY = 0f;
        CapturePointer();
    }

    private void BeginFrameResize(GraphFrameView frame, float screenX, float screenY)
    {
        _dragMode = DragMode.FrameResize;
        _resizingFrameId = frame.Id;
        _resizeStartW = frame.Width;
        _resizeStartH = frame.Height;
        _resizeCurrentW = frame.Width;
        _resizeCurrentH = frame.Height;
        _dragStartScreenX = screenX;
        _dragStartScreenY = screenY;
        CapturePointer();
    }

    private void CommitFrameResize()
    {
        int fid = _resizingFrameId;
        float w = _resizeCurrentW;
        float h = _resizeCurrentH;
        _resizingFrameId = 0;

        if (!_frameIndexById.TryGetValue(fid, out int idx)) return;
        GraphFrameView frame = _frames[idx];
        if (MathF.Abs(w - frame.Width) < 0.5f && MathF.Abs(h - frame.Height) < 0.5f) return;

        frame.Width = w;
        frame.Height = h;
        FrameResized?.Invoke(new GraphFrameResize(fid, frame.X, frame.Y, w, h));
        Invalidate();
    }

    private void CommitNodeDrag()
    {
        float dx = _dragDeltaGraphX;
        float dy = _dragDeltaGraphY;
        _dragDeltaGraphX = 0f;
        _dragDeltaGraphY = 0f;

        if (MathF.Abs(dx) < 0.25f && MathF.Abs(dy) < 0.25f)
        {
            _dragInitialPositions.Clear();
            _dragMovingNodeIds.Clear();
            _dragMovingFrameIds.Clear();
            _dragAutoResizeFrames.Clear();
            return;
        }

        _dragMoves.Clear();
        for (int i = 0; i < _dragInitialPositions.Count; i++)
        {
            (int id, bool isFrame, float fx, float fy) = _dragInitialPositions[i];
            float tx = fx + dx;
            float ty = fy + dy;
            if (isFrame)
            {
                if (_frameIndexById.TryGetValue(id, out int fidx))
                {
                    _frames[fidx].X = tx;
                    _frames[fidx].Y = ty;
                }
            }
            else if (_nodeIndexById.TryGetValue(id, out int idx))
            {
                _nodes[idx].X = tx;
                _nodes[idx].Y = ty;
            }

            _dragMoves.Add(new GraphNodeMove(id, fx, fy, tx, ty));
        }

        _dragInitialPositions.Clear();
        _dragMovingNodeIds.Clear();
        _dragMovingFrameIds.Clear();
        _dragAutoResizeFrames.Clear();
        InvalidateLinks();
        if (_dragMoves.Count > 0) NodesMoved?.Invoke(_dragMoves);
    }

    private void CommitWireDrag(PointerEventArgs e)
    {
        GraphPortRef? start = _wireStartPort;
        GraphPortRef? target = _wireSnapPort;
        _wireStartPort = null;
        _wireSnapPort = null;

        if (start is null)
        {
            Invalidate();
            return;
        }

        if (target is { } end && IsConnectionAllowed(start.Value, end))
        {
            GraphLinkRequest req = start.Value.Direction == GraphPortDirection.Output
                ? new GraphLinkRequest(start.Value.NodeId, start.Value.PortName, end.NodeId, end.PortName)
                : new GraphLinkRequest(end.NodeId, end.PortName, start.Value.NodeId, start.Value.PortName);
            LinkRequested?.Invoke(req);
        }
        else
        {
            (float gx, float gy) = ScreenToGraph(e.X, e.Y);
            if (!HitTestPort(gx, gy, out _, out _))
            {
                LinkDroppedOnCanvas?.Invoke(new GraphCanvasDrop(start.Value, gx, gy, e.WindowX, e.WindowY));
            }
        }

        Invalidate();
    }

    private void CancelActiveDrag()
    {
        _dragMode = DragMode.None;
        _dragInitialPositions.Clear();
        _dragMovingNodeIds.Clear();
        _dragMovingFrameIds.Clear();
        _dragAutoResizeFrames.Clear();
        _resizingFrameId = 0;
        _dragDeltaGraphX = 0f;
        _dragDeltaGraphY = 0f;
        _wireStartPort = null;
        _wireSnapPort = null;
        _marqueeBase.Clear();
        _cutLinkIds.Clear();
        _cutLinkSet.Clear();
        _rightPanCandidate = false;
        _panMoved = false;
        ReleasePointerCapture();
        Invalidate();
    }

    private void UpdateMarqueeSelection()
    {
        Rect screenRect = MarqueeRect();
        (float g0x, float g0y) = ScreenToGraph(screenRect.X, screenRect.Y);
        (float g1x, float g1y) = ScreenToGraph(screenRect.Right, screenRect.Bottom);
        var graphRect = new Rect(g0x, g0y, g1x - g0x, g1y - g0y);

        int before = _selectedNodes.Count;
        _selectedNodes.Clear();
        foreach (int id in _marqueeBase) _selectedNodes.Add(id);

        for (int i = 0; i < _nodes.Count; i++)
        {
            GraphNodeView n = _nodes[i];
            if (RectsOverlap(NodeRect(n), graphRect))
                _selectedNodes.Add(n.Id);
        }

        if (_selectedNodes.Count != before) SelectionChanged?.Invoke();
    }

    private void UpdateKnifeHits()
    {
        (float ax, float ay) = ScreenToGraph(_dragStartScreenX, _dragStartScreenY);
        (float bx, float by) = ScreenToGraph(_pointerScreenX, _pointerScreenY);

        _cutLinkIds.Clear();
        _cutLinkSet.Clear();

        for (int i = 0; i < _links.Count; i++)
        {
            GraphLinkView link = _links[i];
            if (!TryGetLinkEndpoints(link, out float x0, out float y0, out float x1, out float y1)) continue;
            if (SegmentIntersectsWire(ax, ay, bx, by, x0, y0, x1, y1))
            {
                if (_cutLinkSet.Add(link.Id)) _cutLinkIds.Add(link.Id);
            }
        }
    }

    // ── Geometry & Hit-Testing ────────────────────────────────────────────────

    private Rect NodeRect(GraphNodeView node)
    {
        float h = node.IsCollapsed
            ? _lastHeaderHeight
            : _lastHeaderHeight + NodePadTop + PortRowsCount(node) * _lastPortRowHeight + (node.BodyHeight > 0f ? node.BodyHeight + 4f : 0f) + NodePadBottom;
        return new Rect(node.X, node.Y, MathF.Max(84f, node.Width), h);
    }

    private Rect EffectiveNodeRect(GraphNodeView node)
    {
        Rect r = NodeRect(node);
        if (_dragMode == DragMode.Nodes && _dragMovingNodeIds.Contains(node.Id))
            return new Rect(r.X + _dragDeltaGraphX, r.Y + _dragDeltaGraphY, r.Width, r.Height);
        return r;
    }

    private Rect EffectiveFrameRect(GraphFrameView frame)
    {
        float x = frame.X;
        float y = frame.Y;
        float w = frame.Width;
        float h = frame.Height;
        if (_dragMode == DragMode.Nodes)
        {
            if (_dragMovingFrameIds.Contains(frame.Id))
            {
                x += _dragDeltaGraphX;
                y += _dragDeltaGraphY;
            }
            else if (TryGetAutoResizedFrameRect(frame.Id, out Rect fitted))
            {
                return fitted;
            }
        }
        else if (_dragMode == DragMode.FrameResize && _resizingFrameId == frame.Id)
        {
            w = _resizeCurrentW;
            h = _resizeCurrentH;
        }

        return new Rect(x, y, w, h);
    }

    private bool TryGetAutoResizedFrameRect(int frameId, out Rect fitted)
    {
        for (int i = 0; i < _dragAutoResizeFrames.Count; i++)
        {
            if (_dragAutoResizeFrames[i].FrameId != frameId) continue;
            List<int> members = _dragAutoResizeFrames[i].MemberIds;
            float minX = float.PositiveInfinity;
            float minY = float.PositiveInfinity;
            float maxX = float.NegativeInfinity;
            float maxY = float.NegativeInfinity;
            bool any = false;
            for (int m = 0; m < members.Count; m++)
            {
                if (!_nodeIndexById.TryGetValue(members[m], out int idx)) continue;
                Rect nr = EffectiveNodeRect(_nodes[idx]);
                if (nr.X < minX) minX = nr.X;
                if (nr.Y < minY) minY = nr.Y;
                if (nr.Right > maxX) maxX = nr.Right;
                if (nr.Bottom > maxY) maxY = nr.Bottom;
                any = true;
            }

            if (!any) break;
            float rx = minX - FrameAutoPadX;
            float ry = minY - FrameAutoPadTop;
            float rw = MathF.Max(FrameMinWidth, (maxX - minX) + FrameAutoPadX * 2f);
            float rh = MathF.Max(FrameMinHeight, (maxY - minY) + FrameAutoPadTop + FrameAutoPadBottom);
            fitted = new Rect(rx, ry, rw, rh);
            return true;
        }

        fitted = default;
        return false;
    }

    private bool HitTestFrame(float gx, float gy, out GraphFrameView? frame, out bool onResizeGrip)
    {
        float grip = FrameResizeGrip / MathF.Max(_zoom, 0.4f);
        float border = FrameBorderHit / MathF.Max(_zoom, 0.4f);

        for (int i = _frames.Count - 1; i >= 0; i--)
        {
            GraphFrameView f = _frames[i];
            Rect r = EffectiveFrameRect(f);
            if (!r.Contains(gx, gy)) continue;

            if (gx >= r.Right - grip && gy >= r.Bottom - grip)
            {
                frame = f;
                onResizeGrip = true;
                return true;
            }

            bool onHeader = gy <= r.Y + FrameTitleHeight;
            bool onEdge = gx <= r.X + border || gx >= r.Right - border || gy >= r.Bottom - border;
            if (onHeader || onEdge)
            {
                frame = f;
                onResizeGrip = false;
                return true;
            }
        }

        frame = null;
        onResizeGrip = false;
        return false;
    }

    private static int PortRowsCount(GraphNodeView node) =>
        Math.Max(node.Inputs.Count, node.Outputs.Count);

    private bool TryGetPortGraphPosition(GraphPortRef port, out float gx, out float gy)
    {
        if (!_nodeIndexById.TryGetValue(port.NodeId, out int idx))
        {
            gx = 0f;
            gy = 0f;
            return false;
        }

        GraphNodeView node = _nodes[idx];
        Rect rect = EffectiveNodeRect(node);

        if (node.IsCollapsed)
        {
            gx = port.Direction == GraphPortDirection.Input ? rect.X : rect.Right;
            gy = rect.Y + _lastHeaderHeight * 0.5f;
            return true;
        }

        IReadOnlyList<GraphPortView> list = port.Direction == GraphPortDirection.Input ? node.Inputs : node.Outputs;
        for (int i = 0; i < list.Count; i++)
        {
            if (string.Equals(list[i].Name, port.PortName, StringComparison.Ordinal))
            {
                gx = port.Direction == GraphPortDirection.Input ? rect.X : rect.Right;
                gy = rect.Y + _lastHeaderHeight + NodePadTop + i * _lastPortRowHeight + _lastPortRowHeight * 0.5f;
                return true;
            }
        }

        gx = 0f;
        gy = 0f;
        return false;
    }

    private bool TryGetLinkEndpoints(GraphLinkView link, out float x0, out float y0, out float x1, out float y1)
    {
        if (!TryGetPortGraphPosition(new GraphPortRef(link.FromNodeId, link.FromPort, GraphPortDirection.Output), out x0, out y0))
        {
            x1 = 0f;
            y1 = 0f;
            return false;
        }

        return TryGetPortGraphPosition(new GraphPortRef(link.ToNodeId, link.ToPort, GraphPortDirection.Input), out x1, out y1);
    }

    private bool HitTestPort(float gx, float gy, out GraphPortRef hitPort, out SKColor color)
    {
        float radius = Host?.PointerKind == PointerKind.Touch ? TouchPortHitRadius : PortHitRadius;
        float radiusGraph = radius / MathF.Max(_zoom, 0.4f);
        float bestDistSq = radiusGraph * radiusGraph;
        bool found = false;
        hitPort = default;
        color = SKColor.Empty;

        for (int i = _nodes.Count - 1; i >= 0; i--)
        {
            GraphNodeView node = _nodes[i];
            Rect rect = EffectiveNodeRect(node);
            if (gx < rect.X - radiusGraph || gx > rect.Right + radiusGraph
                || gy < rect.Y - radiusGraph || gy > rect.Bottom + radiusGraph)
            {
                continue;
            }

            if (node.IsCollapsed)
            {
                float cy = rect.Y + _lastHeaderHeight * 0.5f;
                if (node.Inputs.Count > 0)
                    CheckPort(node.Id, node.Inputs[0], rect.X, cy, gx, gy, ref bestDistSq, ref found, ref hitPort, ref color);
                if (node.Outputs.Count > 0)
                    CheckPort(node.Id, node.Outputs[0], rect.Right, cy, gx, gy, ref bestDistSq, ref found, ref hitPort, ref color);
                continue;
            }

            float baseY = rect.Y + _lastHeaderHeight + NodePadTop;
            for (int p = 0; p < node.Inputs.Count; p++)
            {
                float cy = baseY + p * _lastPortRowHeight + _lastPortRowHeight * 0.5f;
                CheckPort(node.Id, node.Inputs[p], rect.X, cy, gx, gy, ref bestDistSq, ref found, ref hitPort, ref color);
            }

            for (int p = 0; p < node.Outputs.Count; p++)
            {
                float cy = baseY + p * _lastPortRowHeight + _lastPortRowHeight * 0.5f;
                CheckPort(node.Id, node.Outputs[p], rect.Right, cy, gx, gy, ref bestDistSq, ref found, ref hitPort, ref color);
            }
        }

        return found;
    }

    private static void CheckPort(
        int nodeId,
        GraphPortView port,
        float px,
        float py,
        float gx,
        float gy,
        ref float bestDistSq,
        ref bool found,
        ref GraphPortRef hitPort,
        ref SKColor color)
    {
        float dx = gx - px;
        float dy = gy - py;
        float d2 = dx * dx + dy * dy;
        if (d2 <= bestDistSq)
        {
            bestDistSq = d2;
            found = true;
            hitPort = new GraphPortRef(nodeId, port.Name, port.Direction);
            color = port.Color;
        }
    }

    private bool HitTestNode(float gx, float gy, out GraphNodeView? node, out bool onHeader, out bool onChevron)
    {
        // Selected nodes draw on top, so test them first.
        for (int pass = 0; pass < 2; pass++)
        {
            bool testSelected = pass == 0;
            for (int i = _nodes.Count - 1; i >= 0; i--)
            {
                GraphNodeView n = _nodes[i];
                if (_selectedNodes.Contains(n.Id) != testSelected) continue;

                Rect r = EffectiveNodeRect(n);
                if (!r.Contains(gx, gy)) continue;

                node = n;
                onHeader = gy <= r.Y + _lastHeaderHeight;
                onChevron = onHeader && gx <= r.X + HeaderChevronPad + 8f;
                return true;
            }
        }

        node = null;
        onHeader = false;
        onChevron = false;
        return false;
    }

    private bool HitTestLink(float gx, float gy, out int linkId)
    {
        float tol = LinkHitTolerance / MathF.Max(_zoom, 0.4f);
        float bestDistSq = tol * tol;
        int bestId = -1;

        for (int i = _links.Count - 1; i >= 0; i--)
        {
            GraphLinkView link = _links[i];
            if (!TryGetLinkEndpoints(link, out float x0, out float y0, out float x1, out float y1)) continue;

            float d2 = DistanceSqToWire(gx, gy, x0, y0, x1, y1);
            if (d2 <= bestDistSq)
            {
                bestDistSq = d2;
                bestId = link.Id;
            }
        }

        linkId = bestId;
        return bestId >= 0;
    }

    private void UpdateHover(float screenX, float screenY)
    {
        (float gx, float gy) = ScreenToGraph(screenX, screenY);

        GraphPortRef? nextPort = HitTestPort(gx, gy, out GraphPortRef p, out _) ? p : null;
        int? nextNode = nextPort is null && HitTestNode(gx, gy, out GraphNodeView? n, out _, out _) ? n!.Id : null;
        int? nextLink = nextPort is null && nextNode is null && HitTestLink(gx, gy, out int lid) ? lid : null;
        int? nextFrame = null;
        bool nextResize = false;
        if (nextPort is null && nextNode is null && nextLink is null && HitTestFrame(gx, gy, out GraphFrameView? f, out bool onGrip))
        {
            nextFrame = f!.Id;
            nextResize = onGrip;
        }

        Cursor = nextResize ? CursorShape.ResizeNwse : CursorShape.Arrow;

        if (nextPort != _hoverPort || nextNode != _hoverNodeId || nextLink != _hoverLinkId
            || nextFrame != _hoverFrameId || nextResize != _hoverFrameResize)
        {
            _hoverPort = nextPort;
            _hoverNodeId = nextNode;
            _hoverLinkId = nextLink;
            _hoverFrameId = nextFrame;
            _hoverFrameResize = nextResize;
            Invalidate();
        }
    }

    private bool IsConnectionAllowed(GraphPortRef a, GraphPortRef b)
    {
        if (a.Direction == b.Direction || a.NodeId == b.NodeId) return false;
        GraphPortRef from = a.Direction == GraphPortDirection.Output ? a : b;
        GraphPortRef to = a.Direction == GraphPortDirection.Input ? a : b;
        return CanConnect is null || CanConnect(from, to);
    }

    // ── Path Caching & Bézier Helpers ─────────────────────────────────────────

    private void InvalidateLinks()
    {
        _linkPathVersion++;
        Invalidate();
    }

    private void EnsureLinkPaths()
    {
        bool draggingNodes = _dragMode == DragMode.Nodes;
        if (_builtLinkPathVersion == _linkPathVersion
            && _builtHadNodeDrag == draggingNodes
            && (!draggingNodes || (MathF.Abs(_builtDragDx - _dragDeltaGraphX) < 1e-3f && MathF.Abs(_builtDragDy - _dragDeltaGraphY) < 1e-3f))
            && _cachedLinkPaths.Count == _links.Count)
        {
            return;
        }

        DisposeCachedPaths();
        using var builder = new SKPathBuilder();
        for (int i = 0; i < _links.Count; i++)
        {
            builder.Reset();
            if (TryGetLinkEndpoints(_links[i], out float x0, out float y0, out float x1, out float y1))
            {
                AppendWireCubic(builder, x0, y0, x1, y1);
            }

            _cachedLinkPaths.Add(builder.Detach());
        }

        _builtLinkPathVersion = _linkPathVersion;
        _builtHadNodeDrag = draggingNodes;
        _builtDragDx = _dragDeltaGraphX;
        _builtDragDy = _dragDeltaGraphY;
    }

    private void DisposeCachedPaths()
    {
        for (int i = 0; i < _cachedLinkPaths.Count; i++)
            _cachedLinkPaths[i].Dispose();
        _cachedLinkPaths.Clear();
    }

    private static (float Cx1, float Cy1, float Cx2, float Cy2) WireControlPoints(float x0, float y0, float x1, float y1)
    {
        float dx = MathF.Abs(x1 - x0);
        float dy = MathF.Abs(y1 - y0);
        float handle = MathF.Max(42f, MathF.Min(dx * 0.55f + dy * 0.12f, 220f));
        return (x0 + handle, y0, x1 - handle, y1);
    }

    private static void AppendWireCubic(SKPathBuilder builder, float x0, float y0, float x1, float y1)
    {
        (float cx1, float cy1, float cx2, float cy2) = WireControlPoints(x0, y0, x1, y1);
        builder.MoveTo(x0, y0);
        builder.CubicTo(cx1, cy1, cx2, cy2, x1, y1);
    }

    private static (float X, float Y) SampleCubic(float x0, float y0, float cx1, float cy1, float cx2, float cy2, float x1, float y1, float t)
    {
        float u = 1f - t;
        float u2 = u * u;
        float t2 = t * t;
        float x = u2 * u * x0 + 3f * u2 * t * cx1 + 3f * u * t2 * cx2 + t2 * t * x1;
        float y = u2 * u * y0 + 3f * u2 * t * cy1 + 3f * u * t2 * cy2 + t2 * t * y1;
        return (x, y);
    }

    private static float DistanceSqToWire(float px, float py, float x0, float y0, float x1, float y1)
    {
        (float cx1, float cy1, float cx2, float cy2) = WireControlPoints(x0, y0, x1, y1);
        float prevX = x0;
        float prevY = y0;
        float minDistSq = float.PositiveInfinity;

        for (int s = 1; s <= BezierHitSamples; s++)
        {
            (float nx, float ny) = SampleCubic(x0, y0, cx1, cy1, cx2, cy2, x1, y1, (float)s / BezierHitSamples);
            float d2 = DistanceSqToSegment(px, py, prevX, prevY, nx, ny);
            if (d2 < minDistSq) minDistSq = d2;
            prevX = nx;
            prevY = ny;
        }

        return minDistSq;
    }

    private static bool SegmentIntersectsWire(float ax, float ay, float bx, float by, float x0, float y0, float x1, float y1)
    {
        (float cx1, float cy1, float cx2, float cy2) = WireControlPoints(x0, y0, x1, y1);
        float prevX = x0;
        float prevY = y0;

        for (int s = 1; s <= BezierHitSamples; s++)
        {
            (float nx, float ny) = SampleCubic(x0, y0, cx1, cy1, cx2, cy2, x1, y1, (float)s / BezierHitSamples);
            if (SegmentsIntersect(ax, ay, bx, by, prevX, prevY, nx, ny)) return true;
            prevX = nx;
            prevY = ny;
        }

        return false;
    }

    private static float DistanceSqToSegment(float px, float py, float ax, float ay, float bx, float by)
    {
        float abx = bx - ax;
        float aby = by - ay;
        float lenSq = abx * abx + aby * aby;
        if (lenSq < 1e-6f)
        {
            float dx = px - ax;
            float dy = py - ay;
            return dx * dx + dy * dy;
        }

        float t = Math.Clamp(((px - ax) * abx + (py - ay) * aby) / lenSq, 0f, 1f);
        float cx = ax + abx * t;
        float cy = ay + aby * t;
        float ex = px - cx;
        float ey = py - cy;
        return ex * ex + ey * ey;
    }

    private static bool SegmentsIntersect(float ax, float ay, float bx, float by, float cx, float cy, float dx, float dy)
    {
        if (MathF.Max(ax, bx) < MathF.Min(cx, dx) || MathF.Max(cx, dx) < MathF.Min(ax, bx)
            || MathF.Max(ay, by) < MathF.Min(cy, dy) || MathF.Max(cy, dy) < MathF.Min(ay, by))
        {
            return false;
        }

        float d1 = Cross(cx, cy, dx, dy, ax, ay);
        float d2 = Cross(cx, cy, dx, dy, bx, by);
        float d3 = Cross(ax, ay, bx, by, cx, cy);
        float d4 = Cross(ax, ay, bx, by, dx, dy);
        return ((d1 >= 0f && d2 <= 0f) || (d1 <= 0f && d2 >= 0f))
            && ((d3 >= 0f && d4 <= 0f) || (d3 <= 0f && d4 >= 0f));
    }

    private static float Cross(float ax, float ay, float bx, float by, float cx, float cy) =>
        (bx - ax) * (cy - ay) - (by - ay) * (cx - ax);

    private Rect MarqueeRect()
    {
        float x0 = MathF.Min(_dragStartScreenX, _pointerScreenX);
        float y0 = MathF.Min(_dragStartScreenY, _pointerScreenY);
        float x1 = MathF.Max(_dragStartScreenX, _pointerScreenX);
        float y1 = MathF.Max(_dragStartScreenY, _pointerScreenY);
        return new Rect(x0, y0, x1 - x0, y1 - y0);
    }

    private static bool RectsOverlap(Rect a, Rect b) =>
        a.X <= b.Right && a.Right >= b.X && a.Y <= b.Bottom && a.Bottom >= b.Y;

    private SKColor ResolveLinkColor(GraphLinkView link, Theme theme)
    {
        if (link.Color != SKColor.Empty) return link.Color;
        if (_nodeIndexById.TryGetValue(link.FromNodeId, out int idx))
        {
            IReadOnlyList<GraphPortView> outputs = _nodes[idx].Outputs;
            for (int i = 0; i < outputs.Count; i++)
            {
                if (string.Equals(outputs[i].Name, link.FromPort, StringComparison.Ordinal) && outputs[i].Color != SKColor.Empty)
                    return outputs[i].Color;
            }
        }

        return theme.OnSurfaceMuted;
    }

    private void FrameBounds(float minX, float minY, float maxX, float maxY, float padding)
    {
        Rect b = LayoutBounds;
        float viewW = b.Width > 1f ? b.Width : DefaultWidth;
        float viewH = b.Height > 1f ? b.Height : DefaultHeight;
        float contentW = MathF.Max(1f, maxX - minX);
        float contentH = MathF.Max(1f, maxY - minY);
        float availW = MathF.Max(32f, viewW - padding * 2f);
        float availH = MathF.Max(32f, viewH - padding * 2f);

        _zoom = Math.Clamp(MathF.Min(availW / contentW, availH / contentH), MinZoom, MathF.Min(1.25f, MaxZoom));
        float cx = (minX + maxX) * 0.5f;
        float cy = (minY + maxY) * 0.5f;
        _panX = viewW * 0.5f - cx * _zoom;
        _panY = viewH * 0.5f - cy * _zoom;

        ViewChanged?.Invoke();
        Invalidate();
    }

    private void PruneSelection()
    {
        bool changed = false;
        _selectedOrder.Clear();
        foreach (int id in _selectedNodes)
        {
            if (!_nodeIndexById.ContainsKey(id)) _selectedOrder.Add(id);
        }

        for (int i = 0; i < _selectedOrder.Count; i++)
        {
            _selectedNodes.Remove(_selectedOrder[i]);
            changed = true;
        }

        _selectedOrder.Clear();
        foreach (int id in _selectedFrames)
        {
            if (!_frameIndexById.ContainsKey(id)) _selectedOrder.Add(id);
        }

        for (int i = 0; i < _selectedOrder.Count; i++)
        {
            _selectedFrames.Remove(_selectedOrder[i]);
            changed = true;
        }

        if (_selectedLinkId is { } lid)
        {
            bool exists = false;
            for (int i = 0; i < _links.Count; i++)
            {
                if (_links[i].Id == lid)
                {
                    exists = true;
                    break;
                }
            }

            if (!exists)
            {
                _selectedLinkId = null;
                changed = true;
            }
        }

        if (changed) SelectionChanged?.Invoke();
    }

    private static SKPath CreateUnitDiamond()
    {
        using var b = new SKPathBuilder();
        b.MoveTo(0f, -1f);
        b.LineTo(1f, 0f);
        b.LineTo(0f, 1f);
        b.LineTo(-1f, 0f);
        b.Close();
        return b.Detach();
    }

    private static SKColor Lighten(SKColor c, float factor) =>
        new(
            (byte)Math.Clamp((int)(c.Red * factor), 0, 255),
            (byte)Math.Clamp((int)(c.Green * factor), 0, 255),
            (byte)Math.Clamp((int)(c.Blue * factor), 0, 255),
            c.Alpha);

    private static SKColor PickContrastColor(SKColor bg, Theme theme)
    {
        float lum = (0.299f * bg.Red + 0.587f * bg.Green + 0.114f * bg.Blue) / 255f;
        return lum > 0.62f ? new SKColor(24, 26, 30) : theme.OnPrimary;
    }
}
