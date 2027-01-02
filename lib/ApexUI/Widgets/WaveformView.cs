namespace ApexUI.Widgets;

/// Renders a 1D peak/envelope waveform (mono bipolar or unipolar bars) with optional
/// selection highlight and interactive playhead scrubbing.
public class WaveformView : Widget
{
    private ReadOnlyMemory<float> _peaks;
    private bool _scrubbing;

    public ReadOnlyMemory<float> Peaks
    {
        get => _peaks;
        set
        {
            _peaks = value;
            Invalidate();
        }
    }

    /// Normalized playhead position in [0..1], or negative to hide the playhead.
    public float Playhead
    {
        get;
        set
        {
            float clamped = value < 0f ? -1f : Math.Clamp(value, 0f, 1f);
            SetRenderProperty(ref field, clamped);
        }
    } = -1f;

    /// When true, bars extend symmetrically above and below the center line; otherwise from the bottom edge.
    public bool Bipolar
    {
        get;
        set => SetRenderProperty(ref field, value);
    } = true;

    public bool ShowCenterLine
    {
        get;
        set => SetRenderProperty(ref field, value);
    } = true;

    /// When true, clicking or dragging scrubs the playhead and raises <see cref="Scrubbed"/>.
    public bool Interactive
    {
        get;
        set
        {
            if (SetRenderProperty(ref field, value))
            {
                Focusable = value;
                Cursor = value ? CursorShape.Hand : null;
            }
        }
    } = true;

    /// Optional highlight selection start in [0..1] (negative disables selection).
    public float SelectionStart
    {
        get;
        set => SetRenderProperty(ref field, value < 0f ? -1f : Math.Clamp(value, 0f, 1f));
    } = -1f;

    /// Optional highlight selection end in [0..1] (negative disables selection).
    public float SelectionEnd
    {
        get;
        set => SetRenderProperty(ref field, value < 0f ? -1f : Math.Clamp(value, 0f, 1f));
    } = -1f;

    public SKColor? AccentColor
    {
        get;
        set => SetRenderProperty(ref field, value);
    }

    public Func<Theme, SKColor>? AccentColorSource
    {
        get;
        set => SetRenderProperty(ref field, value);
    }

    public string EmptyText
    {
        get;
        set => SetRenderProperty(ref field, value ?? "");
    } = "";

    public event Action<float>? Scrubbed;
    public event Action? ScrubEnded;

    public WaveformView()
    {
        MinWidth = 80f;
        MinHeight = 28f;
        Focusable = true;
        Cursor = CursorShape.Hand;
    }

    protected override Thickness DefaultPadding(Theme theme) => new(theme.SpacingXs);
    protected override float DefaultCornerRadius(Theme theme) => theme.CornerRadiusSmall;

    // ── Fluent ───────────────────────────────────────────────────────────────

    public WaveformView WithPeaks(ReadOnlyMemory<float> peaks) { Peaks = peaks; return this; }
    public WaveformView WithPlayhead(float position)           { Playhead = position; return this; }
    public WaveformView WithBipolar(bool bipolar)              { Bipolar = bipolar; return this; }
    public WaveformView WithInteractive(bool interactive)      { Interactive = interactive; return this; }
    public WaveformView WithAccentColor(SKColor? color)        { AccentColor = color; return this; }
    public WaveformView WithEmptyText(string text)             { EmptyText = text; return this; }

    public WaveformView WithSelection(float start, float end)
    {
        SelectionStart = start;
        SelectionEnd = end;
        return this;
    }

    public WaveformView OnScrub(Action<float> action)
    {
        Scrubbed += action;
        return this;
    }

    // ── Input ────────────────────────────────────────────────────────────────

    protected internal override Axes TouchDragAt(float x, float y) => Interactive ? Axes.Horizontal : Axes.None;

    protected override void OnPointerPressed(PointerEventArgs e)
    {
        if (!Interactive || e.Button != PointerButton.Left) return;
        e.Handled = true;
        _scrubbing = true;
        CapturePointer();
        ScrubToX(e.X);
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        if (!_scrubbing) return;
        e.Handled = true;
        ScrubToX(e.X);
    }

    protected override void OnPointerReleased(PointerEventArgs e)
    {
        if (!_scrubbing) return;
        e.Handled = true;
        _scrubbing = false;
        ReleasePointerCapture();
        ScrubEnded?.Invoke();
    }

