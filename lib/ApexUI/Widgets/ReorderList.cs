namespace ApexUI.Widgets;

/// A short stack of items of any height (a layer's effects, filters, steps), each a header over an optional body.
/// The header holds a drag grip, an eye that switches the item on and off, the title and a remove button.
/// Dragging the grip ghosts the item in place, opens a highlighted drop space where it will land, and on
/// release raises Reordered(from, to) with the item's final index; right-clicking cancels the drag.
/// Alt+Up and Alt+Down on a focused header do the same by one place. The eye flips the item's IsOn and raises
/// Toggled; the remove button raises Removed. An item with a body folds it away and back from a click anywhere
/// on its header outside the grip and buttons, its chevron, or Space or Enter on the focused header, and raises
/// OpenChanged. As with ListView, the list
/// never moves or removes items itself: the app changes its model and rebuilds the items, passing each item's
/// open state back to AddItem if it should survive the rebuild.
///
///   var list = new ReorderList()
///       .OnReorder((from, to) => { Move(from, to); Rebuild(); })
///       .OnToggle((index, on) => model[index].On = on)
///       .OnRemove(index => { model.RemoveAt(index); Rebuild(); });
///   list.AddItem("Outline", outlineFields);
public class ReorderList : Widget
{
    private const float DragThreshold = 4f;
    private const float GhostOpacity = 0.35f;
    private const float DropBorderWidth = 1.5f;
    private const string EyeOpenIcon = "M2 12s3.6-7 10-7 10 7 10 7-3.6 7-10 7S2 12 2 12zM12 9a3 3 0 1 0 0 6 3 3 0 0 0 0-6z";
    private const string EyeClosedIcon = "M3 3l18 18M10.6 5.1A10 10 0 0 1 12 5c6.4 0 10 7 10 7a17 17 0 0 1-3.2 4M6.6 6.6C3.7 8.4 2 12 2 12s3.6 7 10 7c1.9 0 3.6-.6 5-1.5";
    private const string RemoveIcon = "M6 6l12 12M18 6L6 18";
    private const string FoldIcon = "M6 15l6-6 6 6";
    private const string UnfoldIcon = "M6 9l6 6 6-6";

    private readonly ItemsColumn _items = new() { SpacingSource = t => t.SpacingXs };
    private readonly List<float> _dragItemCenters = [];
    private int _pressIndex = -1;
    private float _pressY;
    private float _dragGapHeight;
    private bool _dragging;
    private bool _swallowRightRelease;
    private int _dropSlot = -1;

    public ReorderList()
    {
        AddChild(_items);
    }

    public int Count => _items.Children.Count;

    public bool IsDragging => _dragging;

    /// (from, to): the dragged item's index before and after the move.
    public event Action<int, int>? Reordered;

    /// (index, on): the item's state after its eye was clicked.
    public event Action<int, bool>? Toggled;

    public event Action<int>? Removed;

    /// (index, open): the item's state after its chevron was clicked or its header activated.
    public event Action<int, bool>? OpenChanged;

    public ReorderList OnReorder(Action<int, int> action) { Reordered += action; return this; }
    public ReorderList OnToggle(Action<int, bool> action) { Toggled += action; return this; }
    public ReorderList OnRemove(Action<int> action) { Removed += action; return this; }
    public ReorderList OnOpenChange(Action<int, bool> action) { OpenChanged += action; return this; }

    /// Adds an item at the end and returns its index. The body, if any, is shown under the header while open.
    public int AddItem(string title, Widget? body = null, bool isOn = true, bool open = true)
    {
        _items.Add(new Item(this, title, body, isOn, open));
        return Count - 1;
    }

    public void ClearItems()
    {
        if (_dragging) ReleasePointerCapture();
        _pressIndex = -1;
        _swallowRightRelease = false;
        _dragItemCenters.Clear();
        _items.SetGap(-1, 0f);
        _items.RemoveAllChildren();
    }

    public string TitleOf(int index) => ItemAt(index).Title;

    public Widget? BodyOf(int index) => ItemAt(index).Body;

    public bool IsOn(int index) => ItemAt(index).IsOn;

