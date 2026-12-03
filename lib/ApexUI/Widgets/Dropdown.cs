namespace ApexUI.Widgets;

/// Pick-one-from-a-list widget. Opens a MenuList Overlay on left-click.
/// Selected item shown with a ✓ checkmark inside the list.
public class Dropdown<T> : Widget
{
    private readonly List<(T Value, string Label)> _items = [];
    private readonly List<(T Value, MenuItemWidget Widget)> _visibleItems = [];
    private T? _selected;
    private string _placeholder = "Select...";
    private string _searchPlaceholder = "Search...";
    private bool _searchable;
    private int _highlightedIndex = -1;
    private readonly DropdownTrigger _trigger;
    private readonly MenuList _menuList;
    private readonly Overlay _overlay;
    private SearchField? _searchInput;
    private Bindable<T>? _binding;
    private bool _suppressBinding;
    private Action<DrawContext, T, Rect>? _itemPreview;
    private float _previewSize = float.NaN;

    private IDisposable? _itemsSubscription;
    private IDisposable? _bindingSubscription;

    public T? SelectedValue
    {
        get => _selected;
        set
        {
            _selected = value;
            SyncText();
            if (!_suppressBinding && _binding is not null)
            {
                _suppressBinding = true;
                _binding.Value = value!;
                _suppressBinding = false;
            }
            SelectionChanged?.Invoke(value);
        }
    }

    public string Placeholder
    {
        get => _placeholder;
        set { _placeholder = value; SyncText(); }
    }

    /// Shows a filter field at the top of the popup so long lists can be narrowed by typing.
    public bool Searchable
    {
        get => _searchable;
        set
        {
            if (_searchable == value) return;
            _searchable = value;
            SyncSearchHeader();
            RebuildList();
        }
    }

    public string SearchPlaceholder
    {
        get => _searchPlaceholder;
        set
        {
            _searchPlaceholder = value;
            if (_searchInput is not null) _searchInput.Placeholder = value;
        }
    }

    public bool IsOpen => _overlay.IsVisible;

    public Action<DrawContext, T, Rect>? ItemPreview
    {
        get => _itemPreview;
        set
        {
            if (_itemPreview == value) return;
            _itemPreview = value;
            SyncPreview();
            RebuildList();
            InvalidateLayout();
        }
    }

    public float PreviewSize
    {
        get => float.IsNaN(_previewSize) ? Theme.SwatchSize : _previewSize;
        set
        {
            if (float.IsNaN(_previewSize) && float.IsNaN(value)) return;
            if (_previewSize == value) return;
            _previewSize = value;
            SyncPreview();
            RebuildList();
            InvalidateLayout();
        }
    }

    public event Action<T?>? SelectionChanged;

    public Dropdown()
    {
        _menuList = new MenuList(minWidth: 160f, maxHeight: 200f);

        _overlay = new Overlay { DismissOnClickOutside = true, MatchAnchorWidth = true };
        _overlay.Content = _menuList;

        _trigger = new DropdownTrigger(ToggleOpen, HandlePopupKey, DrawSelectedPreview) { Text = _placeholder, IsPlaceholder = true };
        _overlay.Closed += OnOverlayClosed;

        AddChild(_trigger);
    }

    // ── Fluent API ────────────────────────────────────────────────────────────

    public Dropdown<T> AddItem(T value, string label)
    {
        _items.Add((value, label));
        RebuildList();
        return this;
    }

    /// Binds the item list to an ObservableList. Rebuilds automatically on every change.
    public Dropdown<T> WithItems(ObservableList<T> source, Func<T, string> labelOf)
    {
        _itemsSubscription?.Dispose();
        void Sync()
        {
            _items.Clear();
            foreach (var item in source) _items.Add((item, labelOf(item)));
            RebuildList();
            if (_selected is not null && !source.Contains(_selected))
            { _selected = default; SyncText(); }
        }
        Sync();
        _itemsSubscription = Observe(source, Sync);
        return this;
    }

    /// Convenience overload — uses ToString() as the label.
    public Dropdown<T> WithItems(ObservableList<T> source)
        => WithItems(source, item => item?.ToString() ?? "");

    public Dropdown<T> WithPlaceholder(string text) { Placeholder = text; return this; }

