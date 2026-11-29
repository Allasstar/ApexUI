namespace ApexUI.Widgets;

/// A nested, indented collapsible sub-card for grouping related rows inside a Section.
public class SubSection : Widget
{
    private sealed class SubHeader : Widget
    {
        private readonly SubSection _owner;
        private readonly Label _title;

        public SubHeader(SubSection owner, string title)
        {
            _owner = owner;
            _title = new Label
            {
                Text = title,
                Role = TextRole.Small,
                Bold = true,
                Ellipsis = true,
                IsHitTestVisible = false,
                VAlign = VAlign.Center,
            };
            AddChild(_title);
            Focusable = true;
            Cursor = CursorShape.Hand;
        }

        public string Title
        {
            get => _title.Text;
            set => _title.Text = value;
        }

        protected override Thickness DefaultPadding(Theme theme) => new(theme.SpacingSm, theme.SpacingXs);

        private float ChevronRoom => Theme.IconSize + Theme.SpacingXs;

        protected override Size MeasureCore(Size available)
        {
            _title.Measure(new Size(Math.Max(0f, available.Width - ChevronRoom), available.Height));
            return new Size(_title.DesiredSize.Width + ChevronRoom, Math.Max(_title.DesiredSize.Height, Theme.IconSize));
        }

        protected override void ArrangeCore(Rect r)
            => _title.Arrange(new Rect(r.X + ChevronRoom, r.Y, Math.Max(0f, r.Width - ChevronRoom), r.Height));

        protected override void OnClick(PointerEventArgs e)
        {
            e.Handled = true;
            _owner.IsExpanded = !_owner.IsExpanded;
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (!Activation.IsActivationKey(e)) return;
            e.Handled = true;
            _owner.IsExpanded = !_owner.IsExpanded;
        }

        protected override void DrawCore(DrawContext ctx)
        {
            Theme t = ctx.Theme;
            Rect b = LayoutBounds;
            if (IsPressed || IsHovered)
                ctx.FillRoundRect(b, t.CornerRadiusControl, t.OnSurface.WithAlpha(IsPressed ? 0.10f : 0.05f));

            Rect c = ContentBounds;
            float cx = c.X + t.IconSize * 0.5f;
            float cy = c.CenterY;
            float arm = t.IconSize * 0.20f;
            SKColor color = IsHovered || _owner.IsExpanded ? t.OnSurface : t.OnSurfaceMuted;
            if (_owner.IsExpanded)
            {
                ctx.DrawChevron(cx, cy, arm, pointUp: false, color, 1.5f);
                return;
            }

            ctx.DrawLine(cx - arm * 0.5f, cy - arm, cx + arm * 0.5f, cy, color, 1.5f);
            ctx.DrawLine(cx + arm * 0.5f, cy, cx - arm * 0.5f, cy + arm, color, 1.5f);
        }
    }

    private readonly SubHeader _header;

    public SubSection(string title, Widget content, bool expanded = true)
    {
        _header = new SubHeader(this, title);
        Content = content;
        IsExpanded = expanded;
        content.IsVisible = expanded;
        AddChild(_header);
        AddChild(content);
    }

    public Widget Header => _header;

    public Widget Content { get; }

    public string Title
    {
        get => _header.Title;
        set => _header.Title = value;
    }

    public bool IsExpanded
    {
        get;
        set
        {
            if (field == value) return;
            field = value;
            Content.IsVisible = value;
            _header.Invalidate();
            ExpandedChanged?.Invoke(value);
        }
    }

    public event Action<bool>? ExpandedChanged;

    public SubSection WithExpanded(bool expanded) { IsExpanded = expanded; return this; }
    public SubSection OnExpandedChange(Action<bool> a) { ExpandedChanged += a; return this; }

    protected override Size MeasureCore(Size available)
    {
        float indent = Theme.SubSectionIndent;
        float pad = Theme.SpacingSm;
        float innerW = Math.Max(0f, available.Width - indent);
        _header.Measure(new Size(innerW, available.Height));
        float height = _header.DesiredSize.Height;
        float width = _header.DesiredSize.Width + indent;
        if (Content.IsVisible)
        {
            float contentW = Math.Max(0f, innerW - pad * 2f);
            Content.Measure(new Size(contentW, Math.Max(0f, available.Height - height - pad)));
            height += Content.DesiredSize.Height + pad;
            width = Math.Max(width, Content.DesiredSize.Width + pad * 2f + indent);
        }

        return new Size(float.IsInfinity(available.Width) ? width : available.Width, height);
    }

    protected override void ArrangeCore(Rect r)
    {
        float indent = Theme.SubSectionIndent;
        float pad = Theme.SpacingSm;
        float cardX = r.X + indent;
        float cardW = Math.Max(0f, r.Width - indent);
        float headerH = _header.DesiredSize.Height;
        _header.Arrange(new Rect(cardX, r.Y, cardW, headerH));
        if (Content.IsVisible)
        {
            float contentW = Math.Max(0f, cardW - pad * 2f);
            float contentH = Math.Max(0f, r.Height - headerH - pad);
            Content.Arrange(new Rect(cardX + pad, r.Y + headerH, contentW, contentH));
        }
    }

    protected override void DrawCore(DrawContext ctx)
    {
        Theme t = ctx.Theme;
        float indent = t.SubSectionIndent;
        var card = new Rect(LayoutBounds.X + indent, LayoutBounds.Y, Math.Max(0f, LayoutBounds.Width - indent), LayoutBounds.Height);
        ctx.FillRoundRect(card, t.CornerRadiusControl, t.OnSurface.WithAlpha(0.03f));
        ctx.StrokeRoundRect(card, t.CornerRadiusControl, t.BorderSubtle);
    }
}
