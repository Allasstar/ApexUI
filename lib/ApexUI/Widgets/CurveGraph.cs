using System.Globalization;

namespace ApexUI.Widgets;

public enum CurveInterpolation
{
    Hold,
    Linear,
    CubicBezier,
    EaseIn,
    EaseOut,
    EaseInOut,
    Back,
    Bounce,
}

public readonly record struct CurvePoint(
    float Time,
    float Value,
    CurveInterpolation Interpolation = CurveInterpolation.Linear,
    float HandleOutX = 0.33f,
    float HandleOutY = 0.33f,
    float HandleInX = 0.67f,
    float HandleInY = 0.67f)
{
    public static (float OutX, float OutY, float InX, float InY) PresetHandles(CurveInterpolation interpolation) => interpolation switch
    {
        CurveInterpolation.EaseIn => (0.42f, 0.0f, 1.0f, 1.0f),
        CurveInterpolation.EaseOut => (0.0f, 0.0f, 0.58f, 1.0f),
        CurveInterpolation.EaseInOut => (0.42f, 0.0f, 0.58f, 1.0f),
        CurveInterpolation.Back => (0.34f, 1.56f, 0.64f, 1.0f),
        _ => (0.33f, 0.33f, 0.67f, 0.67f),
    };

    public static float EvaluateEasing(
        CurveInterpolation interpolation,
        float handleOutX,
        float handleOutY,
        float handleInX,
        float handleInY,
        float t)
    {
        if (t <= 0f) return 0f;
        if (t >= 1f) return 1f;

        return interpolation switch
        {
            CurveInterpolation.Hold => 0f,
            CurveInterpolation.Linear => t,
            CurveInterpolation.EaseIn => SolveCubic(0.42f, 0f, 1f, 1f, t),
            CurveInterpolation.EaseOut => SolveCubic(0f, 0f, 0.58f, 1f, t),
            CurveInterpolation.EaseInOut => SolveCubic(0.42f, 0f, 0.58f, 1f, t),
            CurveInterpolation.Back => EvaluateBackOut(t),
            CurveInterpolation.Bounce => EvaluateBounceOut(t),
            CurveInterpolation.CubicBezier => SolveCubic(
                Math.Clamp(handleOutX, 0f, 1f),
                handleOutY,
                Math.Clamp(handleInX, 0f, 1f),
                handleInY,
                t),
            _ => t,
        };
    }

    private static float SolveCubic(float x1, float y1, float x2, float y2, float x)
    {
        if (MathF.Abs(x1 - y1) < 1e-6f && MathF.Abs(x2 - y2) < 1e-6f) return x;

        float u = x;
        for (int i = 0; i < 4; i++)
        {
            float cx = SampleBezier(x1, x2, u) - x;
            float dx = SampleBezierDerivative(x1, x2, u);
            if (MathF.Abs(cx) < 1e-5f) return SampleBezier(y1, y2, u);
            if (MathF.Abs(dx) < 1e-5f) break;
            u = Math.Clamp(u - cx / dx, 0f, 1f);
        }

        if (MathF.Abs(SampleBezier(x1, x2, u) - x) > 1e-4f)
        {
            float lo = 0f;
            float hi = 1f;
            u = x;
            for (int i = 0; i < 10; i++)
            {
                float midX = SampleBezier(x1, x2, u);
                if (MathF.Abs(midX - x) < 1e-5f) break;
                if (midX < x) lo = u;
                else hi = u;
                u = (lo + hi) * 0.5f;
            }
        }

        return SampleBezier(y1, y2, u);
    }

    private static float SampleBezier(float p1, float p2, float u)
    {
        float inv = 1f - u;
        return (3f * inv * inv * p1 + 3f * inv * u * p2 + u * u) * u;
    }

    private static float SampleBezierDerivative(float p1, float p2, float u)
    {
        float inv = 1f - u;
        return 3f * inv * inv * p1 + 6f * inv * u * (p2 - p1) + 3f * u * u * (1f - p2);
    }

    private static float EvaluateBackOut(float t)
    {
        const float c1 = 1.70158f;
        const float c3 = c1 + 1f;
        float d = t - 1f;
        return 1f + c3 * d * d * d + c1 * d * d;
    }

    private static float EvaluateBounceOut(float t)
    {
        const float n1 = 7.5625f;
        const float d1 = 2.75f;
        if (t < 1f / d1) return n1 * t * t;
        if (t < 2f / d1)
        {
            float d = t - 1.5f / d1;
            return n1 * d * d + 0.75f;
        }

        if (t < 2.5f / d1)
        {
            float d = t - 2.25f / d1;
            return n1 * d * d + 0.9375f;
        }

        float tail = t - 2.625f / d1;
        return n1 * tail * tail + 0.984375f;
    }
}

public sealed class CurveSeries
{
    public int Id { get; init; }

    public string Label { get; set; } = "";

    public SKColor Color { get; set; } = new(0x60, 0xA5, 0xFA);

    public bool IsVisible { get; set; } = true;

    public bool IsReadOnly { get; set; }

    public IReadOnlyList<CurvePoint> Points { get; set; } = [];
}

public readonly record struct CurvePointId(int SeriesId, int PointIndex);

public readonly record struct CurvePointMove(
    int SeriesId,
    int PointIndex,
    float FromTime,
    float ToTime,
    float FromValue,
    float ToValue);

public readonly record struct CurveTangentChange(
    int SeriesId,
    int LeftPointIndex,
    float HandleOutX,
    float HandleOutY,
    float HandleInX,
    float HandleInY);

public sealed class CurveGraph : Widget, ITouchScrollable, ITouchZoomable
{
    private const float PresetBarHeight = 26f;
    private const float TimeHeaderHeight = 22f;
    private const float ValueAxisWidth = 54f;
    private const float PointRadius = 4.5f;
    private const float PointHitRadius = 8f;
    private const float HandleRadius = 4f;
    private const float HandleHitRadius = 8f;
    private const float TouchHitRadius = 16f;
    private const float PanDragThreshold = 4f;
    private const float MinTimeSpan = 1f;
    private const float MaxTimeSpan = 100_000f;
    private const float MinValueSpan = 0.01f;
    private const float MaxValueSpan = 1_000_000f;
    private const int MaxCachedLabels = 512;

    private static readonly float[] StepMultipliers = [1f, 2f, 5f];

    private readonly record struct PresetChip(string Label, CurveInterpolation Kind);

    private static readonly PresetChip[] Presets =
    [
        new("Linear", CurveInterpolation.Linear),
        new("Ease In", CurveInterpolation.EaseIn),
        new("Ease Out", CurveInterpolation.EaseOut),
        new("Ease In-Out", CurveInterpolation.EaseInOut),
        new("Back", CurveInterpolation.Back),
        new("Bounce", CurveInterpolation.Bounce),
        new("Hold", CurveInterpolation.Hold),
    ];

    private enum DragMode
    {
        None,
        Scrub,
        Points,
        HandleOut,
        HandleIn,
        Marquee,
        Pan,
    }

    private readonly record struct HandleTarget(int SeriesIndex, int LeftPointIndex, bool IsOut);

    private readonly HashSet<CurvePointId> _selected = [];
    private readonly HashSet<CurvePointId> _marqueeBase = [];
    private readonly List<CurvePointMove> _dragMoves = [];
    private readonly List<(int SeriesIndex, int PointIndex, float Time, float Value)> _dragInitialPoints = [];
    private readonly List<SKPath> _cachedSeriesPaths = [];
    private readonly Dictionary<long, string> _timeLabelCache = [];
    private readonly Dictionary<long, string> _valueLabelCache = [];
    private readonly Rect[] _presetChipRects = new Rect[Presets.Length];
    private Rect _fitButtonRect;

    private IReadOnlyList<CurveSeries> _series = [];
    private float _currentTime;
    private float _viewMinTime;
    private float _viewMaxTime = 60f;
    private float _viewMinValue;
    private float _viewMaxValue = 100f;
    private DragMode _dragMode;
    private bool _swallowingRightUp;
    private bool _panMoved;
    private float _dragStartX;
    private float _dragStartY;
    private float _dragStartViewMinTime;
    private float _dragStartViewMaxTime;
    private float _dragStartViewMinValue;
    private float _dragStartViewMaxValue;
    private float _dragDeltaTime;
    private float _dragDeltaValue;
    private float _marqueeCurrentX;
    private float _marqueeCurrentY;
    private HandleTarget _dragHandle;
    private float _dragHandleOutX;
    private float _dragHandleOutY;
    private float _dragHandleInX;
    private float _dragHandleInY;
    private CurvePointId? _hoverPoint;
    private HandleTarget? _hoverHandle;
    private int _hoverPreset = -1;
    private bool _hoverFit;
    private float _cachedTimeStep = -1f;
    private float _cachedValueStep = -1f;
    private int _pathVersion = 1;
    private int _builtPathVersion = -1;
    private Rect _builtPlotRect;
    private float _builtMinT;
    private float _builtMaxT;
    private float _builtMinV;
    private float _builtMaxV;