    /// Sets the eye from code; raises nothing.
    public void SetOn(int index, bool on) => ItemAt(index).IsOn = on;

    /// False while the item's body is folded away; an item without a body is always open.
    public bool IsOpen(int index) => ItemAt(index).IsOpen;

    /// Folds or unfolds the item's body from code; raises nothing.
    public void SetOpen(int index, bool open) => ItemAt(index).IsOpen = open;

    // ── Input ─────────────────────────────────────────────────────────────────

    protected internal override Axes TouchDragAt(float x, float y) => GripIndexAt(x, y) >= 0 ? Axes.Vertical : Axes.None;

    // Only the grip starts a drag: the rest of the header folds, and the body's own fields keep their presses.
    protected override void OnPointerPressed(PointerEventArgs e)
    {
        base.OnPointerPressed(e);
        if (e.Handled) return;

        if (_dragging && e.Button == PointerButton.Right)
        {
            e.Handled = true;
            CancelDrag();
            _swallowRightRelease = true;
            return;
        }

        if (e.Button != PointerButton.Left) return;

        int index = GripIndexAt(e.X, e.Y);
        if (index < 0) return;
        _pressIndex = index;
        _pressY = e.Y;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (e.Handled || _pressIndex < 0) return;

        if (!_dragging && MathF.Abs(e.Y - _pressY) >= DragThreshold && CapturePointer())
        {
            BeginDrag();
        }

        if (!_dragging) return;
        e.Handled = true;
        SetDropSlot(DropSlotAt(e.Y));
    }

    protected override void OnPointerReleased(PointerEventArgs e)
    {
        base.OnPointerReleased(e);
        if (_swallowRightRelease && e.Button == PointerButton.Right)
        {
            _swallowRightRelease = false;
            e.Handled = true;
            return;
        }

        if (e.Button != PointerButton.Left) return;

        if (_dragging)
        {
            e.Handled = true;
            int from = _pressIndex;
            int slot = _dropSlot;
            EndDrag();
            // Slots are gaps between items; an item dropped into either gap beside it stays where it is.
            int to = slot > from ? slot - 1 : slot;
            if (slot >= 0 && to != from) Reordered?.Invoke(from, to);
        }

        _pressIndex = -1;
    }

    protected override void OnPointerCaptureLost()
    {
        base.OnPointerCaptureLost();
        _swallowRightRelease = false;
        if (_dragging) EndDrag();
        _pressIndex = -1;
    }

    // ── Drawing ───────────────────────────────────────────────────────────────

    protected override void DrawCore(DrawContext ctx)
    {
        if (!_dragging || _items.GapSlot < 0) return;
        Rect gap = _items.GapBounds;
        if (gap.Width <= 0f || gap.Height <= 0f) return;

        Theme t = ctx.Theme;
        ctx.FillRoundRect(gap, t.CornerRadiusSmall, t.PrimaryHoverGhost);
        ctx.StrokeRoundRect(gap, t.CornerRadiusSmall, t.Primary, DropBorderWidth);
    }

    // ── Private ───────────────────────────────────────────────────────────────

    private Item ItemAt(int index) => (Item)_items.Children[index];

    private int IndexOf(Item item)
    {
        for (int i = 0; i < Count; i++)
        {
            if (ReferenceEquals(_items.Children[i], item)) return i;
        }

        return -1;
    }

    private int GripIndexAt(float x, float y)
    {
        for (int i = 0; i < Count; i++)
        {
            if (ItemAt(i).GripBounds.Contains(x, y)) return i;
        }

        return -1;
    }

    private int ActiveGapSlot => _dragging && _dropSlot >= 0 && _dropSlot != _pressIndex && _dropSlot != _pressIndex + 1 ? _dropSlot : -1;

    private void BeginDrag()
    {
        _dragItemCenters.Clear();
        for (int i = 0; i < Count; i++)
            _dragItemCenters.Add(_items.Children[i].LayoutBounds.CenterY);

        Item dragged = ItemAt(_pressIndex);
        _dragGapHeight = MathF.Min(dragged.LayoutBounds.Height, dragged.HeaderBounds.Height + dragged.Padding.Vertical);
        dragged.Opacity = GhostOpacity;
        _dragging = true;
        Invalidate();
    }

