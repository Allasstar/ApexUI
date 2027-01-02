using System.Globalization;

namespace ApexUI.Widgets;

/// Unit shown on a TimelineView's time ruler.
public enum TimelineTimeFormat
{
    Frames,
    Seconds,
}

/// Visual marker shape for a keyframe item on a TimelineView track.
public enum TimelineKeyShape
{
    Diamond,
    Square,
    Circle,
}

/// One keyframe placed on a TimelineTrack.
public readonly record struct TimelineKey(int Frame, TimelineKeyShape Shape = TimelineKeyShape.Diamond);

/// Identifies a keyframe across tracks for selection and drag operations.
public readonly record struct TimelineKeyId(int TrackId, int Frame);

/// Reports a keyframe moved during a drag operation.
public readonly record struct TimelineKeyMove(int TrackId, int FromFrame, int ToFrame);

/// A single track or collapsible group header row displayed by TimelineView.
public sealed class TimelineTrack
{
    public int Id { get; init; }

    public string Label { get; set; } = "";

    public bool IsGroupHeader { get; init; }

    public bool IsExpanded { get; set; } = true;

    public int Indent { get; init; }

    public bool IsMuted { get; set; }

    public SKColor? AccentColor { get; set; }

    public IReadOnlyList<TimelineKey> Keyframes { get; set; } = [];
}

/// Generic dope-sheet timeline with a scrubbing time ruler, virtualized track rows,
/// diamond keyframe selection and drag-move, marquee selection, zoom/pan, and playhead.
public sealed class TimelineView : Widget, ITouchScrollable, ITouchZoomable
{
    public const float MinPixelsPerFrame = 2f;
    public const float MaxPixelsPerFrame = 64f;
    private const float MinHeaderColumnWidth = 100f;
    private const float MaxHeaderColumnWidth = 360f;
    private const float SplitterHitHalf = 4f;
    private const float KeyRadius = 4.5f;
    private const float KeyHitRadius = 7.5f;
    private const float TouchHitRadius = 16f;
    private const float MuteButtonWidth = 22f;
    private const float PanDragThreshold = 4f;
    private const int MaxCachedTickLabels = 1024;

    private static readonly int[] StepSequence = [1, 2, 5];

    private enum DragMode
    {
        None,
        Scrub,
        Keys,
        Marquee,
        Pan,
        HeaderResize,
        Scrollbar,
    }

    private readonly HashSet<TimelineKeyId> _selectedKeys = [];
    private readonly List<TimelineKeyId> _dragInitialKeys = [];
    private readonly List<TimelineKeyMove> _moveBuffer = [];
    private readonly HashSet<TimelineKeyId> _marqueeBaseKeys = [];
    private readonly Dictionary<int, string> _tickLabels = [];

    private IReadOnlyList<TimelineTrack> _tracks = [];
    private float _currentFrame;
    private float _scrollFrame;
    private float _scrollY;
    private DragMode _dragMode;
    private bool _swallowingRightUp;
    private bool _panMoved;
    private float _dragStartX;
    private float _dragStartY;
    private float _dragStartScrollFrame;
    private float _dragStartScrollY;
    private float _dragStartHeaderWidth;
    private float _marqueeCurrentX;
    private float _marqueeCurrentY;
    private int _dragDeltaFrames;
    private int _dragMinDeltaFrames;
    private TimelineKeyId? _hoverKey;
    private int _hoverRow = -1;
    private bool _hoverMute;
    private bool _hoverSplitter;
    private float _cachedLabelFps = -1f;
    private TimelineTimeFormat _cachedLabelFormat = TimelineTimeFormat.Frames;

    public TimelineView()
    {
        Focusable = true;
    }

    public int TotalFrames
    {
        get;
        set
        {
            int next = Math.Max(1, value);
            if (field == next) return;
            field = next;
            if (_currentFrame > next) _currentFrame = next;
            ClampScroll();
            Invalidate();
        }
    } = 60;

    public float Fps
    {
        get;
        set => SetRenderProperty(ref field, float.IsFinite(value) ? Math.Clamp(value, 1f, 240f) : 24f);
    } = 24f;

    public float CurrentFrame
    {
        get => _currentFrame;
        set
        {
            float clamped = ClampFrame(value);
            if (MathF.Abs(_currentFrame - clamped) < 1e-4f) return;
            _currentFrame = clamped;
            Invalidate();
            CurrentFrameChanged?.Invoke(_currentFrame);
        }
    }

    public int? WorkStartFrame
    {
        get;
        set => SetRenderProperty(ref field, value);
    }

    public int? WorkEndFrame
    {
        get;
        set => SetRenderProperty(ref field, value);
    }

    public TimelineTimeFormat TimeFormat
    {
        get;
        set => SetRenderProperty(ref field, value);
    } = TimelineTimeFormat.Frames;

    public bool SnapToFrames
    {
        get;
        set => SetRenderProperty(ref field, value);
    } = true;

    public float HeaderHeight
    {
        get;
        set => SetLayoutProperty(ref field, Math.Max(18f, value));
    } = 26f;

    public float RowHeight
    {
        get;
        set => SetLayoutProperty(ref field, Math.Max(18f, value));
    } = 24f;

    public float HeaderColumnWidth
    {
        get;
        set => SetRenderProperty(ref field, Math.Clamp(value, MinHeaderColumnWidth, MaxHeaderColumnWidth));
    } = 190f;

    public float PixelsPerFrame
    {
        get;
        set
        {
            float clamped = Math.Clamp(value, MinPixelsPerFrame, MaxPixelsPerFrame);
            if (MathF.Abs(field - clamped) < 1e-4f) return;
            field = clamped;
            ClampScroll();
            Invalidate();
        }
    } = 12f;

    public float ScrollFrame
    {
        get => _scrollFrame;
        set
        {
            float clamped = Math.Max(0f, float.IsFinite(value) ? value : 0f);
            if (MathF.Abs(_scrollFrame - clamped) < 1e-4f) return;
            _scrollFrame = clamped;
            ClampScroll();
            Invalidate();
        }
    }

    public float ScrollY
    {
        get => _scrollY;
        set
        {
            float clamped = Math.Max(0f, float.IsFinite(value) ? value : 0f);
            if (MathF.Abs(_scrollY - clamped) < 1e-4f) return;
            _scrollY = clamped;
            ClampScroll();
            Invalidate();
        }
    }

