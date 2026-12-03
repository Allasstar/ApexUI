namespace ApexUI.Widgets;

// ── Shared popup-list building blocks used by Dropdown<T> and ContextMenu ─────

/// Popup panel shared by Dropdown and ContextMenu: Surface background + border + a column of items.
/// Sizes to content height, capped at maxHeight (scrollable beyond it). Width auto-fits content, floored at minWidth.
internal sealed class MenuList : Widget
{
    private readonly Column _column;
    private readonly Scroll _scroll;
    private Widget? _header;

    public MenuList(float minWidth = 160f, float maxHeight = 280f)
    {
        BackgroundSource = t => t.Surface;
        MinWidth         = minWidth;
        MaxHeight        = maxHeight;

        _column = new Column { Spacing = 2f };
        // Scroll keeps the list scrollable when items exceed maxHeight.
        _scroll = new Scroll(_column).HideScrollbar();
        AddChild(_scroll);
    }

    public Widget? Header
    {
        get => _header;
        set
        {
            if (ReferenceEquals(_header, value)) return;
            if (_header is not null) RemoveChild(_header);
            _header = value;
            if (_header is not null) AddChild(_header);
            InvalidateLayout();
        }
    }

    public bool ShowScrollbar
    {
        get => _scroll.ShowScrollbar;
        set => _scroll.ShowScrollbar = value;
    }

    public void Add(Widget item)               => _column.Add(item);
    public void Clear()                        => _column.RemoveAllChildren();
    public void ScrollToTop()                  => _scroll.ScrollTo(0f, 0f);
    public void ScrollIntoView(Widget target)  => _scroll.ScrollIntoView(target);

    protected override Thickness DefaultPadding(Theme theme) => theme.PopupPadding;
    protected override float DefaultCornerRadius(Theme theme) => theme.CornerRadiusPopup;

    // Infinite height makes the Scroll report the items' natural height; MaxHeight caps it.
    protected override Size MeasureCore(Size available)
    {
        float width = float.IsFinite(available.Width) ? available.Width : 0f;
        if (_header is null)
        {
            _scroll.Measure(new Size(available.Width, float.PositiveInfinity));
            return new Size(Math.Max(width, _scroll.DesiredSize.Width), _scroll.DesiredSize.Height);
        }

        _header.Measure(new Size(available.Width, float.PositiveInfinity));
        _scroll.Measure(new Size(available.Width, float.PositiveInfinity));
        float w = Math.Max(width, Math.Max(_header.DesiredSize.Width, _scroll.DesiredSize.Width));
        float h = _header.DesiredSize.Height + Theme.SpacingXs + _scroll.DesiredSize.Height;
        return new Size(w, h);
    }

    protected override void ArrangeCore(Rect content)
    {
        if (_header is null)
        {
            _scroll.Arrange(content);
            return;
        }

        float headerH = _header.DesiredSize.Height;
        _header.Arrange(new Rect(content.X, content.Y, content.Width, headerH));
        float scrollY = content.Y + headerH + Theme.SpacingXs;
        float scrollH = Math.Max(0f, content.Bottom - scrollY);
        _scroll.Arrange(new Rect(content.X, scrollY, content.Width, scrollH));
    }

    // ── Drawing ───────────────────────────────────────────────────────────────
    // Widget.Draw() renders the Surface background before calling DrawCore.
    // We draw the border on top of it here.

    protected override void DrawCore(DrawContext ctx)
        => ctx.StrokeRoundRect(LayoutBounds, CornerRadius, ctx.Theme.BorderSubtle);
}

/// Shared clickable row for Dropdown and ContextMenu.
/// When isChecked is provided, 20 px on the left is reserved for a ✓ indicator.
/// When drawPreview is provided, a square preview slot sits between the check indicator and the label.
internal sealed class MenuItemWidget : Widget
{
    private readonly Func<bool>? _isChecked;
    private readonly Action _onActivate;
    private readonly Action<DrawContext, Rect>? _drawPreview;
    private readonly float _previewSize;
    private readonly Label _label;

    private const float CheckW = 20f;

