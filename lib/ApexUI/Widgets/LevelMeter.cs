namespace ApexUI.Widgets;

/// Horizontal or vertical real-time level meter with peak-hold indicator and warning/danger zones.
public class LevelMeter : Widget
{
    public float Value
    {
        get;
        set => SetRenderProperty(ref field, Math.Clamp(float.IsFinite(value) ? value : 0f, 0f, 1f));
    }

    /// Optional peak-hold marker in [0..1], or negative to hide.
    public float PeakHold
    {
        get;
        set
        {
            float next = value < 0f || !float.IsFinite(value) ? -1f : Math.Clamp(value, 0f, 1f);
            SetRenderProperty(ref field, next);
        }
    } = -1f;

    public Orientation Orientation
    {
        get;
        set => SetLayoutProperty(ref field, value);
    } = Orientation.Horizontal;

    public bool Segmented
    {
        get;
        set => SetRenderProperty(ref field, value);
    } = true;

    public int SegmentCount
    {
        get;
        set => SetRenderProperty(ref field, Math.Clamp(value, 4, 64));
    } = 16;

    public float WarningThreshold
    {
        get;
        set => SetRenderProperty(ref field, Math.Clamp(value, 0f, 1f));
    } = 0.70f;

    public float DangerThreshold
    {
        get;
        set => SetRenderProperty(ref field, Math.Clamp(value, 0f, 1f));
    } = 0.90f;

    public LevelMeter()
    {
        IsHitTestVisible = false;
    }

    protected override float DefaultCornerRadius(Theme theme) => theme.CornerRadiusSmall;

    // ── Fluent ───────────────────────────────────────────────────────────────

    public LevelMeter WithValue(float value)                     { Value = value; return this; }
    public LevelMeter WithPeakHold(float peak)                   { PeakHold = peak; return this; }
    public LevelMeter WithOrientation(Orientation orientation)   { Orientation = orientation; return this; }
    public LevelMeter WithSegmented(bool segmented, int count = 16)
    {
        Segmented = segmented;
        SegmentCount = count;
        return this;
    }

    public LevelMeter WithThresholds(float warning, float danger)
    {
        WarningThreshold = warning;
        DangerThreshold = danger;
        return this;
    }

    public LevelMeter Bind(Bindable<float> source)
    {
        Value = source.Value;
        Observe(source, v => Value = v);
        return this;
    }

    // ── Layout ───────────────────────────────────────────────────────────────

    protected override Size MeasureCore(Size available)
    {
        float thickness = MathF.Max(10f, Theme.ProgressBarHeight + 4f);
        if (Orientation == Orientation.Horizontal)
        {
            float w = float.IsNaN(Width)
                ? (float.IsInfinity(available.Width) ? 120f : MathF.Max(48f, available.Width))
                : Width;
            float h = float.IsNaN(Height) ? thickness : Height;
            return new Size(w, h);
        }
        else
        {
            float w = float.IsNaN(Width) ? thickness : Width;
            float h = float.IsNaN(Height)
                ? (float.IsInfinity(available.Height) ? 120f : MathF.Max(48f, available.Height))
                : Height;
            return new Size(w, h);
        }
    }

    // ── Drawing (zero-allocation) ────────────────────────────────────────────

    protected override void DrawCore(DrawContext ctx)
    {
        Rect bounds = LayoutBounds;
        if (bounds.Width <= 2f || bounds.Height <= 2f) return;

        Theme t = ctx.Theme;
        float radius = CornerRadius;

        ctx.FillRoundRect(bounds, radius, t.Background);
        ctx.StrokeRoundRect(bounds, radius, t.Border, 1f);

        Rect inner = bounds.Deflate(new Thickness(2f));
        if (inner.Width <= 1f || inner.Height <= 1f) return;

        bool horizontal = Orientation == Orientation.Horizontal;
        float warn = MathF.Min(WarningThreshold, DangerThreshold);
        float danger = MathF.Max(WarningThreshold, DangerThreshold);

        if (Segmented)
        {
            DrawSegmented(ctx, t, inner, horizontal, warn, danger);
        }
        else
        {
            DrawContinuous(ctx, t, inner, horizontal, warn, danger);
        }

        if (PeakHold > 0f)
        {
            SKColor peakColor = ZoneColor(t, PeakHold, warn, danger);
            if (horizontal)
            {
                float px = inner.X + PeakHold * MathF.Max(0f, inner.Width - 2f);
                ctx.FillRect(new Rect(px, inner.Y, 2f, inner.Height), peakColor);
            }
            else
            {
                float py = inner.Bottom - PeakHold * MathF.Max(0f, inner.Height - 2f) - 2f;
                ctx.FillRect(new Rect(inner.X, py, inner.Width, 2f), peakColor);
            }
        }
    }

    private void DrawSegmented(DrawContext ctx, Theme t, Rect inner, bool horizontal, float warn, float danger)
    {
        int count = SegmentCount;
        const float gap = 1.5f;
        float length = horizontal ? inner.Width : inner.Height;
        float segLen = (length - gap * (count - 1)) / count;
        if (segLen < 1f)
        {
            DrawContinuous(ctx, t, inner, horizontal, warn, danger);
            return;
        }

        for (int i = 0; i < count; i++)
        {
            float frac = (i + 1f) / count;
            bool lit = Value >= (i + 0.35f) / count && Value > 0.001f;
            SKColor col = lit ? ZoneColor(t, frac, warn, danger) : t.Surface;

            if (horizontal)
            {
                float x = inner.X + i * (segLen + gap);
                ctx.FillRect(new Rect(x, inner.Y, segLen, inner.Height), col);
            }
            else
            {
                float y = inner.Bottom - (i + 1) * segLen - i * gap;
                ctx.FillRect(new Rect(inner.X, y, inner.Width, segLen), col);
            }
        }
    }

    private void DrawContinuous(DrawContext ctx, Theme t, Rect inner, bool horizontal, float warn, float danger)
    {
        if (Value <= 0.001f) return;

        DrawZoneSpan(ctx, inner, horizontal, 0f, MathF.Min(Value, warn), t.Success);
        if (Value > warn)
            DrawZoneSpan(ctx, inner, horizontal, warn, MathF.Min(Value, danger), t.Warning);
        if (Value > danger)
            DrawZoneSpan(ctx, inner, horizontal, danger, Value, t.Danger);
    }

    private static void DrawZoneSpan(DrawContext ctx, Rect inner, bool horizontal, float from, float to, SKColor color)
    {
        if (to <= from) return;
        if (horizontal)
        {
            float x = inner.X + from * inner.Width;
            float w = (to - from) * inner.Width;
            ctx.FillRect(new Rect(x, inner.Y, w, inner.Height), color);
        }
        else
        {
            float h = (to - from) * inner.Height;
            float y = inner.Bottom - to * inner.Height;
            ctx.FillRect(new Rect(inner.X, y, inner.Width, h), color);
        }
    }

    private static SKColor ZoneColor(Theme t, float level, float warn, float danger)
        => level >= danger ? t.Danger
            : level >= warn ? t.Warning
            : t.Success;
}
