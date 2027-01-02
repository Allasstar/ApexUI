using System.Globalization;

namespace ApexUI.Widgets;

/// Pointer state reported during a drag-out gesture initiated from a Ruler strip.
public readonly record struct RulerDragEvent(
    float WindowX,
    float WindowY,
    float AlongContent,
    KeyModifiers Modifiers,
    bool IsInsideRuler);

/// Horizontal or vertical measurement strip synchronized to a content origin and scale,
/// with adaptive 1-2-5 × 10^n tick spacing, unit conversion, cursor readout tick,
/// optional selection highlight band, and drag-out gesture support.
public sealed class Ruler : Widget
{
    public const float DefaultThickness = 22f;
    public const float DefaultMinMajorSpacing = 56f;
    private const float MinScale = 1e-5f;
    private const float DragThreshold = 2f;
    private const int MaxCachedLabels = 512;

    private readonly Dictionary<long, CachedLabel> _labelCache = [];

    private Orientation _orientation = Orientation.Horizontal;
    private float _thickness = DefaultThickness;
    private float _origin;
    private float _scale = 1f;
    private float _unitScale = 1f;
    private float _unitOffset;
    private string _unitSuffix = "";
    private float _minMajorSpacing = DefaultMinMajorSpacing;
    private float? _cursorPosition;
    private float? _highlightStart;
    private float? _highlightEnd;
    private bool _showZeroAxis = true;
    private bool _enableDragOut = true;

    private bool _pointerDown;
    private bool _draggingOut;
    private bool _swallowingRightUp;
    private float _pressX;
    private float _pressY;

    private float _cachedFontSize = -1f;
    private string _cachedFontFamily = "";
    private string _cachedSuffix = "";
    private double _cachedStep = -1;

    public Ruler(Orientation orientation = Orientation.Horizontal)
    {
        _orientation = orientation;
        UpdateDefaultCursor();
    }

    /// Fires once when a pointer drag from the ruler crosses the drag threshold.
    public event Action<RulerDragEvent>? DragOutStarted;

    /// Fires on pointer movement while a drag-out gesture is active.
    public event Action<RulerDragEvent>? DragOutMoved;

    /// Fires on left button release ending a drag-out gesture.
    public event Action<RulerDragEvent>? DragOutCompleted;

    /// Fires if a drag-out gesture is cancelled (right-click or capture loss).
    public event Action? DragOutCancelled;

    public Orientation Orientation
    {
        get => _orientation;
        set
        {
            if (_orientation == value) return;
            _orientation = value;
            UpdateDefaultCursor();
            InvalidateLayout();
        }
    }

    public float Thickness
    {
        get => _thickness;
        set
        {
            float clamped = MathF.Max(12f, value);
            if (MathF.Abs(_thickness - clamped) < 1e-4f) return;
            _thickness = clamped;
            InvalidateLayout();
        }
    }

    /// Screen pixel offset of content coordinate 0 from the ruler's leading edge.
    public float Origin
    {
        get => _origin;
        set => SetRenderProperty(ref _origin, value);
    }

    /// Screen pixels per content unit.
    public float Scale
    {
        get => _scale;
        set
        {
            float clamped = float.IsFinite(value) ? MathF.Max(MinScale, value) : 1f;
            SetRenderProperty(ref _scale, clamped);
        }
    }

    /// Multiplier converting content units to displayed units: displayed = (content - UnitOffset) * UnitScale.
    public float UnitScale
    {
        get => _unitScale;
        set
        {
            float clamped = float.IsFinite(value) ? MathF.Max(MinScale, value) : 1f;
            SetRenderProperty(ref _unitScale, clamped);
        }
    }

    /// Content-space origin mapped to displayed 0.
    public float UnitOffset
    {
        get => _unitOffset;
        set => SetRenderProperty(ref _unitOffset, float.IsFinite(value) ? value : 0f);
    }

    /// Optional suffix appended to major tick labels (for example "%").
    public string UnitSuffix
    {
        get => _unitSuffix;
        set
        {
            string next = value ?? "";
            if (_unitSuffix == next) return;
            _unitSuffix = next;
            Invalidate();
        }
    }

    /// Minimum pixel distance between adjacent major ticks.
    public float MinMajorTickSpacing
    {
        get => _minMajorSpacing;
        set
        {
            float clamped = float.IsFinite(value) ? MathF.Max(24f, value) : DefaultMinMajorSpacing;
            SetRenderProperty(ref _minMajorSpacing, clamped);
        }
    }

    /// Pointer coordinate in content space, or null to hide the indicator tick.
    public float? CursorPosition
    {
        get => _cursorPosition;
        set => SetRenderProperty(ref _cursorPosition, value);
    }

