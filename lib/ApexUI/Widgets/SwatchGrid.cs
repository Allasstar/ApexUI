namespace ApexUI.Widgets;

/// A responsive uniform grid of visual tiles (swatches, thumbnails, presets) with optional labels,
/// selection, hover feedback, and keyboard navigation.
public class SwatchGrid<T> : Widget
{
    private readonly record struct Item(T Value, string Label);

    private const float TilePadding = 4f;
    private const float LabelGap = 3f;
    private const float EmptyHeight = 36f;

    private readonly List<Item> _items = [];
    private int _hoverIndex = -1;
    private int _pressIndex = -1;

    public SwatchGrid()
    {
        Focusable = true;
    }

    public float TileWidth
    {
        get;
        set => SetLayoutProperty(ref field, Math.Max(20f, value));
    } = 64f;

    public float ThumbSize
    {
        get;
        set => SetLayoutProperty(ref field, Math.Max(12f, value));
    } = 36f;

    public float Spacing
    {
        get;
        set => SetLayoutProperty(ref field, Math.Max(0f, value));
    } = 4f;

    public bool ShowLabels
    {
        get;
        set => SetLayoutProperty(ref field, value);
    } = true;

    public string EmptyText
    {
        get;
        set => SetRenderProperty(ref field, value ?? "");
    } = "No items";

    /// Draws the visual preview for an item inside the tile's thumbnail rectangle.
    public Action<DrawContext, T, Rect>? ItemPreview
    {
        get;
        set => SetRenderProperty(ref field, value);
    }

    public int Count => _items.Count;

    public int HoveredIndex => _hoverIndex;

    /// -1 when nothing is selected. Setting a value outside the items selects nothing.
    public int SelectedIndex
    {
        get;
        set
        {
            int next = value >= 0 && value < _items.Count ? value : -1;
            if (field == next) return;
            field = next;
            Invalidate();
            SelectionChanged?.Invoke(next);
        }
    } = -1;

    public T? SelectedValue
    {
        get => SelectedIndex >= 0 && SelectedIndex < _items.Count ? _items[SelectedIndex].Value : default;
        set => SelectedIndex = FindIndex(value);
    }

    public event Action<int>? SelectionChanged;

    /// Raised whenever a tile is clicked or activated via keyboard, even if already selected.
    public event Action<T>? ItemActivated;

    public SwatchGrid<T> AddItem(T value, string label)
    {
        _items.Add(new Item(value, label ?? ""));
        InvalidateLayout();
        return this;
    }

    public void ClearItems()
    {
        if (_items.Count == 0 && SelectedIndex == -1 && _hoverIndex == -1 && _pressIndex == -1) return;
        _items.Clear();
        _hoverIndex = -1;
        _pressIndex = -1;
        SelectedIndex = -1;
        Cursor = CursorShape.Arrow;
        InvalidateLayout();
    }

    public void SetSelectedIndex(int index)
    {
        int next = index >= 0 && index < _items.Count ? index : -1;
        if (SelectedIndex == next) return;
        // Bypass event via private helper? We can keep SelectedIndex simple and check if silent is needed.
        // Using a backing field pattern isn't needed if we assign via SetSelectedSilent.
        SetSelectedSilent(next);
    }

    public void SetSelectedValue(T? value) => SetSelectedSilent(FindIndex(value));

    private void SetSelectedSilent(int next)
    {
        if (_selectedSilentGuard) return;
        int clamped = next >= 0 && next < _items.Count ? next : -1;
        if (SelectedIndex == clamped) return;
        _selectedSilentGuard = true;
        var saved = SelectionChanged;
        SelectionChanged = null;
        try { SelectedIndex = clamped; }
        finally
        {
            SelectionChanged = saved;
            _selectedSilentGuard = false;
        }
    }

    private bool _selectedSilentGuard;

    // ── Fluent ───────────────────────────────────────────────────────────────

    public SwatchGrid<T> WithPreview(Action<DrawContext, T, Rect> draw, float thumbSize = 0f)
    {
        ItemPreview = draw;
        if (thumbSize > 0f) ThumbSize = thumbSize;
        return this;
    }