    public int SelectedTrackId
    {
        get;
        set
        {
            if (field == value) return;
            field = value;
            Invalidate();
            SelectedTrackChanged?.Invoke(field);
        }
    }

    public string EmptyText
    {
        get;
        set => SetRenderProperty(ref field, value ?? "");
    } = "No tracks";

    public IReadOnlyList<TimelineTrack> Tracks => _tracks;

    public IReadOnlyCollection<TimelineKeyId> SelectedKeys => _selectedKeys;

    public int SelectedKeyCount => _selectedKeys.Count;

    public bool IsDragging => _dragMode != DragMode.None;

    public event Action<float>? CurrentFrameChanged;

    public event Action? ScrubEnded;

    public event Action<int>? SelectedTrackChanged;

    public event Action? KeySelectionChanged;

    public event Action<IReadOnlyList<TimelineKeyMove>>? KeyframesMoved;

    public event Action<int, bool>? TrackMuteToggled;

    public event Action<int, bool>? TrackExpandToggled;

    public event Action<int, int>? TrackDoubleClicked;

    public event Action<int, int, float, float>? ContextMenuRequested;

    public event Action? DeleteSelectedRequested;

    /// Updates CurrentFrame without raising CurrentFrameChanged (for host playback sync).
    public void SetCurrentFrame(float frame)
    {
        float clamped = ClampFrame(frame);
        if (MathF.Abs(_currentFrame - clamped) < 1e-4f) return;
        _currentFrame = clamped;
        Invalidate();
    }

    /// Replaces the displayed tracks and prunes stale selection entries.
    public void SetTracks(IReadOnlyList<TimelineTrack> tracks)
    {
        _tracks = tracks ?? [];
        PruneSelection();
        ClampScroll();
        Invalidate();
    }

    public bool IsKeySelected(TimelineKeyId id) => _selectedKeys.Contains(id);

    public void ClearKeySelection()
    {
        if (_selectedKeys.Count == 0) return;
        _selectedKeys.Clear();
        Invalidate();
        KeySelectionChanged?.Invoke();
    }

    public void SelectAllKeys()
    {
        int before = _selectedKeys.Count;
        for (int r = 0; r < _tracks.Count; r++)
        {
            TimelineTrack track = _tracks[r];
            if (track.IsGroupHeader) continue;
            IReadOnlyList<TimelineKey> keys = track.Keyframes;
            for (int k = 0; k < keys.Count; k++)
                _selectedKeys.Add(new TimelineKeyId(track.Id, keys[k].Frame));
        }

        if (_selectedKeys.Count == before) return;
        Invalidate();
        KeySelectionChanged?.Invoke();
    }

    public void SetSelectedKeys(IEnumerable<TimelineKeyId> keys)
    {
        _selectedKeys.Clear();
        foreach (TimelineKeyId id in keys) _selectedKeys.Add(id);
        PruneSelection();
        Invalidate();
        KeySelectionChanged?.Invoke();
    }

    public float FrameToX(float frame) => GridRect.X + (frame - _scrollFrame) * PixelsPerFrame;

    public float XToFrame(float x) => _scrollFrame + (x - GridRect.X) / PixelsPerFrame;

    public int RowIndexAt(float y)
    {
        Rect body = BodyRect;
        if (y < body.Y || y >= body.Bottom) return -1;
        int row = (int)MathF.Floor((y - body.Y + _scrollY) / RowHeight);
        return row >= 0 && row < _tracks.Count ? row : -1;
    }

    public void ZoomAt(float viewX, float factor)
    {
        if (!float.IsFinite(factor) || factor <= 0f) return;
        float anchorFrame = XToFrame(viewX);
        float nextPpf = Math.Clamp(PixelsPerFrame * factor, MinPixelsPerFrame, MaxPixelsPerFrame);
        if (MathF.Abs(nextPpf - PixelsPerFrame) < 1e-4f) return;
        PixelsPerFrame = nextPpf;
        float gridX = GridRect.X;
        ScrollFrame = Math.Max(0f, anchorFrame - (viewX - gridX) / PixelsPerFrame);
    }

    public void EnsureFrameVisible(float frame)
    {
        Rect grid = GridRect;
        if (grid.Width <= 0f) return;
        float visibleFrames = grid.Width / PixelsPerFrame;
        float margin = Math.Min(2f, visibleFrames * 0.15f);
        if (frame < _scrollFrame + margin)
            ScrollFrame = Math.Max(0f, frame - margin);
        else if (frame > _scrollFrame + visibleFrames - margin)
            ScrollFrame = Math.Max(0f, frame - visibleFrames + margin);
    }

    // ── Layout ────────────────────────────────────────────────────────────────

    protected override Size MeasureCore(Size available)
    {
        float w = float.IsPositiveInfinity(available.Width) ? 560f : available.Width;
        float naturalH = HeaderHeight + Math.Max(3, _tracks.Count) * RowHeight;
        float h = float.IsPositiveInfinity(available.Height) ? Math.Min(240f, naturalH) : available.Height;
        return new Size(Math.Max(MinHeaderColumnWidth + 120f, w), Math.Max(HeaderHeight + RowHeight, h));
    }

    protected override void ArrangeCore(Rect finalRect) => ClampScroll();

    // ── Drawing ───────────────────────────────────────────────────────────────

    protected override void DrawCore(DrawContext ctx)
    {
        Theme t = ctx.Theme;
        Rect bounds = LayoutBounds;
        if (bounds.Width <= 0f || bounds.Height <= 0f) return;

        Rect headerBar = new(bounds.X, bounds.Y, bounds.Width, HeaderHeight);
        Rect labelHeader = new(bounds.X, bounds.Y, EffectiveHeaderWidth(bounds), HeaderHeight);
        Rect ruler = RulerRect;
        Rect body = BodyRect;
        Rect grid = GridRect;

        ctx.FillRect(bounds, t.Background);
        DrawHeader(ctx, t, headerBar, labelHeader, ruler);
        DrawTracks(ctx, t, body, grid);
        DrawPlayhead(ctx, t, ruler, grid);
        DrawMarquee(ctx, t, grid);
        DrawVerticalScrollbar(ctx, t, body);

        // Outer subtle frame and column divider.
        float divX = labelHeader.Right;
        SKColor divColor = _hoverSplitter || _dragMode == DragMode.HeaderResize ? t.Primary : t.Border;
        ctx.DrawLine(divX, bounds.Y, divX, bounds.Bottom, divColor, 1f, SKStrokeCap.Butt);
        ctx.DrawLine(bounds.X, headerBar.Bottom, bounds.Right, headerBar.Bottom, t.Border, 1f, SKStrokeCap.Butt);
    }