    public CurveGraph()
    {
        Focusable = true;
    }

    public float MinTime
    {
        get;
        set
        {
            float next = float.IsFinite(value) ? value : 0f;
            if (MathF.Abs(field - next) < 1e-4f) return;
            field = next;
            if (MaxTime < field + 1f) MaxTime = field + 1f;
            InvalidateCurves();
        }
    }

    public float MaxTime
    {
        get;
        set
        {
            float next = float.IsFinite(value) ? MathF.Max(MinTime + 1f, value) : 60f;
            if (MathF.Abs(field - next) < 1e-4f) return;
            field = next;
            if (_currentTime > field) _currentTime = field;
            InvalidateCurves();
        }
    } = 60f;

    public float ViewMinTime => _viewMinTime;

    public float ViewMaxTime => _viewMaxTime;

    public float ViewMinValue => _viewMinValue;

    public float ViewMaxValue => _viewMaxValue;

    public float CurrentTime
    {
        get => _currentTime;
        set
        {
            float clamped = Math.Clamp(float.IsFinite(value) ? value : 0f, MinTime, MaxTime);
            if (MathF.Abs(_currentTime - clamped) < 1e-4f) return;
            _currentTime = clamped;
            Invalidate();
            CurrentTimeChanged?.Invoke(_currentTime);
        }
    }

    public bool ShowPlayhead
    {
        get;
        set => SetRenderProperty(ref field, value);
    } = true;

    public bool ShowTimeHeader
    {
        get;
        set
        {
            if (field == value) return;
            field = value;
            InvalidateCurves();
        }
    } = true;

    public bool ShowPresets
    {
        get;
        set
        {
            if (field == value) return;
            field = value;
            InvalidateCurves();
        }
    } = true;

    public bool SnapTimeToIntegers
    {
        get;
        set => SetRenderProperty(ref field, value);
    } = true;

    public string EmptyText
    {
        get;
        set => SetRenderProperty(ref field, value ?? "");
    } = "No curves to edit";

    public IReadOnlyList<CurveSeries> Series => _series;

    public IReadOnlyCollection<CurvePointId> SelectedPoints => _selected;

    public int SelectedPointCount => _selected.Count;

    public event Action<float>? CurrentTimeChanged;

    public event Action? ScrubEnded;

    public event Action? SelectionChanged;

    public event Action<IReadOnlyList<CurvePointMove>>? PointsMoved;

    public event Action<CurveTangentChange>? TangentChanged;

    public event Action<CurveInterpolation>? PresetSelected;

    public event Action<int, float, float>? PointAddRequested;

    public event Action? DeleteSelectedRequested;

    public event Action<float, float, float, float>? ContextMenuRequested;

    public void SetSeries(IReadOnlyList<CurveSeries> series)
    {
        _series = series ?? [];
        PruneSelection();
        InvalidateCurves();
    }

    public void SetCurrentTime(float time)
    {
        float clamped = Math.Clamp(float.IsFinite(time) ? time : 0f, MinTime, MaxTime);
        if (MathF.Abs(_currentTime - clamped) < 1e-4f) return;
        _currentTime = clamped;
        Invalidate();
    }

    public void SetViewRange(float minTime, float maxTime, float minValue, float maxValue)
    {
        if (!float.IsFinite(minTime) || !float.IsFinite(maxTime) || !float.IsFinite(minValue) || !float.IsFinite(maxValue)) return;
        if (maxTime - minTime < MinTimeSpan) maxTime = minTime + MinTimeSpan;
        if (maxValue - minValue < MinValueSpan)
        {
            float mid = (minValue + maxValue) * 0.5f;
            minValue = mid - 0.5f;
            maxValue = mid + 0.5f;
        }

        _viewMinTime = minTime;
        _viewMaxTime = maxTime;
        _viewMinValue = minValue;
        _viewMaxValue = maxValue;
        InvalidateCurves();
    }

    public void FitView(float paddingFraction = 0.12f)
    {
        float minT = float.PositiveInfinity;
        float maxT = float.NegativeInfinity;
        float minV = float.PositiveInfinity;
        float maxV = float.NegativeInfinity;
        bool hasAny = false;

        for (int s = 0; s < _series.Count; s++)
        {
            CurveSeries series = _series[s];
            if (!series.IsVisible) continue;
            IReadOnlyList<CurvePoint> pts = series.Points;
            for (int i = 0; i < pts.Count; i++)
            {
                CurvePoint p = pts[i];
                if (p.Time < minT) minT = p.Time;
                if (p.Time > maxT) maxT = p.Time;
                if (p.Value < minV) minV = p.Value;
                if (p.Value > maxV) maxV = p.Value;
                hasAny = true;
            }
        }

        if (!hasAny)
        {
            SetViewRange(MinTime, MaxTime, 0f, 100f);
            return;
        }

        float pad = Math.Clamp(paddingFraction, 0.02f, 0.45f);
        float tSpan = maxT - minT;
        if (tSpan < MinTimeSpan)
        {
            minT = MathF.Min(minT, MinTime);
            maxT = MathF.Max(maxT, MaxTime);
            tSpan = MathF.Max(MinTimeSpan, maxT - minT);
        }

        float vSpan = maxV - minV;
        if (vSpan < 1e-3f)
        {
            float margin = MathF.Max(10f, MathF.Abs(minV) * 0.2f);
            minV -= margin;
            maxV += margin;
        }
        else
        {
            float vPad = vSpan * pad;
            minV -= vPad;
            maxV += vPad;
        }

        float tPad = tSpan * (pad * 0.6f);
        SetViewRange(minT - tPad, maxT + tPad, minV, maxV);
    }

    public bool IsPointSelected(CurvePointId id) => _selected.Contains(id);

    public void SelectPoint(CurvePointId id, bool additive = false)
    {
        bool changed = false;
        if (!additive)
        {
            if (_selected.Count == 1 && _selected.Contains(id)) return;
            _selected.Clear();
            changed = true;
        }

        if (_selected.Add(id)) changed = true;
        if (changed)
        {
            Invalidate();
            SelectionChanged?.Invoke();
        }
    }

    public void ClearSelection()
    {
        if (_selected.Count == 0) return;
        _selected.Clear();
        Invalidate();
        SelectionChanged?.Invoke();
    }

    protected override void OnDetached()
    {
        base.OnDetached();
        DisposeCachedPaths();
    }

    // ── Layout ────────────────────────────────────────────────────────────────

    private Rect PresetBarRect
    {
        get
        {
            Rect b = LayoutBounds;
            return ShowPresets ? new Rect(b.X, b.Y, b.Width, MathF.Min(PresetBarHeight, b.Height)) : default;
        }
    }

    private Rect TimeHeaderRect
    {
        get
        {
            Rect b = LayoutBounds;
            float top = b.Y + (ShowPresets ? PresetBarHeight : 0f);
            float h = ShowTimeHeader ? MathF.Min(TimeHeaderHeight, MathF.Max(0f, b.Bottom - top)) : 0f;
            float x = b.X + ValueAxisWidth;
            return new Rect(x, top, MathF.Max(0f, b.Right - x), h);
        }
    }

    private Rect ValueAxisRect
    {
        get
        {
            Rect b = LayoutBounds;
            float top = b.Y + (ShowPresets ? PresetBarHeight : 0f) + (ShowTimeHeader ? TimeHeaderHeight : 0f);
            return new Rect(b.X, top, MathF.Min(ValueAxisWidth, b.Width), MathF.Max(0f, b.Bottom - top));
        }
    }

    private Rect PlotRect
    {
        get
        {
            Rect b = LayoutBounds;
            float top = b.Y + (ShowPresets ? PresetBarHeight : 0f) + (ShowTimeHeader ? TimeHeaderHeight : 0f);
            float x = b.X + ValueAxisWidth;
            return new Rect(x, top, MathF.Max(0f, b.Right - x), MathF.Max(0f, b.Bottom - top));
        }
    }