    public SwatchGrid<T> WithTileWidth(float width)   { TileWidth = width; return this; }
    public SwatchGrid<T> WithThumbSize(float size)    { ThumbSize = size; return this; }
    public SwatchGrid<T> WithSpacing(float spacing)   { Spacing = spacing; return this; }
    public SwatchGrid<T> WithLabels(bool show)        { ShowLabels = show; return this; }
    public SwatchGrid<T> WithEmptyText(string text)   { EmptyText = text; return this; }
    public SwatchGrid<T> OnSelectionChange(Action<int> a) { SelectionChanged += a; return this; }
    public SwatchGrid<T> OnActivate(Action<T> a)      { ItemActivated += a; return this; }

    // ── Layout ───────────────────────────────────────────────────────────────

    protected override Size MeasureCore(Size available)
    {
        if (_items.Count == 0)
        {
            float emptyW = float.IsInfinity(available.Width) ? TileWidth : available.Width;
            return new Size(emptyW, EmptyHeight);
        }

        int cols = ColumnCount(available.Width);
        int rows = (_items.Count + cols - 1) / cols;
        float tileH = TileHeight();
        float totalH = rows * tileH + Math.Max(0, rows - 1) * Spacing;
        float totalW = float.IsInfinity(available.Width)
            ? cols * TileWidth + Math.Max(0, cols - 1) * Spacing
            : available.Width;
        return new Size(totalW, totalH);
    }

    // ── Drawing ──────────────────────────────────────────────────────────────

    protected override void DrawCore(DrawContext ctx)
    {
        Theme t = ctx.Theme;
        Rect c = ContentBounds;
        if (c.Width <= 0f || c.Height <= 0f) return;

        if (_items.Count == 0)
        {
            if (!string.IsNullOrEmpty(EmptyText))
            {
                ctx.DrawText(EmptyText, c, t.OnSurfaceMuted, t.FontSizeSmall, align: SKTextAlign.Center);
            }

            return;
        }

        int cols = ColumnCount(c.Width);
        float cellW = CellWidth(c.Width, cols);
        float cellH = TileHeight();
        float radius = t.CornerRadiusSmall;
        float fontSize = t.FontSizeSmall;
        float labelH = LabelHeight();
        SKRect clip = ctx.Canvas.LocalClipBounds;

        for (int i = 0; i < _items.Count; i++)
        {
            int col = i % cols;
            int row = i / cols;
            float x = c.X + col * (cellW + Spacing);
            float y = c.Y + row * (cellH + Spacing);
            if (y + cellH < clip.Top || y > clip.Bottom) continue;

            var tile = new Rect(x, y, cellW, cellH);
            bool selected = i == SelectedIndex;
            bool pressed = i == _pressIndex;
            bool hovered = i == _hoverIndex;

            if (pressed)
            {
                ctx.FillRoundRect(tile, radius, t.OnSurface.WithAlpha(0.12f));
            }
            else if (selected)
            {
                ctx.FillRoundRect(tile, radius, t.Primary.WithAlpha(0.16f));
            }
            else if (hovered)
            {
                ctx.FillRoundRect(tile, radius, t.SurfaceHover);
            }

            if (selected)
            {
                ctx.StrokeRoundRect(tile, radius, t.Primary, 1.5f);
            }
            else if (hovered)
            {
                ctx.StrokeRoundRect(tile, radius, t.Border, 1f);
            }

            float thumbSide = MathF.Min(ThumbSize, MathF.Max(8f, cellW - TilePadding * 2f));
            float thumbX = x + (cellW - thumbSide) * 0.5f;
            float thumbY = ShowLabels
                ? y + TilePadding
                : y + (cellH - thumbSide) * 0.5f;
            var thumbRect = new Rect(thumbX, thumbY, thumbSide, thumbSide);
            ItemPreview?.Invoke(ctx, _items[i].Value, thumbRect);

            if (ShowLabels && !string.IsNullOrEmpty(_items[i].Label))
            {
                var labelRect = new Rect(x + 2f, thumbY + thumbSide + LabelGap, MathF.Max(0f, cellW - 4f), labelH);
                using (ctx.PushClip(labelRect))
                {
                    SKColor textColor = selected || hovered ? t.OnSurface : t.OnSurfaceMuted;
                    float textW = ctx.MeasureText(_items[i].Label, fontSize);
                    SKTextAlign align = textW <= labelRect.Width ? SKTextAlign.Center : SKTextAlign.Left;
                    ctx.DrawText(_items[i].Label, labelRect, textColor, fontSize, align: align);
                }
            }
        }
    }