    /// Optional start of a highlighted span in content space (e.g., active selection bounds).
    public float? HighlightStart
    {
        get => _highlightStart;
        set => SetRenderProperty(ref _highlightStart, value);
    }

    /// Optional end of a highlighted span in content space.
    public float? HighlightEnd
    {
        get => _highlightEnd;
        set => SetRenderProperty(ref _highlightEnd, value);
    }

    /// Emphasizes the 0 tick when visible.
    public bool ShowZeroAxis
    {
        get => _showZeroAxis;
        set => SetRenderProperty(ref _showZeroAxis, value);
    }

    /// Enables left-press drag-out gestures from the strip.
    public bool EnableDragOut
    {
        get => _enableDragOut;
        set
        {
            if (_enableDragOut == value) return;
            _enableDragOut = value;
            UpdateDefaultCursor();
        }
    }

    public bool IsDraggingOut => _draggingOut;

    /// Updates both Origin and Scale with a single invalidation.
    public void SyncView(float origin, float scale)
    {
        float clamped = float.IsFinite(scale) ? MathF.Max(MinScale, scale) : 1f;
        float nextOrigin = float.IsFinite(origin) ? origin : 0f;
        if (_origin == nextOrigin && _scale == clamped) return;
        _origin = nextOrigin;
        _scale = clamped;
        Invalidate();
    }

    /// Updates the unit conversion parameters with a single invalidation.
    public void SetUnitTransform(float unitScale, float unitOffset = 0f, string unitSuffix = "")
    {
        float clampedScale = float.IsFinite(unitScale) ? MathF.Max(MinScale, unitScale) : 1f;
        float nextOffset = float.IsFinite(unitOffset) ? unitOffset : 0f;
        string nextSuffix = unitSuffix ?? "";
        if (_unitScale == clampedScale && _unitOffset == nextOffset && _unitSuffix == nextSuffix) return;
        _unitScale = clampedScale;
        _unitOffset = nextOffset;
        _unitSuffix = nextSuffix;
        Invalidate();
    }

    /// Sets or clears the content-space highlight range with a single invalidation.
    public void SetHighlightRange(float? start, float? end)
    {
        if (_highlightStart == start && _highlightEnd == end) return;
        _highlightStart = start;
        _highlightEnd = end;
        Invalidate();
    }

    /// Maps a content coordinate to this widget's layout space along the ruler axis.
    public float ContentToScreen(float contentPos)
    {
        float start = _orientation == Orientation.Horizontal ? LayoutBounds.X : LayoutBounds.Y;
        return start + _origin + contentPos * _scale;
    }

    /// Maps a position in this widget's layout space along the ruler axis back to content space.
    public float ScreenToContent(float screenPos)
    {
        float start = _orientation == Orientation.Horizontal ? LayoutBounds.X : LayoutBounds.Y;
        return (screenPos - start - _origin) / _scale;
    }

    /// Computes the smallest 1, 2, or 5 × 10^n step whose screen spacing is at least minSpacing.
    public static double ComputeMajorStep(double pixelsPerUnit, double minSpacing = DefaultMinMajorSpacing)
    {
        if (!double.IsFinite(pixelsPerUnit) || pixelsPerUnit <= 0) return 100;
        double raw = Math.Max(1e-6, minSpacing / pixelsPerUnit);
        double exponent = Math.Floor(Math.Log10(raw));
        double magnitude = Math.Pow(10, exponent);
        double normalized = raw / magnitude;
        double mantissa = normalized <= 1.0 ? 1.0
            : normalized <= 2.0 ? 2.0
            : normalized <= 5.0 ? 5.0
            : 10.0;
        return mantissa * magnitude;
    }

    /// Chooses clean minor tick subdivisions for a 1-2-5 major step so sub-ticks land on round values.
    public static int ComputeSubdivisions(double majorStep, double pixelsPerUnit)
    {
        double majorPx = majorStep * pixelsPerUnit;
        double exponent = Math.Floor(Math.Log10(Math.Max(1e-9, majorStep)));
        double mantissa = majorStep / Math.Pow(10, exponent);

        if (Math.Abs(mantissa - 2.0) < 0.25)
        {
            if (majorPx >= 80.0) return 10;
            if (majorPx >= 32.0) return 4;
            return 2;
        }

        if (Math.Abs(mantissa - 5.0) < 0.25)
        {
            if (majorPx >= 90.0) return 10;
            if (majorPx >= 36.0) return 5;
            return 2;
        }

        if (majorPx >= 72.0) return 10;
        if (majorPx >= 36.0) return 5;
        return 2;
    }