    public MenuItemWidget(
        string text,
        Action onActivate,
        bool enabled = true,
        Func<bool>? isChecked = null,
        Action<DrawContext, Rect>? drawPreview = null,
        float previewSize = float.NaN)
    {
        _isChecked   = isChecked;
        _onActivate  = onActivate;
        _drawPreview = drawPreview;
        _previewSize = previewSize;

        IsEnabled = enabled;
        _label = new Label
        {
            Text             = text,
            IsHitTestVisible = false,
            ColorSource      = t => IsEnabledInTree ? t.OnSurface : t.OnSurfaceMuted,
        };
        AddChild(_label);
    }

    public bool IsHighlighted
    {
        get;
        set => SetRenderProperty(ref field, value);
    }

    private float ResolvePreviewSize(Theme theme) => float.IsNaN(_previewSize) ? theme.SwatchSize : _previewSize;

    // Extra left padding holds the check indicator and optional leading preview.
    protected override Thickness DefaultPadding(Theme theme)
    {
        var p = theme.MenuItemPadding;
        float left = p.Left;
        if (_isChecked is not null) left += CheckW;
        if (_drawPreview is not null)
        {
            float preview = ResolvePreviewSize(theme);
            if (preview > 0f) left += preview + theme.SpacingSm;
        }
        return p with { Left = left };
    }

    protected override float DefaultCornerRadius(Theme theme) => theme.CornerRadiusControl;

    protected override Size MeasureCore(Size available)
    {
        _label.Measure(available);
        float h = _label.DesiredSize.Height;
        if (_drawPreview is not null)
        {
            float preview = ResolvePreviewSize(Theme);
            if (preview > h) h = preview;
        }
        return new Size(_label.DesiredSize.Width, h);
    }

    protected override void ArrangeCore(Rect content)
    {
        float labelH = _label.DesiredSize.Height;
        float y = content.Y + (content.Height - labelH) * 0.5f;
        _label.Arrange(new Rect(content.X, y, content.Width, labelH));
    }

    protected override void OnClick(PointerEventArgs e)
    {
        if (!IsEnabledInTree) return;
        e.Handled = true;
        _onActivate();
    }

    protected override void DrawCore(DrawContext ctx)
    {
        var t  = ctx.Theme;
        var bg = !IsEnabledInTree ? SKColor.Empty
               : IsPressed ? t.SurfacePressed
               : IsHovered || IsHighlighted ? t.SurfaceHover
               : SKColor.Empty;

        if (bg != SKColor.Empty)
            ctx.FillRoundRect(LayoutBounds, CornerRadius, bg);

        if (_isChecked is not null && _isChecked())
            ctx.FillCircle(LayoutBounds.X + t.MenuItemPadding.Left + CheckW * 0.5f, LayoutBounds.CenterY, 4f, t.Primary);

        if (_drawPreview is not null)
        {
            float preview = ResolvePreviewSize(t);
            if (preview > 0f)
            {
                float px = LayoutBounds.X + t.MenuItemPadding.Left + (_isChecked is null ? 0f : CheckW);
                float py = LayoutBounds.CenterY - preview * 0.5f;
                ctx.Canvas.Save();
                _drawPreview(ctx, new Rect(px, py, preview, preview));
                ctx.Canvas.Restore();
            }
        }
    }
}

/// Divider between groups of menu items, inset from the panel's edges.
internal sealed class MenuSeparator : Separator
{
    protected override Thickness DefaultPadding(Theme theme) => new(theme.SpacingXs, theme.SpacingXs * 0.5f);
}

/// Compact non-interactive section header inside a menu list.
internal sealed class MenuHeaderWidget : Widget
{
    public MenuHeaderWidget(string text)
    {
        IsHitTestVisible = false;
        AddChild(new Label { Text = text, Role = TextRole.Small, Bold = true, IsHitTestVisible = false });
    }

    protected override Thickness DefaultPadding(Theme theme)
    {
        var p = theme.MenuItemPadding;
        return new Thickness(p.Left, theme.SpacingXs, p.Right, theme.SpacingXs * 0.5f);
    }
}