    public Dropdown<T> WithSearch(string placeholder = "Search...")
    {
        SearchPlaceholder = placeholder;
        Searchable = true;
        return this;
    }

    public Dropdown<T> WithPreview(Action<DrawContext, T, Rect> draw, float size = float.NaN)
    {
        _itemPreview = draw;
        _previewSize = size;
        SyncPreview();
        RebuildList();
        InvalidateLayout();
        return this;
    }

    public Dropdown<T> WithSelected(T value) { SelectedValue = value; return this; }

    public Dropdown<T> OnChange(Action<T?> action) { SelectionChanged += action; return this; }
    public Dropdown<T> WithReset(Func<bool> isDefault, Action reset, Action<ContextMenu>? extendMenu = null)
    {
        ResetHook.Attach(this, isDefault, reset, extendMenu: extendMenu);
        return this;
    }

    public Dropdown<T> Bind(Bindable<T> source)
    {
        _bindingSubscription?.Dispose();
        _binding = source;
        _suppressBinding = true;
        SelectedValue = source.Value;
        _suppressBinding = false;
        _bindingSubscription = Observe(source, v =>
        {
            if (_suppressBinding) return;
            _suppressBinding = true;
            SelectedValue = v;
            _suppressBinding = false;
        });
        return this;
    }

    // ── Layout pass-through ───────────────────────────────────────────────────

    protected override Size MeasureCore(Size available)
    {
        _trigger.Measure(available);
        // Measure the popup at natural size so its minimum width (from MenuList._minWidth
        // and item content) acts as a floor for the trigger width. This guarantees both
        // are always the same width before MatchAnchorWidth even runs.
        _menuList.Measure(Size.Infinite);
        float w = Math.Max(_trigger.DesiredSize.Width, _menuList.DesiredSize.Width);
        return new Size(w, _trigger.DesiredSize.Height);
    }

    protected override void ArrangeCore(Rect r) => _trigger.Arrange(r);

    protected override void OnDetached() => _overlay.Detach();

    private void ToggleOpen()
    {
        if (_overlay.IsVisible)
            _overlay.Close();
        else
            Open();
    }

    private void Open()
    {
        if (_searchInput is not null && _searchInput.Value.Length > 0)
            _searchInput.Value = "";
        else
            RebuildList();

        _menuList.ScrollToTop();
        HighlightInitial();
        _overlay.Open(_trigger);
        _trigger.IsOpen = true;
        _searchInput?.Focus();
    }

    private void OnOverlayClosed()
    {
        _trigger.IsOpen = false;
        if (_searchInput is not null && _searchInput.Value.Length > 0)
            _searchInput.Value = "";
        SetHighlightedIndex(-1);
    }

    // ── Internal ──────────────────────────────────────────────────────────────

    private void SyncSearchHeader()
    {
        if (_searchable)
        {
            _searchInput ??= new SearchField(_searchPlaceholder, HandlePopupKey, OnSearchChanged);
            _searchInput.Placeholder = _searchPlaceholder;
            _menuList.Header = _searchInput;
            _menuList.MaxHeight = 240f;
            _menuList.ShowScrollbar = true;
        }
        else
        {
            _menuList.Header = null;
            _menuList.MaxHeight = 200f;
            _menuList.ShowScrollbar = false;
        }
    }

    private void OnSearchChanged(string _)
    {
        RebuildList();
        _menuList.ScrollToTop();
        if (_overlay.IsVisible) HighlightInitial();
    }

    private bool HandlePopupKey(KeyEventArgs e)
    {
        if (!_overlay.IsVisible) return false;
        if (e.Modifiers != KeyModifiers.None) return false;

        switch (e.Key)
        {
            case Key.Down:
                MoveHighlight(1);
                return true;
            case Key.Up:
                MoveHighlight(-1);
                return true;
            case Key.Enter or Key.KeypadEnter:
                if (_highlightedIndex >= 0 && _highlightedIndex < _visibleItems.Count)
                {
                    SelectAndClose(_visibleItems[_highlightedIndex].Value);
                }
                return true;
            case Key.Escape:
                _overlay.Close();
                _trigger.Focus();
                return true;
            default:
                return false;
        }
    }