    public Ruler WithThickness(float thickness) { Thickness = thickness; return this; }
    public Ruler WithOrientation(Orientation orientation) { Orientation = orientation; return this; }
    public Ruler WithMinMajorTickSpacing(float spacing) { MinMajorTickSpacing = spacing; return this; }

    // ── Layout ────────────────────────────────────────────────────────────────

    protected override Size MeasureCore(Size available)
    {
        if (_orientation == Orientation.Horizontal)
        {
            float w = float.IsInfinity(available.Width) ? 200f : available.Width;
            return new Size(w, _thickness);
        }

        float h = float.IsInfinity(available.Height) ? 200f : available.Height;
        return new Size(_thickness, h);
    }

    // ── Drawing ───────────────────────────────────────────────────────────────

    protected override void DrawCore(DrawContext ctx)
    {
        Rect b = LayoutBounds;
        if (b.Width <= 0f || b.Height <= 0f) return;

        Theme t = ctx.Theme;
        bool horizontal = _orientation == Orientation.Horizontal;

        ctx.FillRect(b, t.Surface);

        using var clip = ctx.PushClip(b);

        // Optional selection highlight band.
        if (_highlightStart is { } hs && _highlightEnd is { } he)
        {
            float s0 = ContentToScreen(MathF.Min(hs, he));
            float s1 = ContentToScreen(MathF.Max(hs, he));
            if (horizontal)
            {
                float x0 = MathF.Max(b.X, s0);
                float x1 = MathF.Min(b.Right, s1);
                if (x1 > x0) ctx.FillRect(new Rect(x0, b.Y, x1 - x0, b.Height), t.Primary.WithAlpha(0.16f));
            }
            else
            {
                float y0 = MathF.Max(b.Y, s0);
                float y1 = MathF.Min(b.Bottom, s1);
                if (y1 > y0) ctx.FillRect(new Rect(b.X, y0, b.Width, y1 - y0), t.Primary.WithAlpha(0.16f));
            }
        }

        double pixelsPerUnit = _scale / (double)_unitScale;
        double majorStep = ComputeMajorStep(pixelsPerUnit, _minMajorSpacing);
        int subdivisions = ComputeSubdivisions(majorStep, pixelsPerUnit);
        double minorStep = majorStep / subdivisions;

        float fontSize = MathF.Max(9f, t.FontSizeSmall - 2f);
        EnsureLabelCache(fontSize, t.FontFamily, _unitSuffix, majorStep);

        double startContent = ScreenToContent(horizontal ? b.X : b.Y);
        double endContent = ScreenToContent(horizontal ? b.Right : b.Bottom);
        double startUnit = (startContent - _unitOffset) * _unitScale;
        double endUnit = (endContent - _unitOffset) * _unitScale;
        double minUnit = Math.Min(startUnit, endUnit);
        double maxUnit = Math.Max(startUnit, endUnit);

        long firstMinor = (long)Math.Floor(minUnit / minorStep) - 1;
        long lastMinor = (long)Math.Ceiling(maxUnit / minorStep) + 1;
        // Safety cap against degenerate zoom/length combinations.
        const long MaxTicks = 4096;
        if (lastMinor - firstMinor > MaxTicks) lastMinor = firstMinor + MaxTicks;

        SKColor majorColor = t.OnSurfaceMuted.WithAlpha(0.75f);
        SKColor minorColor = t.OnSurfaceMuted.WithAlpha(0.38f);
        SKColor zeroColor = t.Primary.WithAlpha(0.85f);
        SKColor labelColor = t.OnSurfaceMuted;

        float stripSize = horizontal ? b.Height : b.Width;
        float majorLen = stripSize * 0.48f;
        float midLen = stripSize * 0.32f;
        float minorLen = stripSize * 0.20f;
        bool hasMid = (subdivisions & 1) == 0 && subdivisions >= 4;
        int halfSub = subdivisions / 2;

        SKFont font = ctx.GetFont(fontSize);
        SKFontMetrics metrics = font.Metrics;
        float labelAscent = -metrics.Ascent;

        for (long idx = firstMinor; idx <= lastMinor; idx++)
        {
            double unitVal = idx * minorStep;
            double contentVal = _unitOffset + unitVal / _unitScale;
            float pos = ContentToScreen((float)contentVal);

            float axisStart = horizontal ? b.X : b.Y;
            float axisEnd = horizontal ? b.Right : b.Bottom;
            if (pos < axisStart - 40f || pos > axisEnd + 40f) continue;

            long mod = ModPositive(idx, subdivisions);
            bool isMajor = mod == 0;
            bool isMid = !isMajor && hasMid && mod == halfSub;
            bool isZero = _showZeroAxis && idx == 0;

            float tickLen = isZero ? stripSize * 0.72f : isMajor ? majorLen : isMid ? midLen : minorLen;
            SKColor tickColor = isZero ? zeroColor : isMajor ? majorColor : minorColor;

            float snappedPos = MathF.Floor(pos) + 0.5f;
            if (horizontal)
            {
                ctx.DrawLine(snappedPos, b.Bottom - tickLen, snappedPos, b.Bottom, tickColor, 1f, SKStrokeCap.Butt);
            }
            else
            {
                ctx.DrawLine(b.Right - tickLen, snappedPos, b.Right, snappedPos, tickColor, 1f, SKStrokeCap.Butt);
            }

            if (isMajor)
            {
                long majorIndex = idx / subdivisions;
                CachedLabel cached = GetOrCreateLabel(majorIndex, majorIndex * majorStep, font);
                if (cached.Blob is not null)
                {
                    DrawTickLabel(ctx, cached.Blob, cached.Width, pos, b, horizontal, labelAscent, fontSize, isZero ? t.Primary : labelColor);
                }
            }
        }

        // Cursor position indicator tick.
        if (_cursorPosition is { } cursorContent)
        {
            float cPos = ContentToScreen(cursorContent);
            if (horizontal)
            {
                if (cPos >= b.X && cPos <= b.Right)
                {
                    float x = MathF.Floor(cPos) + 0.5f;
                    ctx.DrawLine(x, b.Y, x, b.Bottom, t.Primary, 1.5f, SKStrokeCap.Butt);
                    ctx.FillTriangle(x - 3.5f, b.Bottom - 5f, x + 3.5f, b.Bottom - 5f, x, b.Bottom, t.Primary);
                }
            }
            else
            {
                if (cPos >= b.Y && cPos <= b.Bottom)
                {
                    float y = MathF.Floor(cPos) + 0.5f;
                    ctx.DrawLine(b.X, y, b.Right, y, t.Primary, 1.5f, SKStrokeCap.Butt);
                    ctx.FillTriangle(b.Right - 5f, y - 3.5f, b.Right - 5f, y + 3.5f, b.Right, y, t.Primary);
                }
            }
        }

        // Inner border separating ruler from the adjacent viewport.
        if (horizontal)
        {
            float y = b.Bottom - 0.5f;
            ctx.DrawLine(b.X, y, b.Right, y, t.Border, 1f, SKStrokeCap.Butt);
        }
        else
        {
            float x = b.Right - 0.5f;
            ctx.DrawLine(x, b.Y, x, b.Bottom, t.Border, 1f, SKStrokeCap.Butt);
        }
    }

