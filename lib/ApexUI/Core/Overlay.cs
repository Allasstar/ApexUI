namespace ApexUI.Core;

/// Which edge of the anchor widget the overlay content attaches to.
public enum OverlayAnchor { BelowAnchor, AboveAnchor, RightOfAnchor, LeftOfAnchor }

/// Floating z-layer that renders above the entire widget tree.
/// UiHost draws all open overlays after the root tree,
/// so they bypass any clip accumulated by parent panels.
///
/// Usage:
///   var ov = new Overlay { IsModal = true, ContentHAlign = HAlign.Center, ContentVAlign = VAlign.Center };
///   ov.Content = myDialogWidget;
///   button.Click += _ => ov.Open(button.Host!);
public class Overlay : Widget
{
    private Widget? _content;

    /// The floating panel shown when this overlay is open.
    public Widget? Content
    {
        get => _content;
        set
        {
            if (_content is not null) RemoveChild(_content);
            _content = value;
            if (_content is not null) AddChild(_content);
            InvalidateLayout();
        }
    }

    /// Widget used to anchor the content position (optional).
    public Widget? Anchor { get; set => SetLayoutProperty(ref field, value); }

    /// Which edge of Anchor to place Content against. Ignored when Anchor is null.
    public OverlayAnchor AnchorEdge { get; set => SetLayoutProperty(ref field, value); } = OverlayAnchor.BelowAnchor;

    /// Explicit screen position used when Anchor is null and alignment is Left/Top.
    public float PositionX { get; set => SetLayoutProperty(ref field, value); }
    public float PositionY { get; set => SetLayoutProperty(ref field, value); }

    /// Content alignment on screen when Anchor is null.
    public HAlign ContentHAlign { get; set => SetLayoutProperty(ref field, value); } = HAlign.Left;
    public VAlign ContentVAlign { get; set => SetLayoutProperty(ref field, value); } = VAlign.Top;

    /// Draws a semi-transparent backdrop behind Content.
    public bool IsModal { get; set => SetRenderProperty(ref field, value); }

    /// Pressing any pointer button outside Content closes the overlay (default true).
    public bool DismissOnClickOutside { get; set; } = true;

    /// Presses outside Content reach the widgets below instead of the backdrop, so the overlay floats over a window
    /// that stays usable (a popover next to a canvas). With DismissOnClickOutside such a press also closes it, unless
    /// KeepOpenOnPress says otherwise for the widget pressed. Ignored while IsModal.
    public bool ClickThrough { get; set; }

    /// For a ClickThrough overlay: true keeps it open on a press on this widget (null: nothing was hit).
    public Func<Widget?, bool>? KeepOpenOnPress { get; set; }

    internal bool PassesPresses => ClickThrough && !IsModal;

    /// When Anchor is set, stretches Content to match the anchor's width (e.g. for dropdowns).
    public bool MatchAnchorWidth { get; set => SetLayoutProperty(ref field, value); }

    public event Action? Closed;

    public Overlay()
    {
        IsVisible = false;
    }

    public override Widget? HitTest(float x, float y)
    {
        var hit = base.HitTest(x, y);
        return PassesPresses && hit == this ? null : hit;
    }

    // Events from Content bubble here too; only a press on the backdrop itself dismisses.
    protected override void OnPointerPressed(PointerEventArgs e)
    {
        if (e.Source != this || !DismissOnClickOutside) return;
        e.Handled = true;
        Close();
    }

    /// Show this overlay above everything else in host's window.
    /// The overlay stays attached to host after Close, like a hidden widget, so its content
    /// keeps its state and resources for the next Open. Detach releases it.
    public void Open(UiHost host)
    {
        if (Host is not null && Host != host) Detach();
        AttachToHost(host);
        IsVisible = true;
        host.ShowOverlay(this);
    }

    /// Open and anchor Content below/above/beside the given widget, in the anchor's window.
    public void Open(Widget anchor, OverlayAnchor edge = OverlayAnchor.BelowAnchor)
    {
        var host = anchor.Host
            ?? throw new InvalidOperationException("The anchor widget is not shown by a UiHost.");
        Anchor     = anchor;
        AnchorEdge = edge;
        Open(host);
    }

    public void Close()
    {
        IsVisible = false;
        Host?.HideOverlay(this);
        Closed?.Invoke();
    }

