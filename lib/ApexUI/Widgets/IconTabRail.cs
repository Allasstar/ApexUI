using ApexUI.Layout;

namespace ApexUI.Widgets;

/// A narrow vertical icon rail for switching between inspector or tool panels.
/// Each tab has an icon, a tooltip, an active accent bar, and an optional indicator dot.
public class IconTabRail : Widget
{
    private const float AccentWidth = 2f;
    private const float DotRadius = 2.5f;

    private sealed class RailButton : Widget
    {
        private readonly Icon _icon;
        private readonly Action _onSelect;

        public RailButton(Icon icon, Action onSelect)
        {
            _icon = icon;
            _icon.IsHitTestVisible = false;
            _icon.ColorSource = t => IsActive ? t.Primary : IsHovered ? t.OnSurface : t.OnSurfaceMuted;
            _onSelect = onSelect;
            Focusable = true;
            Cursor = CursorShape.Hand;
            AddChild(_icon);
        }

        public bool IsActive
        {
            get;
            set => SetRenderProperty(ref field, value);
        }

        public bool HasDot
        {
            get;
            set => SetRenderProperty(ref field, value);
        }

        protected override Size MeasureCore(Size available)
        {
            float side = Theme.IconTabRailWidth;
            _icon.Measure(new Size(side, side));
            return new Size(side, side);
        }

        protected override void ArrangeCore(Rect r)
        {
            float iw = _icon.DesiredSize.Width;
            float ih = _icon.DesiredSize.Height;
            _icon.Arrange(new Rect(r.X + (r.Width - iw) * 0.5f, r.Y + (r.Height - ih) * 0.5f, iw, ih));
        }

        protected override void OnClick(PointerEventArgs e)
        {
            e.Handled = true;
            _onSelect();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (!Activation.IsActivationKey(e)) return;
            e.Handled = true;
            _onSelect();
        }

        protected override void DrawCore(DrawContext ctx)
        {
            Theme t = ctx.Theme;
            Rect b = LayoutBounds;
            SKColor bg = IsActive ? t.Surface
                : IsPressed ? t.SurfacePressed
                : IsHovered ? t.SurfaceHover
                : SKColor.Empty;
            if (bg != SKColor.Empty) ctx.FillRect(b, bg);

            if (IsActive)
                ctx.FillRect(new Rect(b.X, b.Y + 4f, AccentWidth, Math.Max(0f, b.Height - 8f)), t.Primary);

            if (HasDot)
            {
                float dx = b.Right - 6f;
                float dy = b.Y + 6f;
                ctx.FillCircle(dx, dy, DotRadius, IsActive ? t.Primary : t.OnSurfaceMuted);
            }
        }
    }

    private readonly Column _buttons = new();
    private readonly List<RailButton> _tabs = [];
    private int _selectedIndex = -1;

    public IconTabRail()
    {
        AddChild(_buttons);
    }

    public int TabCount => _tabs.Count;

    public int SelectedIndex
    {
        get => _selectedIndex;
        set
        {
            if (_tabs.Count == 0) return;
            SelectTab(Math.Clamp(value, 0, _tabs.Count - 1));
        }
    }

    public event Action<int>? SelectionChanged;

    public IconTabRail AddTab(Icon icon, string tooltip, bool hasDot = false)
    {
        int index = _tabs.Count;
        var button = new RailButton(icon, () => SelectTab(index)) { HasDot = hasDot };
        _tabs.Add(button);
        _buttons.Add(new Tooltip(button, tooltip));
        if (_tabs.Count == 1)
        {
            _selectedIndex = 0;
            button.IsActive = true;
        }

        return this;
    }

    public void SetDot(int index, bool visible)
    {
        if ((uint)index >= (uint)_tabs.Count) return;
        _tabs[index].HasDot = visible;
    }

    public bool HasDot(int index) => (uint)index < (uint)_tabs.Count && _tabs[index].HasDot;

    public void SetTabVisible(int index, bool visible)
    {
        if ((uint)index >= (uint)_tabs.Count) return;
        _buttons.Children[index].IsVisible = visible;
    }

    public IconTabRail OnSelectionChanged(Action<int> handler) { SelectionChanged += handler; return this; }

    protected override Size MeasureCore(Size available)
    {
        float w = Theme.IconTabRailWidth;
        _buttons.Measure(new Size(w, available.Height));
        return new Size(w, float.IsInfinity(available.Height) ? _buttons.DesiredSize.Height : available.Height);
    }

    protected override void ArrangeCore(Rect r)
        => _buttons.Arrange(new Rect(r.X, r.Y, r.Width, _buttons.DesiredSize.Height));

    protected override void DrawCore(DrawContext ctx)
    {
        Theme t = ctx.Theme;
        Rect b = LayoutBounds;
        ctx.FillRect(b, t.Background);
        ctx.DrawLine(b.Right - 0.5f, b.Y, b.Right - 0.5f, b.Bottom, t.BorderSubtle, 1f, SKStrokeCap.Butt);
    }

    private void SelectTab(int index)
    {
        if (index == _selectedIndex) return;
        if ((uint)_selectedIndex < (uint)_tabs.Count) _tabs[_selectedIndex].IsActive = false;
        _selectedIndex = index;
        _tabs[index].IsActive = true;
        SelectionChanged?.Invoke(index);
    }
}