    private void MoveHighlight(int delta)
    {
        int count = _visibleItems.Count;
        if (count == 0) return;

        int next = _highlightedIndex < 0
            ? (delta > 0 ? 0 : count - 1)
            : Math.Clamp(_highlightedIndex + delta, 0, count - 1);
        SetHighlightedIndex(next);
        _menuList.ScrollIntoView(_visibleItems[next].Widget);
    }

    private void HighlightInitial()
    {
        if (_visibleItems.Count == 0)
        {
            SetHighlightedIndex(-1);
            return;
        }

        if (_selected is not null)
        {
            var cmp = EqualityComparer<T>.Default;
            for (int i = 0; i < _visibleItems.Count; i++)
            {
                if (cmp.Equals(_visibleItems[i].Value, _selected))
                {
                    SetHighlightedIndex(i);
                    return;
                }
            }
        }

        SetHighlightedIndex(0);
    }

    private void SetHighlightedIndex(int index)
    {
        if (_highlightedIndex >= 0 && _highlightedIndex < _visibleItems.Count)
            _visibleItems[_highlightedIndex].Widget.IsHighlighted = false;

        _highlightedIndex = index >= 0 && index < _visibleItems.Count ? index : -1;

        if (_highlightedIndex >= 0)
            _visibleItems[_highlightedIndex].Widget.IsHighlighted = true;
    }

    private void SelectAndClose(T value)
    {
        SelectedValue = value;
        _overlay.Close();
        _trigger.Focus();
    }

    private void SyncText()
    {
        if (_selected is null)
        {
            _trigger.Text          = _placeholder;
            _trigger.IsPlaceholder = true;
            return;
        }
        var cmp = EqualityComparer<T>.Default;
        string? found = null;
        for (int i = 0; i < _items.Count; i++)
        {
            if (cmp.Equals(_items[i].Value, _selected))
            {
                found = _items[i].Label;
                break;
            }
        }
        _trigger.Text          = found ?? _placeholder;
        _trigger.IsPlaceholder = found is null;
        if (_itemPreview is not null) _trigger.Invalidate();
    }

    private void SyncPreview()
    {
        _trigger.HasPreview = _itemPreview is not null;
        _trigger.PreviewSize = _previewSize;
    }

    private void DrawSelectedPreview(DrawContext ctx, Rect bounds)
    {
        if (_itemPreview is null || _trigger.IsPlaceholder) return;
        _itemPreview(ctx, _selected!, bounds);
    }

    private void RebuildList()
    {
        _menuList.Clear();
        _visibleItems.Clear();
        _highlightedIndex = -1;

        string query = _searchable && _searchInput is not null ? _searchInput.Value.Trim() : "";
        bool hasQuery = query.Length > 0;
        var preview = _itemPreview;

        for (int i = 0; i < _items.Count; i++)
        {
            var (value, label) = _items[i];
            if (hasQuery && !label.Contains(query, StringComparison.OrdinalIgnoreCase)) continue;

            var itemValue = value;
            int visibleIndex = _visibleItems.Count;
            Action<DrawContext, Rect>? drawPreview = preview is null ? null : (ctx, rect) => preview(ctx, itemValue, rect);
            var item = new MenuItemWidget(
                label,
                onActivate: () => SelectAndClose(itemValue),
                isChecked: () => EqualityComparer<T>.Default.Equals(_selected, itemValue),
                drawPreview: drawPreview,
                previewSize: _previewSize);
            item.PointerEntered += _ => SetHighlightedIndex(visibleIndex);
            _visibleItems.Add((itemValue, item));
            _menuList.Add(item);
        }

        if (_visibleItems.Count == 0 && hasQuery)
        {
            _menuList.Add(new EmptyStateRow("No matches"));
        }
    }

    private sealed class EmptyStateRow : Widget
    {
        public EmptyStateRow(string text)
        {
            IsHitTestVisible = false;
            AddChild(new Label
            {
                Text             = text,
                Role             = TextRole.Small,
                IsHitTestVisible = false,
                ColorSource      = t => t.OnSurfaceMuted,
            });
        }

        protected override Thickness DefaultPadding(Theme theme) => theme.MenuItemPadding;
    }

    private sealed class SearchField : TextInput
    {
        private readonly Func<KeyEventArgs, bool> _onPopupKey;