    public float TimeToX(float time)
    {
        Rect p = PlotRect;
        float span = MathF.Max(1e-5f, _viewMaxTime - _viewMinTime);
        return p.X + (time - _viewMinTime) / span * p.Width;
    }

    public float ValueToY(float value)
    {
        Rect p = PlotRect;
        float span = MathF.Max(1e-5f, _viewMaxValue - _viewMinValue);
        return p.Bottom - (value - _viewMinValue) / span * p.Height;
    }

    public float XToTime(float x)
    {
        Rect p = PlotRect;
        if (p.Width <= 1e-4f) return _viewMinTime;
        return _viewMinTime + (x - p.X) / p.Width * (_viewMaxTime - _viewMinTime);
    }

    public float YToValue(float y)
    {
        Rect p = PlotRect;
        if (p.Height <= 1e-4f) return _viewMinValue;
        return _viewMinValue + (p.Bottom - y) / p.Height * (_viewMaxValue - _viewMinValue);
    }

    protected override Size MeasureCore(Size available)
    {
        float w = float.IsPositiveInfinity(available.Width) ? 480f : available.Width;
        float h = float.IsPositiveInfinity(available.Height) ? 200f : available.Height;
        return new Size(MathF.Max(180f, w), MathF.Max(110f, h));
    }

    protected override void ArrangeCore(Rect bounds)
    {
        UpdatePresetChipRects();
    }

    private void UpdatePresetChipRects()
    {
        Rect bar = PresetBarRect;
        if (bar.Width <= 0f || bar.Height <= 0f)
        {
            for (int i = 0; i < _presetChipRects.Length; i++) _presetChipRects[i] = default;
            _fitButtonRect = default;
            return;
        }

        const float padX = 6f;
        const float gap = 4f;
        const float chipH = 18f;
        float y = bar.Y + (bar.Height - chipH) * 0.5f;
        float fitW = 34f;
        _fitButtonRect = new Rect(MathF.Max(bar.X + padX, bar.Right - padX - fitW), y, fitW, chipH);

        float x = bar.X + padX;
        float maxRight = _fitButtonRect.X - gap;
        for (int i = 0; i < Presets.Length; i++)
        {
            float w = MathF.Max(36f, Presets[i].Label.Length * 6.4f + 12f);
            if (x + w > maxRight)
            {
                _presetChipRects[i] = default;
                continue;
            }

            _presetChipRects[i] = new Rect(x, y, w, chipH);
            x += w + gap;
        }
    }

    // ── Drawing ───────────────────────────────────────────────────────────────

    protected override void DrawCore(DrawContext ctx)
    {
        Theme theme = ctx.Theme;
        Rect bounds = LayoutBounds;
        if (bounds.Width <= 1f || bounds.Height <= 1f) return;

        ctx.FillRect(bounds, theme.Background);

        if (ShowPresets) DrawPresetBar(ctx, theme);
        if (ShowTimeHeader) DrawTimeHeader(ctx, theme);
        DrawValueAxis(ctx, theme);
        DrawPlot(ctx, theme);
    }

    private void DrawPresetBar(DrawContext ctx, Theme theme)
    {
        Rect bar = PresetBarRect;
        if (bar.Width <= 0f || bar.Height <= 0f) return;

        ctx.FillRect(bar, theme.Surface);
        ctx.DrawLine(bar.X, bar.Bottom - 0.5f, bar.Right, bar.Bottom - 0.5f, theme.Border, 1f, SKStrokeCap.Butt);

        CurveInterpolation? activeKind = GetSelectedInterpolation();
        bool hasSelection = _selected.Count > 0;

        for (int i = 0; i < Presets.Length; i++)
        {
            Rect r = _presetChipRects[i];
            if (r.Width <= 0f) continue;

            bool isActive = activeKind == Presets[i].Kind;
            bool isHover = _hoverPreset == i && hasSelection;

            if (isActive)
                ctx.FillRoundRect(r, theme.CornerRadiusSmall, theme.Primary.WithAlpha(48));
            else if (isHover)
                ctx.FillRoundRect(r, theme.CornerRadiusSmall, theme.SurfaceHover);

            SKColor border = isActive ? theme.Primary : theme.BorderSubtle;
            ctx.StrokeRoundRect(r, theme.CornerRadiusSmall, border, 1f);

            SKColor textColor = isActive ? theme.Primary
                : hasSelection ? theme.OnSurface : theme.OnSurfaceMuted.WithAlpha(150);
            ctx.DrawText(Presets[i].Label, r, textColor, theme.FontSizeSmall - 1f, bold: isActive, align: SKTextAlign.Center);
        }

        if (_fitButtonRect.Width > 0f)
        {
            if (_hoverFit) ctx.FillRoundRect(_fitButtonRect, theme.CornerRadiusSmall, theme.SurfaceHover);
            ctx.StrokeRoundRect(_fitButtonRect, theme.CornerRadiusSmall, theme.BorderSubtle, 1f);
            ctx.DrawText("Fit", _fitButtonRect, theme.OnSurface, theme.FontSizeSmall - 1f, align: SKTextAlign.Center);
        }
    }

    private void DrawTimeHeader(DrawContext ctx, Theme theme)
    {
        Rect header = TimeHeaderRect;
        Rect corner = new(LayoutBounds.X, header.Y, ValueAxisWidth, header.Height);
        ctx.FillRect(corner, theme.Surface);
        ctx.FillRect(header, theme.Surface);
        ctx.DrawLine(LayoutBounds.X, header.Bottom - 0.5f, LayoutBounds.Right, header.Bottom - 0.5f, theme.Border, 1f, SKStrokeCap.Butt);
        ctx.DrawLine(header.X - 0.5f, header.Y, header.X - 0.5f, header.Bottom, theme.Border, 1f, SKStrokeCap.Butt);

        if (header.Width <= 1f || header.Height <= 1f) return;

        float step = ComputeNiceStep(_viewMaxTime - _viewMinTime, header.Width, 62f);
        float first = MathF.Floor(_viewMinTime / step) * step;

        using (ctx.PushClip(header))
        {
            for (float t = first; t <= _viewMaxTime + step * 0.5f; t += step)
            {
                float x = TimeToX(t);
                if (x < header.X - 24f || x > header.Right + 24f) continue;
                ctx.DrawLine(x, header.Bottom - 6f, x, header.Bottom, theme.OnSurfaceMuted, 1f, SKStrokeCap.Butt);
                string label = GetTimeLabel(t, step);
                ctx.DrawText(label, new Rect(x + 3f, header.Y + 1f, 52f, header.Height - 4f), theme.OnSurfaceMuted, theme.FontSizeSmall - 1f);
            }

            if (ShowPlayhead)
            {
                float px = TimeToX(_currentTime);
                if (px >= header.X - 6f && px <= header.Right + 6f)
                {
                    ctx.FillTriangle(px - 5f, header.Bottom - 8f, px + 5f, header.Bottom - 8f, px, header.Bottom, theme.Primary);
                }
            }
        }
    }

    private void DrawValueAxis(DrawContext ctx, Theme theme)
    {
        Rect axis = ValueAxisRect;
        if (axis.Width <= 1f || axis.Height <= 1f) return;

        ctx.FillRect(axis, theme.Surface);
        ctx.DrawLine(axis.Right - 0.5f, axis.Y, axis.Right - 0.5f, axis.Bottom, theme.Border, 1f, SKStrokeCap.Butt);

        float step = ComputeNiceStep(_viewMaxValue - _viewMinValue, axis.Height, 32f);
        float first = MathF.Floor(_viewMinValue / step) * step;

        using (ctx.PushClip(axis))
        {
            for (float v = first; v <= _viewMaxValue + step * 0.5f; v += step)
            {
                float y = ValueToY(v);
                if (y < axis.Y - 12f || y > axis.Bottom + 12f) continue;
                ctx.DrawLine(axis.Right - 4f, y, axis.Right, y, theme.OnSurfaceMuted, 1f, SKStrokeCap.Butt);
                string label = GetValueLabel(v, step);
                ctx.DrawText(label, new Rect(axis.X + 2f, y - 7f, axis.Width - 8f, 14f), theme.OnSurfaceMuted, theme.FontSizeSmall - 1f, align: SKTextAlign.Right);
            }
        }
    }