    private void DrawHeader(DrawContext ctx, Theme t, Rect headerBar, Rect labelHeader, Rect ruler)
    {
        ctx.FillRect(headerBar, t.Surface);

        // Track gutter title.
        var titleRect = new Rect(labelHeader.X + 8f, labelHeader.Y, Math.Max(0f, labelHeader.Width - 16f), labelHeader.Height);
        using (ctx.PushClip(labelHeader))
            ctx.DrawText("Tracks", titleRect, t.OnSurfaceMuted, t.FontSizeSmall, bold: true);

        if (ruler.Width <= 0f) return;

        using (ctx.PushClip(ruler))
        {
            // Shaded work area bar in ruler.
            if (TryGetWorkArea(out int ws, out int we))
            {
                float wx0 = Math.Max(ruler.X, FrameToX(ws));
                float wx1 = Math.Min(ruler.Right, FrameToX(we));
                if (wx1 > wx0)
                {
                    ctx.FillRect(new Rect(wx0, ruler.Y + 2f, wx1 - wx0, ruler.Height - 4f), t.Primary.WithAlpha(0.18f));
                    ctx.DrawLine(wx0, ruler.Y + 2f, wx1, ruler.Y + 2f, t.Primary.WithAlpha(0.65f), 2f, SKStrokeCap.Butt);
                }
            }

            // Duration end marker shading.
            float endX = FrameToX(TotalFrames);
            if (endX < ruler.Right)
                ctx.FillRect(new Rect(Math.Max(ruler.X, endX), ruler.Y, ruler.Right - Math.Max(ruler.X, endX), ruler.Height), t.Background.WithAlpha(0.35f));

            ComputeTickSteps(out int majorStep, out int minorStep);
            int firstFrame = Math.Max(0, (int)MathF.Floor(_scrollFrame));
            int lastFrame = (int)MathF.Ceiling(_scrollFrame + ruler.Width / PixelsPerFrame) + 1;

            int firstMinor = (firstFrame / minorStep) * minorStep;
            for (int f = firstMinor; f <= lastFrame; f += minorStep)
            {
                if (f < 0) continue;
                float x = MathF.Floor(FrameToX(f)) + 0.5f;
                if (x < ruler.X - 1f || x > ruler.Right + 1f) continue;

                bool isMajor = f % majorStep == 0;
                float tickTop = isMajor ? ruler.Y + ruler.Height * 0.48f : ruler.Y + ruler.Height * 0.72f;
                ctx.DrawLine(x, tickTop, x, ruler.Bottom, isMajor ? t.OnSurfaceMuted : t.Border, 1f, SKStrokeCap.Butt);

                if (isMajor)
                {
                    string label = GetTickLabel(f);
                    var lblRect = new Rect(x + 3f, ruler.Y + 1f, 64f, ruler.Height * 0.6f);
                    ctx.DrawText(label, lblRect, t.OnSurfaceMuted, Math.Max(9f, t.FontSizeSmall - 1f));
                }
            }
        }
    }

    private void DrawTracks(DrawContext ctx, Theme t, Rect body, Rect grid)
    {
        if (body.Height <= 0f) return;

        using (ctx.PushClip(body))
        {
            if (_tracks.Count == 0)
            {
                var emptyRect = new Rect(body.X + 12f, body.Y + 8f, Math.Max(0f, body.Width - 24f), RowHeight);
                ctx.DrawText(EmptyText, emptyRect, t.OnSurfaceMuted, t.FontSizeSmall);
                return;
            }

            float headerW = EffectiveHeaderWidth(LayoutBounds);
            int firstRow = Math.Max(0, (int)MathF.Floor(_scrollY / RowHeight));
            int lastRow = Math.Min(_tracks.Count - 1, (int)MathF.Ceiling((_scrollY + body.Height) / RowHeight));

            // Vertical frame grid lines behind rows.
            using (ctx.PushClip(grid))
            {
                // Beyond clip duration subtle shading.
                float endX = FrameToX(TotalFrames);
                if (endX < grid.Right)
                    ctx.FillRect(new Rect(Math.Max(grid.X, endX), grid.Y, grid.Right - Math.Max(grid.X, endX), grid.Height), t.Surface.WithAlpha(0.45f));

                if (TryGetWorkArea(out int ws, out int we))
                {
                    float wx0 = Math.Max(grid.X, FrameToX(ws));
                    float wx1 = Math.Min(grid.Right, FrameToX(we));
                    if (wx1 > wx0)
                        ctx.FillRect(new Rect(wx0, grid.Y, wx1 - wx0, grid.Height), t.Primary.WithAlpha(0.04f));
                }

                ComputeTickSteps(out int majorStep, out int minorStep);
                int firstFrame = Math.Max(0, (int)MathF.Floor(_scrollFrame));
                int lastFrame = (int)MathF.Ceiling(_scrollFrame + grid.Width / PixelsPerFrame) + 1;
                int firstMinor = (firstFrame / minorStep) * minorStep;
                SKColor majorLine = t.Border.WithAlpha(0.45f);
                SKColor minorLine = t.BorderSubtle.WithAlpha(0.55f);

                for (int f = firstMinor; f <= lastFrame; f += minorStep)
                {
                    if (f < 0) continue;
                    float x = MathF.Floor(FrameToX(f)) + 0.5f;
                    if (x < grid.X || x > grid.Right) continue;
                    ctx.DrawLine(x, grid.Y, x, grid.Bottom, f % majorStep == 0 ? majorLine : minorLine, 1f, SKStrokeCap.Butt);
                }

                if (endX >= grid.X && endX <= grid.Right)
                    ctx.DrawLine(endX, grid.Y, endX, grid.Bottom, t.Border, 1f, SKStrokeCap.Butt);
            }

            // Virtualized rows.
            for (int r = firstRow; r <= lastRow; r++)
            {
                TimelineTrack track = _tracks[r];
                float rowY = body.Y + r * RowHeight - _scrollY;
                var rowRect = new Rect(body.X, rowY, body.Width, RowHeight);
                var labelRect = new Rect(body.X, rowY, headerW, RowHeight);
                var laneRect = new Rect(grid.X, rowY, grid.Width, RowHeight);

                bool selected = track.Id != 0 && track.Id == SelectedTrackId;
                bool hovered = r == _hoverRow;

                if (track.IsGroupHeader)
                    ctx.FillRect(rowRect, selected ? t.Selection : t.Surface.WithAlpha(0.75f));
                else if (selected)
                    ctx.FillRect(rowRect, t.Selection);
                else if (hovered)
                    ctx.FillRect(rowRect, t.SurfaceHover.WithAlpha(0.45f));
                else if ((r & 1) == 1)
                    ctx.FillRect(rowRect, t.Surface.WithAlpha(0.3f));

                ctx.DrawLine(body.X, rowRect.Bottom, body.Right, rowRect.Bottom, t.BorderSubtle, 1f, SKStrokeCap.Butt);

                // Track label column.
                using (ctx.PushClip(labelRect))
                    DrawTrackLabel(ctx, t, track, labelRect, hovered);

                // Track keyframe lane.
                if (laneRect.Width > 0f)
                {
                    using (ctx.PushClip(laneRect))
                        DrawTrackKeyframes(ctx, t, track, laneRect);
                }
            }
        }
    }