    /// Closes the overlay if open and detaches it from its host, releasing bindings and owned
    /// resources of its content. Opening it again re-attaches it.
    public void Detach()
    {
        if (Host is null) return;
        if (IsVisible) Close();
        DetachFromHost();
    }

    // ── Layout ────────────────────────────────────────────────────────────────
    // UiHost calls Measure/Arrange with the full logical screen rect,
    // so LayoutBounds = entire screen (needed for backdrop hit-testing).

    protected override Size MeasureCore(Size available)
        => available;

    protected override void ArrangeCore(Rect screen)
    {
        if (_content is null) return;

        var area = Intersect(screen, PlacementArea(Host?.ContentArea ?? screen));
        float x, y;

        if (Anchor is not null)
        {
            var ab = Anchor.WindowBounds;

            // MatchAnchorWidth: measure at anchor width so popup is never narrower than trigger.
            var measureSize = MatchAnchorWidth
                ? new Size(ab.Width, float.PositiveInfinity)
                : Size.Infinite;
            var cs = MeasureContent(measureSize, area, 0f);

            (x, y) = AnchorEdge switch
            {
                OverlayAnchor.AboveAnchor   => (ab.X,            ab.Y - cs.Height),
                OverlayAnchor.RightOfAnchor => (ab.Right,        ab.Y),
                OverlayAnchor.LeftOfAnchor  => (ab.X - cs.Width, ab.Y),
                _                           => (ab.X,            ab.Bottom),  // BelowAnchor
            };

            x = Math.Clamp(x, area.X, Math.Max(area.X, area.Right  - cs.Width));
            y = Math.Clamp(y, area.Y, Math.Max(area.Y, area.Bottom - cs.Height));

            _content.Arrange(new Rect(x, y, cs.Width, cs.Height));
        }
        else
        {
            var cs = MeasureContent(Size.Infinite, area, ContentHAlign == HAlign.Center ? Theme.SpacingMd : 0f);

            x = ContentHAlign switch
            {
                HAlign.Center  => area.CenterX - cs.Width  * 0.5f,
                HAlign.Right   => area.Right   - cs.Width,
                HAlign.Stretch => area.X,
                _              => PositionX,
            };
            y = ContentVAlign switch
            {
                VAlign.Center  => area.CenterY - cs.Height * 0.5f,
                VAlign.Bottom  => area.Bottom  - cs.Height,
                VAlign.Stretch => area.Y,
                _              => PositionY,
            };

            x = Math.Clamp(x, area.X, Math.Max(area.X, area.Right  - cs.Width));
            y = Math.Clamp(y, area.Y, Math.Max(area.Y, area.Bottom - cs.Height));

            _content.Arrange(new Rect(x, y, cs.Width, cs.Height));
        }
    }

    /// Where Content may go: the window without system bars and the on-screen keyboard. The backdrop covers all of it.
    protected virtual Rect PlacementArea(Rect contentArea) => contentArea;

    private static Rect Intersect(Rect a, Rect b)
    {
        float x = Math.Max(a.X, b.X), y = Math.Max(a.Y, b.Y);
        return new Rect(x, y, Math.Max(0f, Math.Min(a.Right, b.Right) - x), Math.Max(0f, Math.Min(a.Bottom, b.Bottom) - y));
    }

    // Natural size, or measured again at what the window leaves when that is less (a dialog on a phone).
    private Size MeasureContent(Size natural, Rect area, float margin)
    {
        _content!.Measure(natural);
        var   size      = _content.DesiredSize;
        float maxWidth  = Math.Max(0f, area.Width  - 2f * margin);
        float maxHeight = Math.Max(0f, area.Height - 2f * margin);
        if (size.Width <= maxWidth && size.Height <= maxHeight) return size;
        _content.Measure(new Size(Math.Min(size.Width, maxWidth), size.Height > maxHeight ? maxHeight : natural.Height));
        return _content.DesiredSize;
    }

    // ── Drawing ───────────────────────────────────────────────────────────────

    protected override void DrawCore(DrawContext ctx)
    {
        var t = ctx.Theme;
        if (IsModal)
            ctx.FillRect(LayoutBounds, t.Scrim);

        if (_content is not null)
            ctx.DrawShadow(_content.LayoutBounds.Translate(0, t.ShadowOffsetY), _content.CornerRadius, t.ShadowBlur, t.Shadow);
    }
}