    private void DrawPlot(DrawContext ctx, Theme theme)
    {
        Rect plot = PlotRect;
        if (plot.Width <= 1f || plot.Height <= 1f) return;

        using (ctx.PushClip(plot))
        {
            // Shade out-of-range time regions subtly.
            float minX = TimeToX(MinTime);
            float maxX = TimeToX(MaxTime);
            SKColor dim = theme.Surface.WithAlpha(110);
            if (minX > plot.X)
                ctx.FillRect(new Rect(plot.X, plot.Y, MathF.Min(plot.Width, minX - plot.X), plot.Height), dim);
            if (maxX < plot.Right)
                ctx.FillRect(new Rect(MathF.Max(plot.X, maxX), plot.Y, plot.Right - MathF.Max(plot.X, maxX), plot.Height), dim);

            // Grid lines.
            float tStep = ComputeNiceStep(_viewMaxTime - _viewMinTime, plot.Width, 62f);
            float tFirst = MathF.Floor(_viewMinTime / tStep) * tStep;
            for (float t = tFirst; t <= _viewMaxTime + tStep * 0.5f; t += tStep)
            {
                float x = TimeToX(t);
                if (x < plot.X || x > plot.Right) continue;
                SKColor col = MathF.Abs(t) < 1e-3f ? theme.Border : theme.BorderSubtle.WithAlpha(130);
                ctx.DrawLine(x, plot.Y, x, plot.Bottom, col, 1f, SKStrokeCap.Butt);
            }

            float vStep = ComputeNiceStep(_viewMaxValue - _viewMinValue, plot.Height, 32f);
            float vFirst = MathF.Floor(_viewMinValue / vStep) * vStep;
            for (float v = vFirst; v <= _viewMaxValue + vStep * 0.5f; v += vStep)
            {
                float y = ValueToY(v);
                if (y < plot.Y || y > plot.Bottom) continue;
                SKColor col = MathF.Abs(v) < 1e-3f ? theme.Border : theme.BorderSubtle.WithAlpha(130);
                ctx.DrawLine(plot.X, y, plot.Right, y, col, 1f, SKStrokeCap.Butt);
            }

            if (!HasVisibleSeries())
            {
                if (!string.IsNullOrEmpty(EmptyText))
                    ctx.DrawText(EmptyText, plot, theme.OnSurfaceMuted, theme.FontSizeSmall, align: SKTextAlign.Center);
            }
            else
            {
                EnsureSeriesPaths(plot);

                // Draw splines.
                for (int s = 0; s < _series.Count && s < _cachedSeriesPaths.Count; s++)
                {
                    CurveSeries series = _series[s];
                    if (!series.IsVisible || series.Points.Count == 0) continue;
                    ctx.StrokePath(_cachedSeriesPaths[s], series.Color, 2f, SKStrokeCap.Round, SKStrokeJoin.Round);
                }

                // Draw tangent handles for selected points.
                DrawTangentHandles(ctx, theme);

                // Draw keyframe points.
                DrawPoints(ctx, theme);
            }

            // Playhead vertical line.
            if (ShowPlayhead)
            {
                float px = TimeToX(_currentTime);
                if (px >= plot.X - 1f && px <= plot.Right + 1f)
                    ctx.DrawLine(px, plot.Y, px, plot.Bottom, theme.Primary, 1.5f, SKStrokeCap.Butt);
            }

            // Marquee box.
            if (_dragMode == DragMode.Marquee)
            {
                Rect m = MarqueeRect();
                ctx.FillRect(m, theme.Primary.WithAlpha(36));
                ctx.StrokeRoundRect(m, 0f, theme.Primary, 1f);
            }
        }
    }

    private void DrawTangentHandles(DrawContext ctx, Theme theme)
    {
        for (int s = 0; s < _series.Count; s++)
        {
            CurveSeries series = _series[s];
            if (!series.IsVisible || series.IsReadOnly || series.Points.Count < 2) continue;

            for (int i = 0; i < series.Points.Count - 1; i++)
            {
                var leftId = new CurvePointId(series.Id, i);
                var rightId = new CurvePointId(series.Id, i + 1);
                bool leftSel = _selected.Contains(leftId);
                bool rightSel = _selected.Contains(rightId);
                if (!leftSel && !rightSel) continue;

                if (!TryGetSegmentHandleScreenPoints(s, i, out float x0, out float y0, out float hxOut, out float hyOut, out float hxIn, out float hyIn, out float x1, out float y1))
                    continue;

                SKColor armColor = theme.OnSurfaceMuted.WithAlpha(190);
                if (leftSel)
                {
                    bool active = (_dragMode == DragMode.HandleOut && _dragHandle.SeriesIndex == s && _dragHandle.LeftPointIndex == i)
                        || (_hoverHandle is { IsOut: true } h && h.SeriesIndex == s && h.LeftPointIndex == i);
                    ctx.DrawLine(x0, y0, hxOut, hyOut, active ? theme.Primary : armColor, active ? 1.5f : 1f, SKStrokeCap.Butt);
                    ctx.FillCircle(hxOut, hyOut, active ? HandleRadius + 1f : HandleRadius, active ? theme.Primary : theme.Surface);
                    ctx.StrokeCircle(hxOut, hyOut, active ? HandleRadius + 1f : HandleRadius, active ? theme.OnPrimary : series.Color, 1.5f);
                }

                if (rightSel)
                {
                    bool active = (_dragMode == DragMode.HandleIn && _dragHandle.SeriesIndex == s && _dragHandle.LeftPointIndex == i)
                        || (_hoverHandle is { IsOut: false } h && h.SeriesIndex == s && h.LeftPointIndex == i);
                    ctx.DrawLine(x1, y1, hxIn, hyIn, active ? theme.Primary : armColor, active ? 1.5f : 1f, SKStrokeCap.Butt);
                    ctx.FillCircle(hxIn, hyIn, active ? HandleRadius + 1f : HandleRadius, active ? theme.Primary : theme.Surface);
                    ctx.StrokeCircle(hxIn, hyIn, active ? HandleRadius + 1f : HandleRadius, active ? theme.OnPrimary : series.Color, 1.5f);
                }
            }
        }
    }

    private void DrawPoints(DrawContext ctx, Theme theme)
    {
        for (int s = 0; s < _series.Count; s++)
        {
            CurveSeries series = _series[s];
            if (!series.IsVisible) continue;
            IReadOnlyList<CurvePoint> pts = series.Points;
            for (int i = 0; i < pts.Count; i++)
            {
                var id = new CurvePointId(series.Id, i);
                CurvePoint pt = EffectivePoint(s, i);
                float x = TimeToX(pt.Time);
                float y = ValueToY(pt.Value);
                bool selected = _selected.Contains(id);
                bool hovered = _hoverPoint == id;
                float r = selected || hovered ? PointRadius + 1f : PointRadius;
                SKColor fill = selected ? theme.Primary : theme.Surface;
                SKColor stroke = selected ? theme.OnPrimary : series.Color;

                if (pt.Interpolation == CurveInterpolation.Hold)
                {
                    var sq = new Rect(x - r, y - r, r * 2f, r * 2f);
                    ctx.FillRect(sq, fill);
                    ctx.StrokeRoundRect(sq, 0f, stroke, 1.5f);
                }
                else
                {
                    ctx.FillCircle(x, y, r, fill);
                    ctx.StrokeCircle(x, y, r, stroke, 1.5f);
                }
            }
        }
    }

    // ── Path Caching ──────────────────────────────────────────────────────────

    private void EnsureSeriesPaths(Rect plot)
    {
        if (_builtPathVersion == _pathVersion
            && _builtPlotRect == plot
            && MathF.Abs(_builtMinT - _viewMinTime) < 1e-4f
            && MathF.Abs(_builtMaxT - _viewMaxTime) < 1e-4f
            && MathF.Abs(_builtMinV - _viewMinValue) < 1e-4f
            && MathF.Abs(_builtMaxV - _viewMaxValue) < 1e-4f
            && _cachedSeriesPaths.Count == _series.Count)
        {
            return;
        }

        DisposeCachedPaths();
        for (int s = 0; s < _series.Count; s++)
        {
            _cachedSeriesPaths.Add(BuildSeriesPath(s, plot));
        }

        _builtPathVersion = _pathVersion;
        _builtPlotRect = plot;
        _builtMinT = _viewMinTime;
        _builtMaxT = _viewMaxTime;
        _builtMinV = _viewMinValue;
        _builtMaxV = _viewMaxValue;
    }