    private void DrawTrackLabel(DrawContext ctx, Theme t, TimelineTrack track, Rect labelRect, bool hovered)
    {
        float x = labelRect.X + 8f + track.Indent * 14f;
        float cy = labelRect.CenterY;

        if (track.IsGroupHeader)
        {
            ctx.DrawChevron(x + 4f, cy, 3.5f, pointUp: !track.IsExpanded, t.OnSurfaceMuted, 1.4f);
            x += 14f;
        }
        else if (track.AccentColor is { } accent)
        {
            ctx.FillCircle(x + 3f, cy, 3f, track.IsMuted ? t.OnSurfaceMuted.WithAlpha(0.45f) : accent);
            x += 10f;
        }

        float rightLimit = track.IsGroupHeader ? labelRect.Right - 6f : labelRect.Right - MuteButtonWidth - 4f;
        var textRect = new Rect(x, labelRect.Y, Math.Max(0f, rightLimit - x), labelRect.Height);
        SKColor textColor = track.IsMuted ? t.OnSurfaceMuted : t.OnSurface;
        ctx.DrawText(track.Label, textRect, textColor, t.FontSizeSmall, bold: track.IsGroupHeader);

        if (!track.IsGroupHeader)
        {
            Rect muteRect = MuteRectFor(labelRect);
            if (hovered && _hoverMute)
                ctx.FillRoundRect(muteRect, t.CornerRadiusSmall, t.SurfaceHover);

            // Compact mute/active indicator dot (filled = active, hollow = muted).
            float mx = muteRect.CenterX;
            float my = muteRect.CenterY;
            if (track.IsMuted)
                ctx.StrokeCircle(mx, my, 3.5f, t.OnSurfaceMuted, 1.3f);
            else
                ctx.FillCircle(mx, my, 3.5f, t.Primary);
        }
    }

    private void DrawTrackKeyframes(DrawContext ctx, Theme t, TimelineTrack track, Rect laneRect)
    {
        IReadOnlyList<TimelineKey> keys = track.Keyframes;
        if (keys.Count == 0) return;

        float cy = laneRect.CenterY;
        float radius = track.IsGroupHeader ? KeyRadius - 1f : KeyRadius;

        for (int i = 0; i < keys.Count; i++)
        {
            TimelineKey key = keys[i];
            var keyId = new TimelineKeyId(track.Id, key.Frame);
            bool selected = !track.IsGroupHeader && _selectedKeys.Contains(keyId);
            int displayFrame = selected && _dragMode == DragMode.Keys ? key.Frame + _dragDeltaFrames : key.Frame;
            float cx = FrameToX(displayFrame);
            if (cx < laneRect.X - KeyRadius - 2f || cx > laneRect.Right + KeyRadius + 2f) continue;

            bool hovered = !track.IsGroupHeader && _hoverKey == keyId;
            SKColor fill;
            SKColor stroke;
            if (track.IsGroupHeader)
            {
                fill = t.OnSurfaceMuted.WithAlpha(0.55f);
                stroke = t.Background;
            }
            else if (selected)
            {
                fill = t.Primary;
                stroke = t.OnPrimary;
            }
            else if (hovered)
            {
                fill = t.PrimaryHover;
                stroke = t.OnPrimary;
            }
            else
            {
                fill = track.IsMuted ? t.OnSurfaceMuted.WithAlpha(0.45f) : (track.AccentColor ?? t.Warning);
                stroke = t.Background;
            }

            DrawKeyframeMarker(ctx, cx, cy, radius, key.Shape, fill, stroke);
        }
    }

    private static void DrawKeyframeMarker(DrawContext ctx, float cx, float cy, float radius, TimelineKeyShape shape, SKColor fill, SKColor stroke)
    {
        switch (shape)
        {
            case TimelineKeyShape.Square:
            {
                float s = radius * 0.9f;
                var rect = new Rect(cx - s, cy - s, s * 2f, s * 2f);
                ctx.FillRect(rect, fill);
                ctx.StrokeRoundRect(rect, 0f, stroke, 1f);
                break;
            }
            case TimelineKeyShape.Circle:
                ctx.FillCircle(cx, cy, radius * 0.95f, fill);
                ctx.StrokeCircle(cx, cy, radius * 0.95f, stroke, 1f);
                break;
            default:
            {
                float side = radius * 1.42f;
                float half = side * 0.5f;
                SKCanvas canvas = ctx.Canvas;
                canvas.Save();
                canvas.Translate(cx, cy);
                canvas.RotateDegrees(45f);
                var rect = new Rect(-half, -half, side, side);
                ctx.FillRect(rect, fill);
                ctx.StrokeRoundRect(rect, 0f, stroke, 1f);
                canvas.Restore();
                break;
            }
        }
    }

    private void DrawPlayhead(DrawContext ctx, Theme t, Rect ruler, Rect grid)
    {
        if (ruler.Width <= 0f) return;
        float x = FrameToX(_currentFrame);
        if (x < ruler.X - 6f || x > ruler.Right + 6f) return;

        using (ctx.PushClip(new Rect(ruler.X, ruler.Y, ruler.Width, LayoutBounds.Height)))
        {
            SKColor headColor = t.Danger;
            ctx.DrawLine(x, ruler.Bottom - 2f, x, grid.Bottom, headColor, 1.5f, SKStrokeCap.Butt);
            float hw = 5.5f;
            float top = ruler.Y + 3f;
            float mid = ruler.Bottom - 6f;
            ctx.FillRect(new Rect(x - hw, top, hw * 2f, mid - top), headColor);
            ctx.FillTriangle(x - hw, mid, x + hw, mid, x, ruler.Bottom, headColor);
        }
    }