    private static void DrawTickLabel(
        DrawContext ctx,
        SKTextBlob blob,
        float textWidth,
        float pos,
        Rect bounds,
        bool horizontal,
        float ascent,
        float fontSize,
        SKColor color)
    {
        if (horizontal)
        {
            var textRect = new Rect(pos + 3f, bounds.Y + 1f, textWidth, MathF.Max(1f, bounds.Height * 0.58f));
            ctx.DrawText(blob, textRect, color, fontSize);
            return;
        }

        // Vertical ruler: rotate -90 deg so numbers read upward neatly along the strip.
        SKCanvas canvas = ctx.Canvas;
        canvas.Save();
        canvas.Translate(bounds.X + 2f + ascent, pos - 3f);
        canvas.RotateDegrees(-90f);
        var rotatedRect = new Rect(0f, -ascent, textWidth, fontSize);
        ctx.DrawText(blob, rotatedRect, color, fontSize);
        canvas.Restore();
    }

    // ── Input (drag-out gesture) ──────────────────────────────────────────────

    protected internal override Axes TouchDragAt(float x, float y) => _enableDragOut ? Axes.Both : Axes.None;

    protected override void OnPointerPressed(PointerEventArgs e)
    {
        if (_draggingOut && e.Button == PointerButton.Right)
        {
            e.Handled = true;
            _swallowingRightUp = true;
            CancelDragOut();
            return;
        }

        if (!_enableDragOut || e.Button != PointerButton.Left) return;
        if (!CapturePointer()) return;

        e.Handled = true;
        _pointerDown = true;
        _draggingOut = false;
        _pressX = e.X;
        _pressY = e.Y;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        if (!_pointerDown) return;
        e.Handled = true;

        if (!_draggingOut)
        {
            float dx = e.X - _pressX;
            float dy = e.Y - _pressY;
            if (dx * dx + dy * dy < DragThreshold * DragThreshold) return;
            _draggingOut = true;
            DragOutStarted?.Invoke(MakeDragEvent(e));
        }

        DragOutMoved?.Invoke(MakeDragEvent(e));
    }