    private SKPath BuildSeriesPath(int seriesIndex, Rect plot)
    {
        using var builder = new SKPathBuilder();
        CurveSeries series = _series[seriesIndex];
        int count = series.Points.Count;
        if (!series.IsVisible || count == 0) return builder.Detach();

        CurvePoint first = EffectivePoint(seriesIndex, 0);
        float firstX = TimeToX(first.Time);
        float firstY = ValueToY(first.Value);

        // Extend flat lead-in line to left edge of plot for visual clarity.
        if (firstX > plot.X)
        {
            builder.MoveTo(plot.X, firstY);
            builder.LineTo(firstX, firstY);
        }
        else
        {
            builder.MoveTo(firstX, firstY);
        }

        for (int i = 0; i < count - 1; i++)
        {
            CurvePoint p0 = EffectivePoint(seriesIndex, i);
            CurvePoint p1 = EffectivePoint(seriesIndex, i + 1);
            float x0 = TimeToX(p0.Time);
            float y0 = ValueToY(p0.Value);
            float x1 = TimeToX(p1.Time);
            float y1 = ValueToY(p1.Value);

            CurveInterpolation interp = EffectiveSegmentInterpolation(seriesIndex, i, p0.Interpolation);
            if (interp == CurveInterpolation.Hold)
            {
                builder.LineTo(x1, y0);
                builder.LineTo(x1, y1);
            }
            else if (interp == CurveInterpolation.Linear)
            {
                builder.LineTo(x1, y1);
            }
            else if (interp is CurveInterpolation.CubicBezier or CurveInterpolation.EaseIn or CurveInterpolation.EaseOut or CurveInterpolation.EaseInOut)
            {
                (float hOutX, float hOutY, float hInX, float hInY) = EffectiveSegmentHandles(seriesIndex, i, p0, p1);
                float dt = p1.Time - p0.Time;
                float dv = p1.Value - p0.Value;
                float cx1 = TimeToX(p0.Time + hOutX * dt);
                float cy1 = ValueToY(p0.Value + hOutY * dv);
                float cx2 = TimeToX(p0.Time + hInX * dt);
                float cy2 = ValueToY(p0.Value + hInY * dv);
                builder.CubicTo(cx1, cy1, cx2, cy2, x1, y1);
            }
            else
            {
                const int samples = 24;
                float dt = p1.Time - p0.Time;
                float dv = p1.Value - p0.Value;
                for (int k = 1; k <= samples; k++)
                {
                    float u = (float)k / samples;
                    float e = CurvePoint.EvaluateEasing(interp, p0.HandleOutX, p0.HandleOutY, p1.HandleInX, p1.HandleInY, u);
                    builder.LineTo(TimeToX(p0.Time + dt * u), ValueToY(p0.Value + dv * e));
                }
            }
        }

        CurvePoint last = EffectivePoint(seriesIndex, count - 1);
        float lastX = TimeToX(last.Time);
        float lastY = ValueToY(last.Value);
        if (lastX < plot.Right) builder.LineTo(plot.Right, lastY);

        return builder.Detach();
    }

    private void InvalidateCurves()
    {
        _pathVersion++;
        Invalidate();
    }

    private void DisposeCachedPaths()
    {
        for (int i = 0; i < _cachedSeriesPaths.Count; i++) _cachedSeriesPaths[i].Dispose();
        _cachedSeriesPaths.Clear();
    }

    // ── Pointer & Wheel & Keyboard Input ──────────────────────────────────────

    private bool IsTouch => Host?.PointerKind == PointerKind.Touch;

    // Elsewhere a finger pans; the box selection is left to the mouse.
    protected internal override Axes TouchDragAt(float x, float y)
    {
        if (ShowTimeHeader && TimeHeaderRect.Contains(x, y)) return Axes.Horizontal;
        bool drags = PlotRect.Contains(x, y) && (HitTestHandle(x, y) is not null || HitTestPoint(x, y) is not null);
        return drags ? Axes.Both : Axes.None;
    }

    bool ITouchScrollable.CanScroll(Axes axis) => true;

    bool ITouchScrollable.ScrollByTouch(float dx, float dy)
    {
        Rect plot = PlotRect;
        if (plot.Width <= 1f || plot.Height <= 1f) return false;
        float dt = -dx / plot.Width * (_viewMaxTime - _viewMinTime);
        float dv = dy / plot.Height * (_viewMaxValue - _viewMinValue);
        _viewMinTime  += dt;
        _viewMaxTime  += dt;
        _viewMinValue += dv;
        _viewMaxValue += dv;
        InvalidateCurves();
        return true;
    }

    void ITouchZoomable.ZoomByTouch(float x, float y, float factor, float dx, float dy)
    {
        ((ITouchScrollable)this).ScrollByTouch(dx, dy);
        ZoomView(x, y, 1f / factor, zoomX: true, zoomY: true);
    }

    protected override void OnPointerCaptureLost()
    {
        if (_dragMode != DragMode.None) CancelActiveDrag();
    }