    // ── Input ────────────────────────────────────────────────────────────────

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        int next = IndexAt(e.X, e.Y);
        if (next != _hoverIndex)
        {
            _hoverIndex = next;
            Cursor = next >= 0 ? CursorShape.Hand : CursorShape.Arrow;
            Invalidate();
        }
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        if (_hoverIndex != -1)
        {
            _hoverIndex = -1;
            Cursor = CursorShape.Arrow;
            Invalidate();
        }
    }

    protected override void OnPointerPressed(PointerEventArgs e)
    {
        if (e.Button != PointerButton.Left) return;
        int idx = IndexAt(e.X, e.Y);
        if (idx < 0) return;
        e.Handled = true;
        _pressIndex = idx;
        Invalidate();
    }

    protected override void OnPointerReleased(PointerEventArgs e)
    {
        if (_pressIndex < 0) return;
        int pressed = _pressIndex;
        _pressIndex = -1;
        Invalidate();

        int released = IndexAt(e.X, e.Y);
        if (released == pressed && released >= 0 && released < _items.Count)
        {
            e.Handled = true;
            SelectedIndex = released;
            ItemActivated?.Invoke(_items[released].Value);
        }
    }

    protected override void OnPointerCaptureLost()
    {
        if (_pressIndex != -1)
        {
            _pressIndex = -1;
            Invalidate();
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (_items.Count == 0 || e.Modifiers != KeyModifiers.None) return;

        int cols = ColumnCount(ContentBounds.Width);
        int cur = SelectedIndex;
        int next;
        switch (e.Key)
        {
            case Key.Right: next = cur < 0 ? 0 : Math.Min(_items.Count - 1, cur + 1); break;
            case Key.Left:  next = cur < 0 ? 0 : Math.Max(0, cur - 1); break;
            case Key.Down:  next = cur < 0 ? 0 : Math.Min(_items.Count - 1, cur + cols); break;
            case Key.Up:    next = cur < 0 ? 0 : Math.Max(0, cur - cols); break;
            case Key.Home:  next = 0; break;
            case Key.End:   next = _items.Count - 1; break;
            case Key.Enter or Key.Space when cur >= 0 && cur < _items.Count:
                e.Handled = true;
                ItemActivated?.Invoke(_items[cur].Value);
                return;
            default:
                return;
        }

        e.Handled = true;
        SelectedIndex = next;
    }

    // ── Geometry helpers ─────────────────────────────────────────────────────

    private int ColumnCount(float width)
    {
        if (_items.Count == 0) return 1;
        if (float.IsInfinity(width)) return _items.Count;
        return Math.Max(1, (int)MathF.Floor((width + Spacing) / (TileWidth + Spacing)));
    }

    private float CellWidth(float width, int cols) =>
        MathF.Max(1f, (width - Spacing * (cols - 1)) / cols);

    private float LabelHeight() => MathF.Ceiling(Theme.FontSizeSmall * 1.35f);

    private float TileHeight() =>
        TilePadding * 2f + ThumbSize + (ShowLabels ? LabelGap + LabelHeight() : 0f);

    private int IndexAt(float x, float y)
    {
        if (_items.Count == 0) return -1;
        Rect c = ContentBounds;
        if (!c.Contains(x, y)) return -1;

        int cols = ColumnCount(c.Width);
        float cellW = CellWidth(c.Width, cols);
        float cellH = TileHeight();
        float strideX = cellW + Spacing;
        float strideY = cellH + Spacing;

        float rx = x - c.X;
        float ry = y - c.Y;
        int col = (int)MathF.Floor(rx / strideX);
        int row = (int)MathF.Floor(ry / strideY);
        if (col < 0 || col >= cols || row < 0) return -1;
        if (rx - col * strideX > cellW || ry - row * strideY > cellH) return -1;

        int index = row * cols + col;
        return index >= 0 && index < _items.Count ? index : -1;
    }

    private int FindIndex(T? value)
    {
        var cmp = EqualityComparer<T>.Default;
        for (int i = 0; i < _items.Count; i++)
        {
            if (cmp.Equals(_items[i].Value, value!)) return i;
        }

        return -1;
    }
}