    private int DropSlotAt(float y)
    {
        int slot = 0;
        while (slot < _dragItemCenters.Count && y > _dragItemCenters[slot]) slot++;
        return slot;
    }

    private void SetDropSlot(int slot)
    {
        if (_dropSlot == slot) return;
        _dropSlot = slot;
        _items.SetGap(ActiveGapSlot, _dragGapHeight);
        Invalidate();
    }

    private void CancelDrag()
    {
        EndDrag();
        _pressIndex = -1;
    }

    private void EndDrag()
    {
        if (_pressIndex >= 0 && _pressIndex < Count)
            ItemAt(_pressIndex).Opacity = 1f;
        _dragging = false;
        _dropSlot = -1;
        _dragItemCenters.Clear();
        _items.SetGap(-1, 0f);
        Invalidate();
    }

    private void Toggle(Item item)
    {
        item.IsOn = !item.IsOn;
        int index = IndexOf(item);
        if (index >= 0) Toggled?.Invoke(index, item.IsOn);
    }

    private void Fold(Item item)
    {
        if (item.Body is null) return;
        item.IsOpen = !item.IsOpen;
        int index = IndexOf(item);
        if (index >= 0) OpenChanged?.Invoke(index, item.IsOpen);
    }

    private void Remove(Item item)
    {
        int index = IndexOf(item);
        if (index >= 0) Removed?.Invoke(index);
    }

    private void MoveBy(Item item, int step)
    {
        int from = IndexOf(item);
        int to = from + step;
        if (from >= 0 && to >= 0 && to < Count) Reordered?.Invoke(from, to);
    }

    private sealed class Item : Column
    {
        private readonly Header _header;

        public Item(ReorderList owner, string title, Widget? body, bool isOn, bool open)
        {
            Body = body;
            _header = new Header(owner, this, title);
            IsOn = isOn;
            IsOpen = open;
            SpacingSource = t => t.SpacingXs;
            Add(_header);
            if (body is not null) Add(body);
        }

        public string Title => _header.Title;

        public Widget? Body { get; }

        public Rect GripBounds => _header.GripBounds;

        public Rect HeaderBounds => _header.LayoutBounds;

        public bool IsOn
        {
            get;
            set
            {
                if (field == value) return;
                field = value;
                _header.ShowOn(value);
            }
        } = true;

        public bool IsOpen
        {
            get => Body is null || Body.IsVisible;
            set
            {
                if (Body is null || Body.IsVisible == value) return;
                Body.IsVisible = value;
                _header.ShowOpen(value);
            }
        }

        protected override Thickness DefaultPadding(Theme theme) => new(theme.SpacingXs);
        protected override float DefaultCornerRadius(Theme theme) => theme.CornerRadiusSmall;

        protected override void DrawCore(DrawContext ctx) => ctx.StrokeRoundRect(LayoutBounds, CornerRadius, ctx.Theme.BorderSubtle);
    }

    private sealed class Header : Row
    {
        private readonly ReorderList _owner;
        private readonly Item _item;
        private readonly Grip _grip = new();
        private readonly Icon _eye;
        private readonly Icon? _fold;
        private readonly Label _title;

        public Header(ReorderList owner, Item item, string title)
        {
            _owner = owner;
            _item = item;
            _eye = new Icon(EyeOpenIcon, IconStyle.Stroke);
            _title = new Label { Text = title, Grow = 1f, VAlign = VAlign.Center, IsHitTestVisible = false };
            var eye = new IconButton(_eye, () => _owner.Toggle(_item)) { VAlign = VAlign.Center };
            var remove = new IconButton(new Icon(RemoveIcon, IconStyle.Stroke), () => _owner.Remove(_item)) { VAlign = VAlign.Center };
            SpacingSource = t => t.SpacingXs;
            Focusable = true;
            Add(_grip);
            Add(eye);
            Add(_title);
            if (item.Body is not null)
            {
                _fold = new Icon(FoldIcon, IconStyle.Stroke);
                Add(new IconButton(_fold, () => _owner.Fold(_item)) { VAlign = VAlign.Center });
            }

            Add(remove);
        }