    protected override void OnPointerCaptureLost()
    {
        if (!_scrubbing) return;
        _scrubbing = false;
        ScrubEnded?.Invoke();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (!Interactive || e.Modifiers != KeyModifiers.None) return;
        float current = Playhead < 0f ? 0f : Playhead;
        float next;
        switch (e.Key)
        {
            case Key.Left:  next = Math.Clamp(current - 0.05f, 0f, 1f); break;
            case Key.Right: next = Math.Clamp(current + 0.05f, 0f, 1f); break;
            case Key.Home:  next = 0f; break;
            case Key.End:   next = 1f; break;
            default: return;
        }

        e.Handled = true;
        Playhead = next;
        Scrubbed?.Invoke(next);
    }

    // ── Layout ───────────────────────────────────────────────────────────────

    protected override Size MeasureCore(Size available)
    {
        float w = float.IsNaN(Width)
            ? (float.IsInfinity(available.Width) ? 240f : MathF.Max(MinWidth, available.Width))
            : Width;
        float h = float.IsNaN(Height) ? 48f : Height;
        return new Size(w, MathF.Max(MinHeight, h));
    }

    // ── Drawing (zero-allocation) ────────────────────────────────────────────

    protected override void DrawCore(DrawContext ctx)
    {
        Rect bounds = LayoutBounds;
        if (bounds.Width <= 1f || bounds.Height <= 1f) return;

        Theme t = ctx.Theme;
        float radius = CornerRadius;

        ctx.FillRoundRect(bounds, radius, t.Background);
        ctx.StrokeRoundRect(bounds, radius, t.Border, 1f);

        Rect content = ContentBounds;
        if (content.Width <= 1f || content.Height <= 1f) return;

        using (ctx.PushClip(content))
        {
            if (SelectionStart >= 0f && SelectionEnd > SelectionStart)
            {
                float sx = content.X + SelectionStart * content.Width;
                float sw = (SelectionEnd - SelectionStart) * content.Width;
                ctx.FillRect(new Rect(sx, content.Y, sw, content.Height), t.Selection);
            }

            if (ShowCenterLine && Bipolar)
            {
                ctx.DrawLine(content.X, content.CenterY, content.Right, content.CenterY, t.BorderSubtle, 1f, SKStrokeCap.Butt);
            }

            ReadOnlySpan<float> peaks = _peaks.Span;
            if (peaks.Length == 0)
            {
                if (!string.IsNullOrEmpty(EmptyText))
                    ctx.DrawText(EmptyText, content, t.OnSurfaceMuted, t.FontSizeSmall, align: SKTextAlign.Center);
            }
            else
            {
                SKColor barColor = AccentColorSource?.Invoke(t) ?? AccentColor ?? t.Primary;
                if (!IsEnabledInTree) barColor = barColor.WithAlpha(0.45f);

                int maxBars = Math.Max(1, (int)MathF.Floor(content.Width / 2.5f));
                int barCount = Math.Min(peaks.Length, maxBars);
                float slotW = content.Width / barCount;
                float barW = MathF.Max(1.25f, slotW * 0.62f);
                float halfOffset = (slotW - barW) * 0.5f;
                float maxBarH = MathF.Max(2f, content.Height - 2f);

                for (int i = 0; i < barCount; i++)
                {
                    int startIdx = (int)((long)i * peaks.Length / barCount);
                    int endIdx = Math.Max(startIdx + 1, (int)((long)(i + 1) * peaks.Length / barCount));
                    float amp = 0f;
                    for (int k = startIdx; k < endIdx && k < peaks.Length; k++)
                    {
                        float v = MathF.Abs(peaks[k]);
                        if (v > amp) amp = v;
                    }

                    amp = Math.Clamp(amp, 0f, 1f);
                    float bh = MathF.Max(2f, amp * maxBarH);
                    float x = content.X + i * slotW + halfOffset;
                    float y = Bipolar
                        ? content.CenterY - bh * 0.5f
                        : content.Bottom - bh;

                    ctx.FillRect(new Rect(x, y, barW, bh), barColor);
                }
            }

            if (Playhead >= 0f)
            {
                float px = content.X + Playhead * content.Width;
                ctx.DrawLine(px, content.Y, px, content.Bottom, t.OnSurface, 1.5f, SKStrokeCap.Butt);
            }
        }
    }

    private void ScrubToX(float x)
    {
        Rect content = ContentBounds;
        if (content.Width <= 0f) return;
        float pos = Math.Clamp((x - content.X) / content.Width, 0f, 1f);
        Playhead = pos;
        Scrubbed?.Invoke(pos);
    }
}
