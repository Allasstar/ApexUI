namespace ApexUI.Widgets;

/// A two-column inspector row with a fixed label/control width split (Theme.PropertyLabelRatio, default 38/62).
/// The left label is right-aligned and elides gracefully when narrow; the right control fills the control column.
/// Right-clicking the label forwards to the control's ResetHook, and dragging the label scrubs a NumberField control.
public class PropertyRow : Widget
{
    private readonly NumberField? _scrubTarget;
    private bool _scrubbing;

    public PropertyRow(string label, Widget control)
    {
        Control = control;
        Label = new Label
        {
            Text = label,
            TextAlign = SKTextAlign.Right,
            Ellipsis = true,
            ColorSource = t => t.OnSurfaceMuted,
            Target = control,
        };
        if (control is NumberField nf && !string.IsNullOrEmpty(label))
        {
            _scrubTarget = nf;
            Label.Cursor = CursorShape.ResizeHorizontal;
            Label.TouchDrag = Axes.Horizontal;
            Label.PointerCaptureLost += EndScrub;
        }

        AlignLabelTop = control is PropertyStack;
        AddChild(Label);
        AddChild(control);
    }

    public Label Label { get; }

    public Widget Control { get; }

    /// Overrides Theme.PropertyLabelRatio when set (NaN uses the theme token).
    public float LabelRatio
    {
        get;
        set => SetLayoutProperty(ref field, value);
    } = float.NaN;

    /// Aligns the label with the first row of a multi-row control instead of vertically centering it.
    public bool AlignLabelTop
    {
        get;
        set => SetLayoutProperty(ref field, value);
    }

    public PropertyRow WithLabelRatio(float ratio) { LabelRatio = ratio; return this; }
    public PropertyRow WithTopLabel(bool top = true) { AlignLabelTop = top; return this; }

    protected override Size MeasureCore(Size available)
    {
        float gap = Theme.SpacingSm;
        if (float.IsInfinity(available.Width))
        {
            Label.Measure(available);
            Control.Measure(available);
            return new Size(
                Label.DesiredSize.Width + gap + Control.DesiredSize.Width,
                Math.Max(Label.DesiredSize.Height, Control.DesiredSize.Height));
        }

        (float labelW, float controlW) = SplitWidths(available.Width, gap);
        Label.Measure(new Size(labelW, available.Height));
        Control.Measure(new Size(controlW, available.Height));
        return new Size(available.Width, Math.Max(Label.DesiredSize.Height, Control.DesiredSize.Height));
    }

    protected override void ArrangeCore(Rect r)
    {
        float gap = Theme.SpacingSm;
        (float labelW, float controlW) = SplitWidths(r.Width, gap);

        float labelH = Math.Min(r.Height, Label.DesiredSize.Height);
        float labelY;
        if (AlignLabelTop)
        {
            float firstRowH = Math.Min(r.Height, Theme.FontSizeBody * Theme.LineHeight + Theme.InputPadding.Vertical);
            labelY = r.Y + Math.Max(0f, (firstRowH - labelH) * 0.5f);
        }
        else
        {
            labelY = r.Y + (r.Height - labelH) * 0.5f;
        }

        Label.Arrange(new Rect(r.X, labelY, labelW, labelH));

        float controlX = r.X + labelW + gap;
        float controlH = Control.VAlign == VAlign.Center
            ? Math.Min(r.Height, Control.DesiredSize.Height)
            : r.Height;
        float controlY = Control.VAlign == VAlign.Center
            ? r.Y + (r.Height - controlH) * 0.5f
            : r.Y;
        float arrangedW = Control.HAlign == HAlign.Left
            ? Math.Min(controlW, Control.DesiredSize.Width)
            : controlW;
        Control.Arrange(new Rect(controlX, controlY, arrangedW, controlH));
    }

    protected override void OnPointerPressed(PointerEventArgs e)
    {
        if (_scrubTarget is null || !_scrubTarget.IsEnabledInTree || e.Source != Label || e.Button != PointerButton.Left) return;
        if (!Label.CapturePointer()) return;
        e.Handled = true;
        _scrubbing = true;
        _scrubTarget.BeginExternalScrub(e.X);
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        if (!_scrubbing || _scrubTarget is null) return;
        e.Handled = true;
        _scrubTarget.UpdateExternalScrub(e.X, e.Shift);
    }

    protected override void OnPointerReleased(PointerEventArgs e)
    {
        if (!_scrubbing || _scrubTarget is null) return;
        e.Handled = true;
        EndScrub();
    }

    private void EndScrub()
    {
        if (!_scrubbing || _scrubTarget is null) return;
        _scrubbing = false;
        _scrubTarget.EndExternalScrub();
    }

    protected override void OnDetached() => EndScrub();

    private (float LabelW, float ControlW) SplitWidths(float totalWidth, float gap)
    {
        float ratio = float.IsNaN(LabelRatio) ? Theme.PropertyLabelRatio : Math.Clamp(LabelRatio, 0.1f, 0.8f);
        float usable = Math.Max(0f, totalWidth - gap);
        float labelW = MathF.Floor(usable * ratio);
        return (labelW, Math.Max(0f, usable - labelW));
    }
}