        public SearchField(string placeholder, Func<KeyEventArgs, bool> onPopupKey, Action<string> onChanged)
            : base(placeholder)
        {
            _onPopupKey = onPopupKey;
            MinWidth = 0f;
            ValueChanged += onChanged;
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (_onPopupKey(e))
            {
                e.Handled = true;
                return;
            }

            base.OnKeyDown(e);
        }
    }

    // ── Trigger widget ────────────────────────────────────────────────────────

    private sealed class DropdownTrigger : Widget
    {
        private readonly Label _label;
        private readonly Action _onToggle;
        private readonly Func<KeyEventArgs, bool> _onPopupKey;
        private readonly Action<DrawContext, Rect> _drawPreview;
        private bool _isOpen;
        private bool _hasPreview;
        private float _previewSize = float.NaN;

        private const float ChevronW = 28f;

        public DropdownTrigger(Action onToggle, Func<KeyEventArgs, bool> onPopupKey, Action<DrawContext, Rect> drawPreview)
        {
            _onToggle    = onToggle;
            _onPopupKey  = onPopupKey;
            _drawPreview = drawPreview;
            MinWidth     = 120f;
            Focusable    = true;
            _label = new Label
            {
                IsHitTestVisible = false,
                ColorSource      = t => IsPlaceholder ? t.OnSurfaceMuted : t.OnSurface,
            };
            AddChild(_label);
        }

        public string Text { set => _label.Text = value; }

        public bool IsOpen { set => SetRenderProperty(ref _isOpen, value); }

        public bool IsPlaceholder { get; set => SetLayoutProperty(ref field, value); }

        public bool HasPreview { get => _hasPreview; set => SetLayoutProperty(ref _hasPreview, value); }

        public float PreviewSize { get => _previewSize; set => SetLayoutProperty(ref _previewSize, value); }

        private bool ShowPreview => _hasPreview && !IsPlaceholder;

        private float ResolvePreviewSize(Theme theme) => float.IsNaN(_previewSize) ? theme.SwatchSize : _previewSize;

        protected override void OnClick(PointerEventArgs e)
        {
            e.Handled = true;
            _onToggle();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (_isOpen && _onPopupKey(e))
            {
                e.Handled = true;
                return;
            }

            if (!Activation.IsActivationKey(e) && !(Activation.IsOpenKey(e) && !_isOpen)) return;
            e.Handled = true;
            _onToggle();
        }

        // The chevron sits in the right padding; an optional preview sits in the left padding.
        protected override Thickness DefaultPadding(Theme theme)
        {
            var p = theme.InputPadding;
            float left = p.Left;
            if (ShowPreview)
            {
                float preview = ResolvePreviewSize(theme);
                if (preview > 0f) left += preview + theme.SpacingSm;
            }
            return new Thickness(left, p.Top, ChevronW, p.Bottom);
        }

        protected override float DefaultCornerRadius(Theme theme) => theme.CornerRadiusControl;

        protected override Size MeasureCore(Size available)
        {
            _label.Measure(available);
            float h = _label.DesiredSize.Height;
            if (ShowPreview)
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

        // ── Drawing ──────────────────────────────────────────────────────────

        protected override void DrawCore(DrawContext ctx)
        {
            var t  = ctx.Theme;
            var lb = LayoutBounds;

            var bg = IsPressed ? t.SurfacePressed
                   : IsHovered ? t.SurfaceHover
                   : t.Surface;
            ctx.FillRoundRect(lb, CornerRadius, bg);
            ctx.StrokeRoundRect(lb, CornerRadius, _isOpen ? t.Primary : t.Border, _isOpen ? 2f : 1f);

            if (ShowPreview)
            {
                float preview = ResolvePreviewSize(t);
                if (preview > 0f)
                {
                    float px = lb.X + t.InputPadding.Left;
                    float py = lb.CenterY - preview * 0.5f;
                    ctx.Canvas.Save();
                    _drawPreview(ctx, new Rect(px, py, preview, preview));
                    ctx.Canvas.Restore();
                }
            }

            float divX = lb.Right - ChevronW;
            ctx.DrawLine(divX, lb.Y + 6f, divX, lb.Bottom - 6f, t.BorderSubtle, cap: SKStrokeCap.Butt);

            ctx.DrawChevron(lb.Right - ChevronW * 0.5f, lb.CenterY, 3.5f, pointUp: _isOpen, t.OnSurfaceMuted);
        }
    }
}