    protected override void OnPointerReleased(PointerEventArgs e)
    {
        if (e.Button == PointerButton.Right && _swallowingRightUp)
        {
            _swallowingRightUp = false;
            e.Handled = true;
            return;
        }

        if (!_pointerDown || e.Button != PointerButton.Left) return;
        e.Handled = true;

        bool wasDragging = _draggingOut;
        RulerDragEvent ev = MakeDragEvent(e);
        _pointerDown = false;
        _draggingOut = false;
        ReleasePointerCapture();

        if (wasDragging) DragOutCompleted?.Invoke(ev);
    }

    protected override void OnPointerCaptureLost()
    {
        if (!_pointerDown && !_draggingOut) return;
        bool wasDragging = _draggingOut;
        _pointerDown = false;
        _draggingOut = false;
        if (wasDragging) DragOutCancelled?.Invoke();
    }

    private void CancelDragOut()
    {
        bool wasDragging = _draggingOut;
        _pointerDown = false;
        _draggingOut = false;
        if (HasPointerCapture) ReleasePointerCapture();
        if (wasDragging) DragOutCancelled?.Invoke();
    }

    private RulerDragEvent MakeDragEvent(PointerEventArgs e)
    {
        float axisCoord = _orientation == Orientation.Horizontal ? e.X : e.Y;
        float contentPos = ScreenToContent(axisCoord);
        bool inside = LayoutBounds.Contains(e.X, e.Y);
        return new RulerDragEvent(e.WindowX, e.WindowY, contentPos, e.Modifiers, inside);
    }

    private void UpdateDefaultCursor()
    {
        Cursor = !_enableDragOut ? null
            : _orientation == Orientation.Horizontal ? CursorShape.ResizeVertical
            : CursorShape.ResizeHorizontal;
    }

    // ── Label cache ───────────────────────────────────────────────────────────

    private void EnsureLabelCache(float fontSize, string fontFamily, string suffix, double step)
    {
        if (_cachedFontSize == fontSize
            && _cachedFontFamily == fontFamily
            && _cachedSuffix == suffix
            && _cachedStep == step)
        {
            return;
        }

        ClearLabelCache();
        _cachedFontSize = fontSize;
        _cachedFontFamily = fontFamily;
        _cachedSuffix = suffix;
        _cachedStep = step;
    }

    private CachedLabel GetOrCreateLabel(long majorIndex, double value, SKFont font)
    {
        if (_labelCache.TryGetValue(majorIndex, out CachedLabel existing)) return existing;
        if (_labelCache.Count >= MaxCachedLabels) ClearLabelCache();

        // Normalize -0 to 0.
        if (Math.Abs(value) < 1e-9) value = 0;

        Span<char> buffer = stackalloc char[32];
        int written = FormatTickValue(value, _cachedStep, _cachedSuffix, buffer);
        ReadOnlySpan<char> slice = buffer[..written];
        SKTextBlob? blob = written > 0 ? SKTextBlob.Create(slice, font) : null;
        float width = written > 0 ? font.MeasureText(slice) : 0f;
        var entry = new CachedLabel(blob, width);
        _labelCache[majorIndex] = entry;
        return entry;
    }

    private static int FormatTickValue(double value, double step, string suffix, Span<char> into)
    {
        int decimals = step >= 1.0 ? 0
            : step >= 0.1 ? 1
            : step >= 0.01 ? 2
            : 3;
        double rounded = Math.Round(value, decimals);
        if (Math.Abs(rounded) < 1e-9) rounded = 0;

        string format = decimals switch
        {
            0 => "0",
            1 => "0.#",
            2 => "0.##",
            _ => "0.###",
        };
        if (!rounded.TryFormat(into, out int written, format, CultureInfo.InvariantCulture)) return 0;
        if (suffix.Length > 0 && written + suffix.Length <= into.Length)
        {
            suffix.AsSpan().CopyTo(into[written..]);
            written += suffix.Length;
        }

        return written;
    }

    private static long ModPositive(long value, int modulus)
    {
        long r = value % modulus;
        return r < 0 ? r + modulus : r;
    }

    private void ClearLabelCache()
    {
        foreach (CachedLabel cached in _labelCache.Values) cached.Blob?.Dispose();
        _labelCache.Clear();
    }

    protected override void OnDetached()
    {
        ClearLabelCache();
        base.OnDetached();
    }

    private readonly record struct CachedLabel(SKTextBlob? Blob, float Width);
}