    protected override void OnPointerPressed(PointerEventArgs e)
    {
        if (e.Button == PointerButton.Right)
        {
            if (_dragMode is DragMode.Points or DragMode.HandleOut or DragMode.HandleIn)
            {
                CancelActiveDrag();
                _swallowingRightUp = true;
                e.Handled = true;
                return;
            }

            if (PlotRect.Contains(e.X, e.Y))
            {
                BeginPan(e.X, e.Y);
                e.Handled = true;
            }

            return;
        }

        if (e.Button == PointerButton.Middle)
        {
            if (PlotRect.Contains(e.X, e.Y) || TimeHeaderRect.Contains(e.X, e.Y))
            {
                BeginPan(e.X, e.Y);
                e.Handled = true;
            }

            return;
        }

        if (e.Button != PointerButton.Left) return;

        Focus();

        // Preset bar buttons.
        if (ShowPresets && PresetBarRect.Contains(e.X, e.Y))
        {
            if (_fitButtonRect.Contains(e.X, e.Y))
            {
                FitView();
                e.Handled = true;
                return;
            }

            for (int i = 0; i < _presetChipRects.Length; i++)
            {
                if (_presetChipRects[i].Contains(e.X, e.Y))
                {
                    if (_selected.Count > 0) PresetSelected?.Invoke(Presets[i].Kind);
                    e.Handled = true;
                    return;
                }
            }

            e.Handled = true;
            return;
        }

        // Time header scrub.
        if (ShowTimeHeader && TimeHeaderRect.Contains(e.X, e.Y))
        {
            _dragMode = DragMode.Scrub;
            CapturePointer();
            ScrubToX(e.X, snap: SnapTimeToIntegers && !e.Shift);
            e.Handled = true;
            return;
        }

        Rect plot = PlotRect;
        if (!plot.Contains(e.X, e.Y)) return;

        // 1. Tangent handles have top hit priority so handles near points stay easy to grab.
        if (HitTestHandle(e.X, e.Y) is { } hitHandle)
        {
            BeginHandleDrag(hitHandle);
            e.Handled = true;
            return;
        }

        // 2. Keyframe points.
        if (HitTestPoint(e.X, e.Y) is { } hitPt)
        {
            if (e.Ctrl)
            {
                if (!_selected.Add(hitPt)) _selected.Remove(hitPt);
                SelectionChanged?.Invoke();
                Invalidate();
            }
            else if (e.Shift)
            {
                _selected.Add(hitPt);
                SelectionChanged?.Invoke();
                Invalidate();
            }
            else
            {
                if (!_selected.Contains(hitPt))
                {
                    _selected.Clear();
                    _selected.Add(hitPt);
                    SelectionChanged?.Invoke();
                    Invalidate();
                }

                BeginPointDrag(e.X, e.Y);
            }

            e.Handled = true;
            return;
        }

        // 3. Double-click adds a new point on nearest visible editable series.
        if (e.ClickCount >= 2)
        {
            float time = XToTime(e.X);
            if (SnapTimeToIntegers && !e.Shift) time = MathF.Round(time);
            time = Math.Clamp(time, MinTime, MaxTime);
            float value = YToValue(e.Y);
            int targetSeriesId = PickSeriesForInsert(e.X, e.Y);
            if (targetSeriesId != 0)
            {
                PointAddRequested?.Invoke(targetSeriesId, time, value);
                e.Handled = true;
                return;
            }
        }

        // 4. Marquee selection.
        _marqueeBase.Clear();
        if (e.Shift)
        {
            foreach (CurvePointId id in _selected) _marqueeBase.Add(id);
        }
        else if (_selected.Count > 0)
        {
            _selected.Clear();
            SelectionChanged?.Invoke();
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

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        switch (_dragMode)
        {
            case DragMode.Scrub:
                ScrubToX(e.X, snap: SnapTimeToIntegers && !e.Shift);
                e.Handled = true;
                return;

            case DragMode.Pan:
            {
                float dx = e.X - _dragStartX;
                float dy = e.Y - _dragStartY;
                if (!_panMoved && MathF.Abs(dx) + MathF.Abs(dy) >= PanDragThreshold)
                    _panMoved = true;

                if (_panMoved)
                {
                    Rect plot = PlotRect;
                    if (plot.Width > 1f && plot.Height > 1f)
                    {
                        float dt = -dx / plot.Width * (_dragStartViewMaxTime - _dragStartViewMinTime);
                        float dv = dy / plot.Height * (_dragStartViewMaxValue - _dragStartViewMinValue);
                        _viewMinTime = _dragStartViewMinTime + dt;
                        _viewMaxTime = _dragStartViewMaxTime + dt;
                        _viewMinValue = _dragStartViewMinValue + dv;
                        _viewMaxValue = _dragStartViewMaxValue + dv;
                        InvalidateCurves();
                    }
                }

                e.Handled = true;
                return;
            }

            case DragMode.Points:
            {
                Rect plot = PlotRect;
                if (plot.Width <= 1f || plot.Height <= 1f) return;

                float rawDt = (e.X - _dragStartX) / plot.Width * (_viewMaxTime - _viewMinTime);
                float rawDv = -((e.Y - _dragStartY) / plot.Height) * (_viewMaxValue - _viewMinValue);
                if (e.Shift)
                {
                    if (MathF.Abs(e.X - _dragStartX) >= MathF.Abs(e.Y - _dragStartY)) rawDv = 0f;
                    else rawDt = 0f;
                }

                if (SnapTimeToIntegers) rawDt = MathF.Round(rawDt);

                if (MathF.Abs(rawDt - _dragDeltaTime) > 1e-4f || MathF.Abs(rawDv - _dragDeltaValue) > 1e-4f)
                {
                    _dragDeltaTime = rawDt;
                    _dragDeltaValue = rawDv;
                    InvalidateCurves();
                }

                e.Handled = true;
                return;
            }

            case DragMode.HandleOut:
            case DragMode.HandleIn:
            {
                UpdateDraggedHandle(e.X, e.Y);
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

        switch (finished)
        {
            case DragMode.Scrub:
                ScrubEnded?.Invoke();
                break;

            case DragMode.Pan:
                if (e.Button == PointerButton.Right && !_panMoved)
                {
                    float t = XToTime(e.X);
                    float v = YToValue(e.Y);
                    ContextMenuRequested?.Invoke(t, v, e.WindowX, e.WindowY);
                }

                break;

            case DragMode.Points:
                CommitPointDrag();
                break;

            case DragMode.HandleOut:
            case DragMode.HandleIn:
                CommitHandleDrag();
                break;
        }

        InvalidateCurves();
        e.Handled = true;
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        if (_dragMode != DragMode.None) return;
        if (_hoverPoint is null && _hoverHandle is null && _hoverPreset < 0 && !_hoverFit) return;
        _hoverPoint = null;
        _hoverHandle = null;
        _hoverPreset = -1;
        _hoverFit = false;
        Cursor = CursorShape.Arrow;
        Invalidate();
    }

    protected override void OnWheel(WheelEventArgs e)
    {
        Rect plot = PlotRect;
        if (!plot.Contains(e.X, e.Y) && !TimeHeaderRect.Contains(e.X, e.Y)) return;

        ZoomView(e.X, e.Y, e.DeltaY > 0f ? 1f / 1.18f : 1.18f, zoomX: !e.Shift || e.Ctrl, zoomY: !e.Ctrl);
        e.Handled = true;
    }

    // factor: of the visible span, below 1 to zoom in.
    private void ZoomView(float x, float y, float factor, bool zoomX, bool zoomY)
    {
        Rect plot = PlotRect;
        if (zoomX)
        {
            float anchorT = XToTime(x);
            float curSpan = _viewMaxTime - _viewMinTime;
            float nextSpan = Math.Clamp(curSpan * factor, MinTimeSpan, MaxTimeSpan);
            float frac = Math.Clamp((x - plot.X) / MathF.Max(1f, plot.Width), 0f, 1f);
            _viewMinTime = anchorT - frac * nextSpan;
            _viewMaxTime = _viewMinTime + nextSpan;
        }

        if (zoomY)
        {
            float anchorV = YToValue(y);
            float curSpan = _viewMaxValue - _viewMinValue;
            float nextSpan = Math.Clamp(curSpan * factor, MinValueSpan, MaxValueSpan);
            float frac = Math.Clamp((plot.Bottom - y) / MathF.Max(1f, plot.Height), 0f, 1f);
            _viewMinValue = anchorV - frac * nextSpan;
            _viewMaxValue = _viewMinValue + nextSpan;
        }

        InvalidateCurves();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.F:
                FitView();
                e.Handled = true;
                break;

            case Key.Delete:
            case Key.Backspace:
                if (_selected.Count > 0)
                {
                    DeleteSelectedRequested?.Invoke();
                    e.Handled = true;
                }

                break;

            case Key.Left:
                CurrentTime = Math.Clamp(_currentTime - (e.Shift ? 10f : 1f), MinTime, MaxTime);
                e.Handled = true;
                break;

            case Key.Right:
                CurrentTime = Math.Clamp(_currentTime + (e.Shift ? 10f : 1f), MinTime, MaxTime);
                e.Handled = true;
                break;

            case Key.Home:
                CurrentTime = MinTime;
                e.Handled = true;
                break;

            case Key.End:
                CurrentTime = MaxTime;
                e.Handled = true;
                break;

            case Key.Escape:
                if (_dragMode is DragMode.Points or DragMode.HandleOut or DragMode.HandleIn)
                {
                    CancelActiveDrag();
                    e.Handled = true;
                }

                break;
        }
    }

    // ── Drag Helpers ──────────────────────────────────────────────────────────

    private void BeginPan(float x, float y)
    {
        _dragMode = DragMode.Pan;
        _panMoved = false;
        _dragStartX = x;
        _dragStartY = y;
        _dragStartViewMinTime = _viewMinTime;
        _dragStartViewMaxTime = _viewMaxTime;
        _dragStartViewMinValue = _viewMinValue;
        _dragStartViewMaxValue = _viewMaxValue;
        CapturePointer();
    }

    private void BeginPointDrag(float x, float y)
    {
        _dragInitialPoints.Clear();
        for (int s = 0; s < _series.Count; s++)
        {
            CurveSeries series = _series[s];
            if (!series.IsVisible || series.IsReadOnly) continue;
            for (int i = 0; i < series.Points.Count; i++)
            {
                if (_selected.Contains(new CurvePointId(series.Id, i)))
                {
                    CurvePoint pt = series.Points[i];
                    _dragInitialPoints.Add((s, i, pt.Time, pt.Value));
                }
            }
        }

        if (_dragInitialPoints.Count == 0) return;

        _dragMode = DragMode.Points;
        _dragStartX = x;
        _dragStartY = y;
        _dragDeltaTime = 0f;
        _dragDeltaValue = 0f;
        CapturePointer();
    }

    private void CommitPointDrag()
    {
        if (MathF.Abs(_dragDeltaTime) < 1e-4f && MathF.Abs(_dragDeltaValue) < 1e-4f)
        {
            _dragInitialPoints.Clear();
            return;
        }

        _dragMoves.Clear();
        for (int i = 0; i < _dragInitialPoints.Count; i++)
        {
            (int sIdx, int pIdx, float fromT, float fromV) = _dragInitialPoints[i];
            if (sIdx < 0 || sIdx >= _series.Count) continue;
            float toT = Math.Clamp(fromT + _dragDeltaTime, MinTime, MaxTime);
            if (SnapTimeToIntegers) toT = MathF.Round(toT);
            float toV = fromV + _dragDeltaValue;
            _dragMoves.Add(new CurvePointMove(_series[sIdx].Id, pIdx, fromT, toT, fromV, toV));
        }

        _dragInitialPoints.Clear();
        _dragDeltaTime = 0f;
        _dragDeltaValue = 0f;
        if (_dragMoves.Count > 0) PointsMoved?.Invoke(_dragMoves);
    }

    private void BeginHandleDrag(HandleTarget target)
    {
        CurveSeries series = _series[target.SeriesIndex];
        CurvePoint p0 = series.Points[target.LeftPointIndex];
        CurvePoint p1 = series.Points[target.LeftPointIndex + 1];
        (float hOutX, float hOutY, float hInX, float hInY) = ResolveHandlesForDisplay(p0, p1);

        _dragHandle = target;
        _dragHandleOutX = hOutX;
        _dragHandleOutY = hOutY;
        _dragHandleInX = hInX;
        _dragHandleInY = hInY;
        _dragMode = target.IsOut ? DragMode.HandleOut : DragMode.HandleIn;
        CapturePointer();
        InvalidateCurves();
    }

    private void UpdateDraggedHandle(float x, float y)
    {
        if (_dragHandle.SeriesIndex < 0 || _dragHandle.SeriesIndex >= _series.Count) return;
        CurveSeries series = _series[_dragHandle.SeriesIndex];
        int i = _dragHandle.LeftPointIndex;
        if (i < 0 || i + 1 >= series.Points.Count) return;

        CurvePoint p0 = series.Points[i];
        CurvePoint p1 = series.Points[i + 1];
        float dt = p1.Time - p0.Time;
        float dv = p1.Value - p0.Value;
        if (dt <= 1e-4f || MathF.Abs(dv) <= 1e-4f) return;

        float nx = Math.Clamp((XToTime(x) - p0.Time) / dt, 0f, 1f);
        float ny = Math.Clamp((YToValue(y) - p0.Value) / dv, -4f, 5f);

        if (_dragMode == DragMode.HandleOut)
        {
            _dragHandleOutX = nx;
            _dragHandleOutY = ny;
        }
        else
        {
            _dragHandleInX = nx;
            _dragHandleInY = ny;
        }

        InvalidateCurves();
    }

    private void CommitHandleDrag()
    {
        if (_dragHandle.SeriesIndex < 0 || _dragHandle.SeriesIndex >= _series.Count) return;
        int seriesId = _series[_dragHandle.SeriesIndex].Id;
        var change = new CurveTangentChange(
            seriesId,
            _dragHandle.LeftPointIndex,
            _dragHandleOutX,
            _dragHandleOutY,
            _dragHandleInX,
            _dragHandleInY);
        TangentChanged?.Invoke(change);
    }

    private void CancelActiveDrag()
    {
        _dragMode = DragMode.None;
        _dragInitialPoints.Clear();
        _dragDeltaTime = 0f;
        _dragDeltaValue = 0f;
        ReleasePointerCapture();
        InvalidateCurves();
    }

    private void ScrubToX(float x, bool snap)
    {
        float t = XToTime(x);
        if (snap) t = MathF.Round(t);
        CurrentTime = Math.Clamp(t, MinTime, MaxTime);
    }

    private void UpdateMarqueeSelection()
    {
        Rect rect = MarqueeRect();
        int before = _selected.Count;
        _selected.Clear();
        foreach (CurvePointId id in _marqueeBase) _selected.Add(id);

        for (int s = 0; s < _series.Count; s++)
        {
            CurveSeries series = _series[s];
            if (!series.IsVisible) continue;
            for (int i = 0; i < series.Points.Count; i++)
            {
                CurvePoint p = series.Points[i];
                float x = TimeToX(p.Time);
                float y = ValueToY(p.Value);
                if (x >= rect.X - PointRadius && x <= rect.Right + PointRadius
                    && y >= rect.Y - PointRadius && y <= rect.Bottom + PointRadius)
                {
                    _selected.Add(new CurvePointId(series.Id, i));
                }
            }
        }

        if (_selected.Count != before) SelectionChanged?.Invoke();
    }

    private Rect MarqueeRect()
    {
        float x0 = MathF.Min(_dragStartX, _marqueeCurrentX);
        float y0 = MathF.Min(_dragStartY, _marqueeCurrentY);
        float x1 = MathF.Max(_dragStartX, _marqueeCurrentX);
        float y1 = MathF.Max(_dragStartY, _marqueeCurrentY);
        return new Rect(x0, y0, x1 - x0, y1 - y0);
    }

    // ── Hit-Testing & Hover ───────────────────────────────────────────────────

    private HandleTarget? HitTestHandle(float x, float y)
    {
        float bestDistSq = IsTouch ? TouchHitRadius * TouchHitRadius : HandleHitRadius * HandleHitRadius;
        HandleTarget? best = null;

        for (int s = 0; s < _series.Count; s++)
        {
            CurveSeries series = _series[s];
            if (!series.IsVisible || series.IsReadOnly || series.Points.Count < 2) continue;

            for (int i = 0; i < series.Points.Count - 1; i++)
            {
                bool leftSel = _selected.Contains(new CurvePointId(series.Id, i));
                bool rightSel = _selected.Contains(new CurvePointId(series.Id, i + 1));
                if (!leftSel && !rightSel) continue;

                if (!TryGetSegmentHandleScreenPoints(s, i, out _, out _, out float hxOut, out float hyOut, out float hxIn, out float hyIn, out _, out _))
                    continue;

                if (leftSel)
                {
                    float dx = x - hxOut;
                    float dy = y - hyOut;
                    float d2 = dx * dx + dy * dy;
                    if (d2 <= bestDistSq)
                    {
                        bestDistSq = d2;
                        best = new HandleTarget(s, i, IsOut: true);
                    }
                }

                if (rightSel)
                {
                    float dx = x - hxIn;
                    float dy = y - hyIn;
                    float d2 = dx * dx + dy * dy;
                    if (d2 <= bestDistSq)
                    {
                        bestDistSq = d2;
                        best = new HandleTarget(s, i, IsOut: false);
                    }
                }
            }
        }

        return best;
    }

    private CurvePointId? HitTestPoint(float x, float y)
    {
        float bestDistSq = IsTouch ? TouchHitRadius * TouchHitRadius : PointHitRadius * PointHitRadius;
        CurvePointId? best = null;

        for (int s = 0; s < _series.Count; s++)
        {
            CurveSeries series = _series[s];
            if (!series.IsVisible) continue;
            for (int i = 0; i < series.Points.Count; i++)
            {
                CurvePoint pt = series.Points[i];
                float px = TimeToX(pt.Time);
                float py = ValueToY(pt.Value);
                float dx = x - px;
                float dy = y - py;
                float d2 = dx * dx + dy * dy;
                if (d2 <= bestDistSq)
                {
                    bestDistSq = d2;
                    best = new CurvePointId(series.Id, i);
                }
            }
        }

        return best;
    }

    private int PickSeriesForInsert(float x, float y)
    {
        float time = XToTime(x);
        float bestDist = float.PositiveInfinity;
        int bestId = 0;

        for (int s = 0; s < _series.Count; s++)
        {
            CurveSeries series = _series[s];
            if (!series.IsVisible || series.IsReadOnly) continue;
            if (bestId == 0) bestId = series.Id;
            if (series.Points.Count == 0) continue;

            float evaluated = EvaluateSeriesAt(series, time);
            float dist = MathF.Abs(ValueToY(evaluated) - y);
            if (dist < bestDist)
            {
                bestDist = dist;
                bestId = series.Id;
            }
        }

        return bestId;
    }

    private void UpdateHover(float x, float y)
    {
        int preset = -1;
        bool fit = false;
        HandleTarget? handle = null;
        CurvePointId? pt = null;

        if (ShowPresets && PresetBarRect.Contains(x, y))
        {
            fit = _fitButtonRect.Contains(x, y);
            if (!fit)
            {
                for (int i = 0; i < _presetChipRects.Length; i++)
                {
                    if (_presetChipRects[i].Contains(x, y))
                    {
                        preset = i;
                        break;
                    }
                }
            }
        }
        else if (PlotRect.Contains(x, y))
        {
            handle = HitTestHandle(x, y);
            if (handle is null) pt = HitTestPoint(x, y);
        }

        Cursor = (fit || (preset >= 0 && _selected.Count > 0) || handle is not null || pt is not null || (ShowTimeHeader && TimeHeaderRect.Contains(x, y)))
            ? CursorShape.Hand
            : CursorShape.Arrow;

        if (preset == _hoverPreset && fit == _hoverFit && handle == _hoverHandle && pt == _hoverPoint) return;
        _hoverPreset = preset;
        _hoverFit = fit;
        _hoverHandle = handle;
        _hoverPoint = pt;
        Invalidate();
    }

    // ── Curve & Handle Evaluation Helpers ─────────────────────────────────────

    private CurvePoint EffectivePoint(int seriesIndex, int pointIndex)
    {
        CurvePoint pt = _series[seriesIndex].Points[pointIndex];
        if (_dragMode == DragMode.Points && _selected.Contains(new CurvePointId(_series[seriesIndex].Id, pointIndex)))
        {
            float t = Math.Clamp(pt.Time + _dragDeltaTime, MinTime, MaxTime);
            if (SnapTimeToIntegers) t = MathF.Round(t);
            return pt with { Time = t, Value = pt.Value + _dragDeltaValue };
        }

        return pt;
    }

    private CurveInterpolation EffectiveSegmentInterpolation(int seriesIndex, int leftPointIndex, CurveInterpolation baseInterp)
    {
        if (_dragMode is DragMode.HandleOut or DragMode.HandleIn
            && _dragHandle.SeriesIndex == seriesIndex
            && _dragHandle.LeftPointIndex == leftPointIndex)
        {
            return CurveInterpolation.CubicBezier;
        }

        return baseInterp;
    }

    private (float OutX, float OutY, float InX, float InY) EffectiveSegmentHandles(
        int seriesIndex,
        int leftPointIndex,
        CurvePoint p0,
        CurvePoint p1)
    {
        if (_dragMode is DragMode.HandleOut or DragMode.HandleIn
            && _dragHandle.SeriesIndex == seriesIndex
            && _dragHandle.LeftPointIndex == leftPointIndex)
        {
            return (_dragHandleOutX, _dragHandleOutY, _dragHandleInX, _dragHandleInY);
        }

        return ResolveHandlesForDisplay(p0, p1);
    }

    private static (float OutX, float OutY, float InX, float InY) ResolveHandlesForDisplay(CurvePoint p0, CurvePoint p1)
    {
        if (p0.Interpolation == CurveInterpolation.CubicBezier)
            return (Math.Clamp(p0.HandleOutX, 0f, 1f), p0.HandleOutY, Math.Clamp(p1.HandleInX, 0f, 1f), p1.HandleInY);
        return CurvePoint.PresetHandles(p0.Interpolation);
    }

    private bool TryGetSegmentHandleScreenPoints(
        int seriesIndex,
        int leftPointIndex,
        out float x0,
        out float y0,
        out float hxOut,
        out float hyOut,
        out float hxIn,
        out float hyIn,
        out float x1,
        out float y1)
    {
        x0 = y0 = hxOut = hyOut = hxIn = hyIn = x1 = y1 = 0f;
        CurvePoint p0 = EffectivePoint(seriesIndex, leftPointIndex);
        CurvePoint p1 = EffectivePoint(seriesIndex, leftPointIndex + 1);
        CurveInterpolation interp = EffectiveSegmentInterpolation(seriesIndex, leftPointIndex, p0.Interpolation);
        if (interp is CurveInterpolation.Hold or CurveInterpolation.Bounce) return false;

        float dt = p1.Time - p0.Time;
        float dv = p1.Value - p0.Value;
        if (dt <= 1e-4f || MathF.Abs(dv) <= 1e-4f) return false;

        (float hOutX, float hOutY, float hInX, float hInY) = EffectiveSegmentHandles(seriesIndex, leftPointIndex, p0, p1);
        x0 = TimeToX(p0.Time);
        y0 = ValueToY(p0.Value);
        x1 = TimeToX(p1.Time);
        y1 = ValueToY(p1.Value);
        hxOut = TimeToX(p0.Time + hOutX * dt);
        hyOut = ValueToY(p0.Value + hOutY * dv);
        hxIn = TimeToX(p0.Time + hInX * dt);
        hyIn = ValueToY(p0.Value + hInY * dv);
        return true;
    }

    private static float EvaluateSeriesAt(CurveSeries series, float time)
    {
        IReadOnlyList<CurvePoint> pts = series.Points;
        int n = pts.Count;
        if (n == 0) return 0f;
        if (n == 1 || time <= pts[0].Time) return pts[0].Value;
        if (time >= pts[n - 1].Time) return pts[n - 1].Value;

        for (int i = 0; i < n - 1; i++)
        {
            if (time <= pts[i + 1].Time)
            {
                CurvePoint a = pts[i];
                CurvePoint b = pts[i + 1];
                float span = b.Time - a.Time;
                float u = span > 1e-5f ? (time - a.Time) / span : 0f;
                float e = CurvePoint.EvaluateEasing(a.Interpolation, a.HandleOutX, a.HandleOutY, b.HandleInX, b.HandleInY, u);
                return a.Value + (b.Value - a.Value) * e;
            }
        }

        return pts[n - 1].Value;
    }

    private CurveInterpolation? GetSelectedInterpolation()
    {
        CurveInterpolation? first = null;
        foreach (CurvePointId id in _selected)
        {
            if (!TryGetPoint(id, out CurvePoint pt)) continue;
            if (first is null) first = pt.Interpolation;
            else if (first != pt.Interpolation) return null;
        }

        return first;
    }

    private bool TryGetPoint(CurvePointId id, out CurvePoint point)
    {
        for (int s = 0; s < _series.Count; s++)
        {
            if (_series[s].Id != id.SeriesId) continue;
            if (id.PointIndex >= 0 && id.PointIndex < _series[s].Points.Count)
            {
                point = _series[s].Points[id.PointIndex];
                return true;
            }

            break;
        }

        point = default;
        return false;
    }

    private bool HasVisibleSeries()
    {
        for (int s = 0; s < _series.Count; s++)
        {
            if (_series[s].IsVisible && _series[s].Points.Count > 0) return true;
        }

        return false;
    }

    private void PruneSelection()
    {
        if (_selected.Count == 0 || _dragMode != DragMode.None) return;
        List<CurvePointId>? toRemove = null;
        foreach (CurvePointId id in _selected)
        {
            if (!TryGetPoint(id, out _)) (toRemove ??= []).Add(id);
        }

        if (toRemove is null) return;
        for (int i = 0; i < toRemove.Count; i++) _selected.Remove(toRemove[i]);
        SelectionChanged?.Invoke();
    }

    // ── Grid Step & Cached Axis Labels ────────────────────────────────────────

    private static float ComputeNiceStep(float span, float pixelLength, float minPxPerTick)
    {
        if (span <= 1e-6f || pixelLength <= 1f) return 1f;
        float rawStep = span * (minPxPerTick / pixelLength);
        float exp = MathF.Pow(10f, MathF.Floor(MathF.Log10(MathF.Max(1e-6f, rawStep))));
        for (int i = 0; i < StepMultipliers.Length; i++)
        {
            float candidate = StepMultipliers[i] * exp;
            if (candidate >= rawStep * 0.99f) return candidate;
        }

        return 10f * exp;
    }

    private string GetTimeLabel(float value, float step)
    {
        if (MathF.Abs(step - _cachedTimeStep) > 1e-6f)
        {
            _timeLabelCache.Clear();
            _cachedTimeStep = step;
        }

        long bucket = (long)MathF.Round(value / MathF.Max(1e-5f, step));
        if (_timeLabelCache.TryGetValue(bucket, out string? cached)) return cached;

        float snapped = bucket * step;
        if (MathF.Abs(snapped) < step * 1e-3f) snapped = 0f;
        string formatted = step >= 1f
            ? ((int)MathF.Round(snapped)).ToString(CultureInfo.InvariantCulture)
            : snapped.ToString("0.##", CultureInfo.InvariantCulture);

        if (_timeLabelCache.Count < MaxCachedLabels) _timeLabelCache[bucket] = formatted;
        return formatted;
    }

    private string GetValueLabel(float value, float step)
    {
        if (MathF.Abs(step - _cachedValueStep) > 1e-6f)
        {
            _valueLabelCache.Clear();
            _cachedValueStep = step;
        }

        long bucket = (long)MathF.Round(value / MathF.Max(1e-5f, step));
        if (_valueLabelCache.TryGetValue(bucket, out string? cached)) return cached;

        float snapped = bucket * step;
        if (MathF.Abs(snapped) < step * 1e-3f) snapped = 0f;
        string formatted = step >= 1f
            ? MathF.Round(snapped).ToString("0", CultureInfo.InvariantCulture)
            : snapped.ToString("0.##", CultureInfo.InvariantCulture);

        if (_valueLabelCache.Count < MaxCachedLabels) _valueLabelCache[bucket] = formatted;
        return formatted;
    }
}