    private void DrawMarquee(DrawContext ctx, Theme t, Rect grid)
    {
        if (_dragMode != DragMode.Marquee) return;
        Rect r = MarqueeRect();
        if (r.Width < 1f && r.Height < 1f) return;
        using (ctx.PushClip(grid))
        {
            ctx.FillRect(r, t.Selection);
            ctx.StrokeRoundRect(r, 0f, t.Primary, 1f);
        }
    }

    private void DrawVerticalScrollbar(DrawContext ctx, Theme t, Rect body)
    {
        float totalH = TotalTracksHeight;
        if (totalH <= body.Height || body.Height <= 0f) return;

        float sbW = t.ScrollbarSize;
        var trackRect = new Rect(body.Right - sbW, body.Y, sbW, body.Height);
        ctx.FillRect(trackRect, t.ScrollbarTrack);

        float maxScroll = Math.Max(1f, totalH - body.Height);
        float thumbH = Math.Max(t.ScrollbarMinThumb, body.Height * (body.Height / totalH));
        float thumbY = body.Y + (_scrollY / maxScroll) * (body.Height - thumbH);
        var thumbRect = new Rect(trackRect.X + 1f, thumbY, Math.Max(2f, sbW - 2f), thumbH);
        ctx.FillRoundRect(thumbRect, thumbRect.Width * 0.5f, _dragMode == DragMode.Scrollbar ? t.ScrollbarThumbActive : t.ScrollbarThumb);
    }

    // ── Input ─────────────────────────────────────────────────────────────────

    private bool IsTouch => Host?.PointerKind == PointerKind.Touch;

    private bool IsOnSplitter(float x, float dividerX) =>
        MathF.Abs(x - dividerX) <= (IsTouch ? TouchHitRadius : SplitterHitHalf);

    // Elsewhere a finger scrolls frames and tracks; the box selection is left to the mouse.
    protected internal override Axes TouchDragAt(float x, float y)
    {
        Rect bounds = LayoutBounds;
        bool drags = IsOnSplitter(x, bounds.X + EffectiveHeaderWidth(bounds))
                     || RulerRect.Contains(x, y)
                     || (GridRect.Contains(x, y) && HitTestKeyframe(x, y) is not null);
        return drags ? Axes.Horizontal : Axes.None;
    }

    public bool CanScroll(Axes axis) =>
        (axis & Axes.Horizontal) != 0 || ((axis & Axes.Vertical) != 0 && TotalTracksHeight > BodyRect.Height);

    bool ITouchScrollable.ScrollByTouch(float dx, float dy)
    {
        float frame = _scrollFrame;
        float y     = _scrollY;
        // A quick swipe must not carry the view far past the last frame.
        ScrollFrame = Math.Min(frame - dx / PixelsPerFrame, Math.Max(frame, TotalFrames));
        ScrollY     = Math.Min(y - dy, Math.Max(0f, TotalTracksHeight - BodyRect.Height));
        return _scrollFrame != frame || _scrollY != y;
    }

    void ITouchZoomable.ZoomByTouch(float x, float y, float factor, float dx, float dy)
    {
        ((ITouchScrollable)this).ScrollByTouch(dx, dy);
        ZoomAt(x, factor);
    }