        public string Title => _title.Text;

        public Rect GripBounds => _grip.LayoutBounds;

        public void ShowOn(bool on)
        {
            _eye.PathData = on ? EyeOpenIcon : EyeClosedIcon;
            _title.ColorSource = on ? null : t => t.OnSurfaceMuted;
        }

        // Points up while open (a click folds the body away), down while folded, as on Section.
        public void ShowOpen(bool open)
        {
            if (_fold is not null) _fold.PathData = open ? FoldIcon : UnfoldIcon;
        }

        protected override float DefaultCornerRadius(Theme theme) => theme.CornerRadiusSmall;

        // The grip and the buttons handle their own clicks, so this is a click on the title or the space around it.
        protected override void OnClick(PointerEventArgs e)
        {
            if (_item.Body is null) return;
            e.Handled = true;
            _owner.Fold(_item);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (Activation.IsActivationKey(e) && _item.Body is not null)
            {
                e.Handled = true;
                _owner.Fold(_item);
                return;
            }

            if (e.Modifiers != KeyModifiers.Alt || e.Key is not (Key.Up or Key.Down)) return;
            e.Handled = true;
            _owner.MoveBy(_item, e.Key == Key.Up ? -1 : 1);
        }

        protected override void DrawCore(DrawContext ctx)
        {
            if (IsHovered && !_owner.IsDragging) ctx.FillRoundRect(LayoutBounds, CornerRadius, ctx.Theme.SurfaceHover);
        }
    }

    private sealed class ItemsColumn : Column
    {
        public int GapSlot { get; private set; } = -1;
        public float GapHeight { get; private set; }
        public Rect GapBounds { get; private set; }

        public void SetGap(int slot, float height)
        {
            if (GapSlot == slot && GapHeight == height) return;
            GapSlot = slot;
            GapHeight = height;
            InvalidateLayout();
        }

        protected override Size MeasureCore(Size available)
        {
            Size s = base.MeasureCore(available);
            if (GapSlot < 0 || Children.Count == 0) return s;
            return new Size(s.Width, s.Height + GapHeight + Spacing);
        }

        protected override void ArrangeCore(Rect r)
        {
            if (GapSlot < 0)
            {
                GapBounds = default;
                base.ArrangeCore(r);
                return;
            }

            float pos = r.Y;
            bool first = true;
            for (int i = 0; i < Children.Count; i++)
            {
                if (i == GapSlot)
                {
                    if (!first) pos += Spacing;
                    first = false;
                    GapBounds = new Rect(r.X, pos, r.Width, GapHeight);
                    pos += GapHeight;
                }

                Widget child = Children[i];
                if (!child.IsVisible) continue;
                child.Measure(new Size(r.Width, float.PositiveInfinity));
                if (!first) pos += Spacing;
                first = false;
                float h = child.DesiredSize.Height;
                child.Arrange(new Rect(r.X, pos, r.Width, h));
                pos += h;
            }

            if (GapSlot >= Children.Count)
            {
                if (!first) pos += Spacing;
                GapBounds = new Rect(r.X, pos, r.Width, GapHeight);
            }
        }
    }

    // Two columns of dots at the left of a header: the only place an item is dragged from.
    private sealed class Grip : Widget
    {
        private const float Dots = 3f;

        public Grip()
        {
            Cursor = CursorShape.Move;
        }

        protected override Size MeasureCore(Size available) => new(Theme.IconSize * 0.75f, Theme.IconSize);

        // A press here starts a drag, never a fold.
        protected override void OnClick(PointerEventArgs e) => e.Handled = true;

        protected override void DrawCore(DrawContext ctx)
        {
            Theme t = ctx.Theme;
            Rect b = LayoutBounds;
            float step = t.IconSize / (Dots + 1f);
            float radius = step * 0.25f;
            float x0 = b.CenterX - step * 0.75f;
            for (int row = -1; row <= 1; row++)
            {
                float y = b.CenterY + row * step * 1.5f;
                ctx.FillCircle(x0, y, radius, t.OnSurfaceMuted);
                ctx.FillCircle(x0 + step * 1.5f, y, radius, t.OnSurfaceMuted);
            }
        }
    }
}