    protected override void OnPointerPressed(PointerEventArgs e)
    {
        if (_dragMode == DragMode.Keys && e.Button == PointerButton.Right)
        {
            CancelKeyDrag();
            _swallowingRightUp = true;
            e.Handled = true;
            return;
        }

        Focus();
        Rect bounds = LayoutBounds;
        float divX = bounds.X + EffectiveHeaderWidth(bounds);
        Rect ruler = RulerRect;
        Rect body = BodyRect;
        Rect grid = GridRect;

        // Vertical scrollbar.
        if (e.Button == PointerButton.Left && TotalTracksHeight > body.Height && body.Contains(e.X, e.Y) && e.X >= body.Right - Theme.ScrollbarSize)
        {
            _dragMode = DragMode.Scrollbar;
            _dragStartY = e.Y;
            _dragStartScrollY = _scrollY;
            CapturePointer();
            e.Handled = true;
            return;
        }

        // Middle or right drag pans the grid.
        if (e.Button is PointerButton.Middle or PointerButton.Right && (grid.Contains(e.X, e.Y) || ruler.Contains(e.X, e.Y)))
        {
            _dragMode = DragMode.Pan;
            _panMoved = false;
            _dragStartX = e.X;
            _dragStartY = e.Y;
            _dragStartScrollFrame = _scrollFrame;
            _dragStartScrollY = _scrollY;
            Cursor = CursorShape.Move;
            CapturePointer();
            e.Handled = true;
            return;
        }

        if (e.Button != PointerButton.Left) return;

        // Column splitter resize.
        if (IsOnSplitter(e.X, divX))
        {
            _dragMode = DragMode.HeaderResize;
            _dragStartX = e.X;
            _dragStartHeaderWidth = HeaderColumnWidth;
            Cursor = CursorShape.ResizeHorizontal;
            CapturePointer();
            e.Handled = true;
            return;
        }

        // Time ruler scrubbing.
        if (ruler.Contains(e.X, e.Y))
        {
            _dragMode = DragMode.Scrub;
            CapturePointer();
            ScrubToX(e.X, snap: SnapToFrames && !e.Shift);
            e.Handled = true;
            return;
        }

        // Track header click (select track, expand/collapse group, or mute toggle).
        if (body.Contains(e.X, e.Y) && e.X < divX)
        {
            int row = RowIndexAt(e.Y);
            if (row >= 0)
            {
                TimelineTrack track = _tracks[row];
                SelectedTrackId = track.Id;
                if (track.IsGroupHeader)
                {
                    bool next = !track.IsExpanded;
                    track.IsExpanded = next;
                    Invalidate();
                    TrackExpandToggled?.Invoke(track.Id, next);
                }
                else
                {
                    float rowY = body.Y + row * RowHeight - _scrollY;
                    Rect muteRect = MuteRectFor(new Rect(body.X, rowY, EffectiveHeaderWidth(bounds), RowHeight));
                    if (muteRect.Contains(e.X, e.Y))
                    {
                        bool nextMuted = !track.IsMuted;
                        track.IsMuted = nextMuted;
                        Invalidate();
                        TrackMuteToggled?.Invoke(track.Id, nextMuted);
                    }
                }
            }

            e.Handled = true;
            return;
        }

        // Keyframe lane interaction.
        if (grid.Contains(e.X, e.Y))
        {
            int row = RowIndexAt(e.Y);
            if (row >= 0) SelectedTrackId = _tracks[row].Id;

            if (HitTestKeyframe(e.X, e.Y) is { } hitKey)
            {
                if (e.Ctrl)
                {
                    if (!_selectedKeys.Add(hitKey)) _selectedKeys.Remove(hitKey);
                    KeySelectionChanged?.Invoke();
                    Invalidate();
                }
                else if (e.Shift)
                {
                    _selectedKeys.Add(hitKey);
                    KeySelectionChanged?.Invoke();
                    Invalidate();
                }
                else
                {
                    if (!_selectedKeys.Contains(hitKey))
                    {
                        _selectedKeys.Clear();
                        _selectedKeys.Add(hitKey);
                        KeySelectionChanged?.Invoke();
                        Invalidate();
                    }

                    BeginKeyDrag(e.X);
                }

                e.Handled = true;
                return;
            }

            // Double-click on empty track lane inserts/triggers track action.
            if (e.ClickCount >= 2 && row >= 0 && !_tracks[row].IsGroupHeader)
            {
                int frame = Math.Clamp((int)MathF.Round(XToFrame(e.X)), 0, TotalFrames);
                TrackDoubleClicked?.Invoke(_tracks[row].Id, frame);
                e.Handled = true;
                return;
            }

            // Marquee box selection.
            _marqueeBaseKeys.Clear();
            if (e.Shift)
            {
                foreach (TimelineKeyId id in _selectedKeys) _marqueeBaseKeys.Add(id);
            }
            else if (_selectedKeys.Count > 0)
            {
                _selectedKeys.Clear();
                KeySelectionChanged?.Invoke();
            }

            _dragMode = DragMode.Marquee;
            _dragStartX = e.X;
            _dragStartY = e.Y;
            _marqueeCurrentX = e.X;
            _marqueeCurrentY = e.Y;
            CapturePointer();
            Invalidate();
            e.Handled = true;
        }
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        switch (_dragMode)
        {
            case DragMode.Scrub:
                ScrubToX(e.X, snap: SnapToFrames && !e.Shift);
                e.Handled = true;
                return;

            case DragMode.HeaderResize:
                HeaderColumnWidth = _dragStartHeaderWidth + (e.X - _dragStartX);
                e.Handled = true;
                return;

            case DragMode.Scrollbar:
            {
                Rect body = BodyRect;
                float totalH = TotalTracksHeight;
                float maxScroll = Math.Max(0f, totalH - body.Height);
                float thumbH = Math.Max(Theme.ScrollbarMinThumb, body.Height * (body.Height / Math.Max(1f, totalH)));
                float trackSpan = Math.Max(1f, body.Height - thumbH);
                ScrollY = _dragStartScrollY + (e.Y - _dragStartY) * (maxScroll / trackSpan);
                e.Handled = true;
                return;
            }

            case DragMode.Pan:
            {
                float dx = e.X - _dragStartX;
                float dy = e.Y - _dragStartY;
                if (!_panMoved && MathF.Abs(dx) + MathF.Abs(dy) >= PanDragThreshold)
                    _panMoved = true;

                if (_panMoved)
                {
                    ScrollFrame = _dragStartScrollFrame - dx / PixelsPerFrame;
                    ScrollY = _dragStartScrollY - dy;
                }

                e.Handled = true;
                return;
            }

            case DragMode.Keys:
            {
                int rawDelta = (int)MathF.Round((e.X - _dragStartX) / PixelsPerFrame);
                int clampedDelta = Math.Max(_dragMinDeltaFrames, rawDelta);
                if (clampedDelta != _dragDeltaFrames)
                {
                    _dragDeltaFrames = clampedDelta;
                    Invalidate();
                }

                e.Handled = true;
                return;
            }

            case DragMode.Marquee:
                _marqueeCurrentX = e.X;
                _marqueeCurrentY = e.Y;
                UpdateMarqueeSelection();
                Invalidate();
                e.Handled = true;
                return;
        }

        UpdateHover(e.X, e.Y);
    }

    protected override void OnPointerReleased(PointerEventArgs e)
    {
        if (e.Button == PointerButton.Right && _swallowingRightUp)
        {
            _swallowingRightUp = false;
            e.Handled = true;
            return;
        }

        if (_dragMode == DragMode.None) return;

        DragMode finished = _dragMode;
        _dragMode = DragMode.None;
        ReleasePointerCapture();
        Cursor = CursorShape.Arrow;

        switch (finished)
        {
            case DragMode.Scrub:
                ScrubEnded?.Invoke();
                break;

            case DragMode.Keys:
                CommitKeyDrag();
                break;

            case DragMode.Pan:
                if (e.Button == PointerButton.Right && !_panMoved)
                {
                    int row = RowIndexAt(e.Y);
                    int trackId = row >= 0 && !_tracks[row].IsGroupHeader ? _tracks[row].Id : 0;
                    int frame = Math.Clamp((int)MathF.Round(XToFrame(e.X)), 0, TotalFrames);
                    ContextMenuRequested?.Invoke(trackId, frame, e.WindowX, e.WindowY);
                }
                break;

            case DragMode.Marquee:
                Invalidate();
                break;
        }

        UpdateHover(e.X, e.Y);
        e.Handled = true;
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        if (_dragMode != DragMode.None) return;
        bool changed = _hoverKey is not null || _hoverRow != -1 || _hoverMute || _hoverSplitter;
        _hoverKey = null;
        _hoverRow = -1;
        _hoverMute = false;
        _hoverSplitter = false;
        Cursor = CursorShape.Arrow;
        if (changed) Invalidate();
    }

    protected override void OnPointerCaptureLost()
    {
        if (_dragMode == DragMode.Keys) CancelKeyDrag();
        _dragMode = DragMode.None;
        Cursor = CursorShape.Arrow;
        Invalidate();
    }

    protected override void OnWheel(WheelEventArgs e)
    {
        if (e.Ctrl)
        {
            float factor = e.DeltaY > 0f ? 1.15f : 1f / 1.15f;
            ZoomAt(e.X, factor);
            e.Handled = true;
            return;
        }

        if (e.Shift || RulerRect.Contains(e.X, e.Y))
        {
            float delta = MathF.Abs(e.DeltaX) > 1e-3f ? e.DeltaX : -e.DeltaY;
            ScrollFrame = _scrollFrame + delta * Math.Max(2f, 36f / PixelsPerFrame);
            e.Handled = true;
            return;
        }

        if (MathF.Abs(e.DeltaX) > 1e-3f)
        {
            ScrollFrame = _scrollFrame + e.DeltaX * Math.Max(2f, 36f / PixelsPerFrame);
            e.Handled = true;
        }

        if (MathF.Abs(e.DeltaY) > 1e-3f)
        {
            float before = _scrollY;
            ScrollY = _scrollY - e.DeltaY * RowHeight * 2f;
            if (MathF.Abs(_scrollY - before) > 1e-3f) e.Handled = true;
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Left:
                CurrentFrame = _currentFrame - (e.Shift ? 10f : 1f);
                EnsureFrameVisible(_currentFrame);
                e.Handled = true;
                break;

            case Key.Right:
                CurrentFrame = _currentFrame + (e.Shift ? 10f : 1f);
                EnsureFrameVisible(_currentFrame);
                e.Handled = true;
                break;

            case Key.Home:
                CurrentFrame = WorkStartFrame ?? 0;
                EnsureFrameVisible(_currentFrame);
                e.Handled = true;
                break;

            case Key.End:
                CurrentFrame = WorkEndFrame ?? TotalFrames;
                EnsureFrameVisible(_currentFrame);
                e.Handled = true;
                break;

            case Key.Delete or Key.Backspace:
                if (_selectedKeys.Count > 0)
                {
                    DeleteSelectedRequested?.Invoke();
                    e.Handled = true;
                }
                break;

            case Key.A when (e.Modifiers & KeyGesture.PrimaryModifier) != 0:
                SelectAllKeys();
                e.Handled = true;
                break;

            case Key.Escape when _dragMode == DragMode.Keys:
                CancelKeyDrag();
                e.Handled = true;
                break;
        }
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private Rect RulerRect
    {
        get
        {
            Rect b = LayoutBounds;
            float hw = EffectiveHeaderWidth(b);
            return new Rect(b.X + hw, b.Y, Math.Max(0f, b.Width - hw), HeaderHeight);
        }
    }

    private Rect BodyRect
    {
        get
        {
            Rect b = LayoutBounds;
            return new Rect(b.X, b.Y + HeaderHeight, b.Width, Math.Max(0f, b.Height - HeaderHeight));
        }
    }

    private Rect GridRect
    {
        get
        {
            Rect b = LayoutBounds;
            float hw = EffectiveHeaderWidth(b);
            float sb = TotalTracksHeight > Math.Max(0f, b.Height - HeaderHeight) ? Theme.ScrollbarSize : 0f;
            return new Rect(b.X + hw, b.Y + HeaderHeight, Math.Max(0f, b.Width - hw - sb), Math.Max(0f, b.Height - HeaderHeight));
        }
    }

    private float TotalTracksHeight => _tracks.Count * RowHeight;

    private float EffectiveHeaderWidth(Rect bounds) =>
        Math.Clamp(HeaderColumnWidth, MinHeaderColumnWidth, Math.Max(MinHeaderColumnWidth, bounds.Width - 60f));

    private static Rect MuteRectFor(Rect labelRect) =>
        new(labelRect.Right - MuteButtonWidth - 2f, labelRect.Y + 3f, MuteButtonWidth, Math.Max(0f, labelRect.Height - 6f));

    private float ClampFrame(float frame) =>
        float.IsFinite(frame) ? Math.Clamp(frame, 0f, TotalFrames) : 0f;

    private void ScrubToX(float x, bool snap)
    {
        float f = XToFrame(x);
        if (snap) f = MathF.Round(f);
        CurrentFrame = f;
    }

    private void BeginKeyDrag(float startX)
    {
        _dragInitialKeys.Clear();
        int minFrame = int.MaxValue;
        foreach (TimelineKeyId id in _selectedKeys)
        {
            _dragInitialKeys.Add(id);
            if (id.Frame < minFrame) minFrame = id.Frame;
        }

        _dragMinDeltaFrames = minFrame == int.MaxValue ? 0 : -minFrame;
        _dragDeltaFrames = 0;
        _dragStartX = startX;
        _dragMode = DragMode.Keys;
        Cursor = CursorShape.ResizeHorizontal;
        CapturePointer();
    }

    private void CommitKeyDrag()
    {
        int delta = _dragDeltaFrames;
        _dragDeltaFrames = 0;
        if (delta == 0 || _dragInitialKeys.Count == 0)
        {
            _dragInitialKeys.Clear();
            Invalidate();
            return;
        }

        _moveBuffer.Clear();
        _selectedKeys.Clear();
        for (int i = 0; i < _dragInitialKeys.Count; i++)
        {
            TimelineKeyId id = _dragInitialKeys[i];
            int toFrame = Math.Max(0, id.Frame + delta);
            _moveBuffer.Add(new TimelineKeyMove(id.TrackId, id.Frame, toFrame));
            _selectedKeys.Add(new TimelineKeyId(id.TrackId, toFrame));
        }

        _dragInitialKeys.Clear();
        Invalidate();
        KeyframesMoved?.Invoke(_moveBuffer);
        KeySelectionChanged?.Invoke();
    }

    private void CancelKeyDrag()
    {
        _dragMode = DragMode.None;
        _dragDeltaFrames = 0;
        _dragInitialKeys.Clear();
        ReleasePointerCapture();
        Cursor = CursorShape.Arrow;
        Invalidate();
    }

    private void UpdateMarqueeSelection()
    {
        Rect rect = MarqueeRect();
        Rect body = BodyRect;
        int beforeCount = _selectedKeys.Count;
        _selectedKeys.Clear();
        foreach (TimelineKeyId id in _marqueeBaseKeys) _selectedKeys.Add(id);

        for (int r = 0; r < _tracks.Count; r++)
        {
            TimelineTrack track = _tracks[r];
            if (track.IsGroupHeader) continue;
            float cy = body.Y + r * RowHeight - _scrollY + RowHeight * 0.5f;
            if (cy < rect.Y - KeyRadius || cy > rect.Bottom + KeyRadius) continue;

            IReadOnlyList<TimelineKey> keys = track.Keyframes;
            for (int k = 0; k < keys.Count; k++)
            {
                float cx = FrameToX(keys[k].Frame);
                if (cx >= rect.X - KeyRadius && cx <= rect.Right + KeyRadius)
                    _selectedKeys.Add(new TimelineKeyId(track.Id, keys[k].Frame));
            }
        }

        if (_selectedKeys.Count != beforeCount) KeySelectionChanged?.Invoke();
    }

    private Rect MarqueeRect()
    {
        float x0 = Math.Min(_dragStartX, _marqueeCurrentX);
        float y0 = Math.Min(_dragStartY, _marqueeCurrentY);
        float x1 = Math.Max(_dragStartX, _marqueeCurrentX);
        float y1 = Math.Max(_dragStartY, _marqueeCurrentY);
        return new Rect(x0, y0, x1 - x0, y1 - y0);
    }

    private TimelineKeyId? HitTestKeyframe(float x, float y)
    {
        int row = RowIndexAt(y);
        if (row < 0) return null;
        TimelineTrack track = _tracks[row];
        if (track.IsGroupHeader) return null;

        float radius = IsTouch ? TouchHitRadius : KeyHitRadius;
        float cy = BodyRect.Y + row * RowHeight - _scrollY + RowHeight * 0.5f;
        if (MathF.Abs(y - cy) > radius) return null;

        IReadOnlyList<TimelineKey> keys = track.Keyframes;
        TimelineKeyId? closest = null;
        float bestDist = radius;
        for (int i = 0; i < keys.Count; i++)
        {
            float cx = FrameToX(keys[i].Frame);
            float dist = MathF.Abs(x - cx);
            if (dist <= bestDist)
            {
                bestDist = dist;
                closest = new TimelineKeyId(track.Id, keys[i].Frame);
            }
        }

        return closest;
    }

    private void UpdateHover(float x, float y)
    {
        Rect bounds = LayoutBounds;
        float divX = bounds.X + EffectiveHeaderWidth(bounds);
        bool splitter = IsOnSplitter(x, divX);
        int row = RowIndexAt(y);
        bool mute = false;
        TimelineKeyId? key = null;

        if (!splitter && row >= 0)
        {
            if (x < divX && !_tracks[row].IsGroupHeader)
            {
                float rowY = BodyRect.Y + row * RowHeight - _scrollY;
                mute = MuteRectFor(new Rect(BodyRect.X, rowY, EffectiveHeaderWidth(bounds), RowHeight)).Contains(x, y);
            }
            else if (GridRect.Contains(x, y))
            {
                key = HitTestKeyframe(x, y);
            }
        }

        Cursor = splitter ? CursorShape.ResizeHorizontal
            : (RulerRect.Contains(x, y) || key is not null || mute || (row >= 0 && x < divX && _tracks[row].IsGroupHeader)) ? CursorShape.Hand
            : CursorShape.Arrow;

        if (splitter == _hoverSplitter && row == _hoverRow && mute == _hoverMute && key == _hoverKey) return;
        _hoverSplitter = splitter;
        _hoverRow = row;
        _hoverMute = mute;
        _hoverKey = key;
        Invalidate();
    }

    private void ComputeTickSteps(out int majorStep, out int minorStep)
    {
        const float minMajorPx = 56f;
        majorStep = 1;
        for (int scale = 1; scale <= 10000; scale *= 10)
        {
            for (int i = 0; i < StepSequence.Length; i++)
            {
                int candidate = StepSequence[i] * scale;
                if (candidate * PixelsPerFrame >= minMajorPx)
                {
                    majorStep = candidate;
                    minorStep = Math.Max(1, candidate >= 10 ? candidate / 5 : candidate >= 5 ? 1 : 1);
                    return;
                }
            }
        }

        majorStep = 1000;
        minorStep = 200;
    }

    private string GetTickLabel(int frame)
    {
        if (TimeFormat != _cachedLabelFormat || MathF.Abs(Fps - _cachedLabelFps) > 1e-4f)
        {
            _tickLabels.Clear();
            _cachedLabelFormat = TimeFormat;
            _cachedLabelFps = Fps;
        }

        if (_tickLabels.TryGetValue(frame, out string? cached)) return cached;

        string formatted = TimeFormat == TimelineTimeFormat.Seconds
            ? string.Create(CultureInfo.InvariantCulture, $"{frame / Fps:0.##}s")
            : frame.ToString(CultureInfo.InvariantCulture);

        if (_tickLabels.Count < MaxCachedTickLabels)
            _tickLabels[frame] = formatted;
        return formatted;
    }

    private bool TryGetWorkArea(out int start, out int end)
    {
        if (WorkStartFrame is null && WorkEndFrame is null)
        {
            start = 0;
            end = 0;
            return false;
        }

        start = Math.Clamp(WorkStartFrame ?? 0, 0, TotalFrames);
        end = Math.Clamp(WorkEndFrame ?? TotalFrames, 0, TotalFrames);
        if (start > end) (start, end) = (end, start);
        return end > start;
    }

    private void ClampScroll()
    {
        float maxY = Math.Max(0f, TotalTracksHeight - BodyRect.Height);
        _scrollY = Math.Clamp(_scrollY, 0f, maxY);
        _scrollFrame = Math.Max(0f, _scrollFrame);
    }

    private void PruneSelection()
    {
        if (_selectedKeys.Count == 0) return;
        bool changed = false;
        // Reuse _dragInitialKeys temporarily only when not dragging keys.
        if (_dragMode == DragMode.Keys) return;
        _dragInitialKeys.Clear();
        foreach (TimelineKeyId id in _selectedKeys)
        {
            if (!HasKey(id)) _dragInitialKeys.Add(id);
        }

        for (int i = 0; i < _dragInitialKeys.Count; i++)
        {
            if (_selectedKeys.Remove(_dragInitialKeys[i])) changed = true;
        }

        _dragInitialKeys.Clear();
        if (changed) KeySelectionChanged?.Invoke();
    }

    private bool HasKey(TimelineKeyId id)
    {
        for (int r = 0; r < _tracks.Count; r++)
        {
            TimelineTrack track = _tracks[r];
            if (track.IsGroupHeader || track.Id != id.TrackId) continue;
            IReadOnlyList<TimelineKey> keys = track.Keyframes;
            for (int k = 0; k < keys.Count; k++)
            {
                if (keys[k].Frame == id.Frame) return true;
            }

            return false;
        }

        return false;
    }
}
