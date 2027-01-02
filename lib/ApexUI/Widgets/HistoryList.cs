namespace ApexUI.Widgets;

/// A single entry displayed in a HistoryList.
public readonly record struct HistoryListItem(
    string Label,
    string Subtitle = "",
    string? Badge = null,
    bool IsPinned = false);

/// Virtualized chronological history timeline list with past/current/future visual states,
/// optional pinned badges, keyboard navigation, and zero-allocation cached-blob redraws.
public sealed class HistoryList : Widget, ITouchScrollable
{
    public const float DefaultRowHeight = 28f;
    private const float RailX = 15f;
    private const float LabelLeft = 28f;
    private const float RowRightPad = 8f;
    private const float BadgePadH = 5f;
    private const float BadgeGap = 6f;
    private const float SubtitleGap = 6f;

    private readonly List<HistoryListItem> _items = [];
    private readonly List<CachedRowBlobs> _rowCache = [];

    private float _rowHeight = DefaultRowHeight;
    private string _emptyText = "No history";
    private int _currentIndex = -1;
    private int _hoverIndex = -1;
    private float _scrollOff;
    private bool _sbDragging;
    private float _sbDragStartY;
    private float _sbDragStartOff;

    private string _cachedFontFamily = "";
    private float _cachedBodySize = -1f;
    private float _cachedSmallSize = -1f;
    private float _cachedContentWidth = -1f;
    private SKTextBlob? _emptyBlob;
    private float _emptyBlobWidth;

    public HistoryList()
    {
        Focusable = true;
        Cursor = CursorShape.Hand;
    }

    public event Action<int>? ItemActivated;

    public IReadOnlyList<HistoryListItem> Items => _items;

    public int Count => _items.Count;

    public int CurrentIndex => _currentIndex;

    public int HoveredIndex => _hoverIndex;

    public float RowHeight
    {
        get => _rowHeight;
        set
        {
            float clamped = float.IsFinite(value) ? MathF.Max(20f, value) : DefaultRowHeight;
            SetLayoutProperty(ref _rowHeight, clamped);
        }
    }

    public string EmptyText
    {
        get => _emptyText;
        set
        {
            string next = value ?? "";
            if (_emptyText == next) return;
            _emptyText = next;
            _emptyBlob?.Dispose();
            _emptyBlob = null;
            Invalidate();
        }
    }

    public HistoryList WithRowHeight(float height) { RowHeight = height; return this; }

    public HistoryList WithEmptyText(string text) { EmptyText = text; return this; }

    public HistoryList OnItemActivated(Action<int> handler) { ItemActivated += handler; return this; }

    public void SetItems(IReadOnlyList<HistoryListItem> items, int currentIndex, bool autoScrollToCurrent = true)
    {
        int prevCurrent = _currentIndex;
        int prevCount = _items.Count;

        bool changed = prevCount != items.Count;
        if (!changed)
        {
            for (int i = 0; i < items.Count; i++)
            {
                if (_items[i] != items[i])
                {
                    changed = true;
                    break;
                }
            }
        }

        int clampedCurrent = items.Count == 0 ? -1 : Math.Clamp(currentIndex, 0, items.Count - 1);
        if (!changed && clampedCurrent == prevCurrent) return;

        if (changed)
        {
            DisposeRowCache();
            _items.Clear();
            for (int i = 0; i < items.Count; i++) _items.Add(items[i]);
            for (int i = 0; i < _items.Count; i++) _rowCache.Add(default);
        }
        else if (prevCurrent != clampedCurrent)
        {
            // Boldness changes on the old and new current rows.
            InvalidateRowCache(prevCurrent);
            InvalidateRowCache(clampedCurrent);
        }

        _currentIndex = clampedCurrent;
        if (_hoverIndex >= _items.Count) _hoverIndex = -1;

        ClampScroll();
        if (autoScrollToCurrent && _currentIndex >= 0 && (_currentIndex != prevCurrent || _items.Count != prevCount))
        {
            ScrollToIndex(_currentIndex);
        }

        Invalidate();
    }

    public bool ScrollTo(float offset)
    {
        float maxOff = MaxScrollOffset;
        float clamped = Math.Clamp(offset, 0f, maxOff);
        if (MathF.Abs(clamped - _scrollOff) < 0.01f) return false;
        _scrollOff = clamped;
        Invalidate();
        return true;
    }

    public void ScrollToIndex(int index)
    {
        if (index < 0 || index >= _items.Count) return;
        float viewH = LayoutBounds.Height;
        if (viewH <= 0f) return;

        float rowTop = index * _rowHeight;
        float rowBot = rowTop + _rowHeight;
        if (rowTop < _scrollOff) ScrollTo(rowTop);
        else if (rowBot > _scrollOff + viewH) ScrollTo(rowBot - viewH);
    }

    // ── Layout ────────────────────────────────────────────────────────────────

    private float TotalHeight => _items.Count * _rowHeight;

    private float MaxScrollOffset => MathF.Max(0f, TotalHeight - LayoutBounds.Height);

    private float SbWidth => Theme.ScrollbarSize;

    private float MinThumb => Theme.ScrollbarMinThumb;

    private bool HasScrollbar => TotalHeight > LayoutBounds.Height + 0.5f;

    protected override Size MeasureCore(Size available)
    {
        float w = float.IsPositiveInfinity(available.Width) ? 220f : available.Width;
        float naturalH = MathF.Max(_rowHeight, TotalHeight);
        float h = float.IsPositiveInfinity(available.Height) ? naturalH : available.Height;
        return new Size(w, h);
    }

    protected override void ArrangeCore(Rect r)
    {
        ClampScroll();
    }

    // ── Input ─────────────────────────────────────────────────────────────────

    protected override void OnWheel(WheelEventArgs e)
    {
        if (ScrollTo(_scrollOff - e.DeltaY * _rowHeight * 3f)) e.Handled = true;
    }

    public bool CanScroll(Axes axis) => (axis & Axes.Vertical) != 0 && MaxScrollOffset > 0f;

    bool ITouchScrollable.ScrollByTouch(float dx, float dy) => ScrollTo(_scrollOff - dy);

    // A finger that rests on a row may still scroll, so the row is activated when it lifts.
    protected override void OnClick(PointerEventArgs e)
    {
        if (e.Kind != PointerKind.Touch || (HasScrollbar && e.X >= LayoutBounds.Right - SbWidth)) return;
        int index = RowIndexAt(e.Y);
        if (index < 0) return;

        e.Handled = true;
        Focus();
        ActivateIndex(index);
    }

    protected override void OnPointerPressed(PointerEventArgs e)
    {
        if (e.Button != PointerButton.Left) return;

        Rect b = LayoutBounds;
        if (HasScrollbar && e.X >= b.Right - SbWidth)
        {
            float totalH = TotalHeight;
            float maxOff = MathF.Max(1f, totalH - b.Height);
            float thumbH = MathF.Max(MinThumb, b.Height * b.Height / totalH);
            float thumbY = b.Y + (_scrollOff / maxOff) * (b.Height - thumbH);

            e.Handled = true;
            if (e.Y >= thumbY && e.Y <= thumbY + thumbH)
            {
                _sbDragging = true;
                _sbDragStartY = e.Y;
                _sbDragStartOff = _scrollOff;
                CapturePointer();
            }
            else
            {
                float ratio = Math.Clamp((e.Y - b.Y - thumbH * 0.5f) / MathF.Max(1f, b.Height - thumbH), 0f, 1f);
                ScrollTo(ratio * maxOff);
            }

            return;
        }

        int index = RowIndexAt(e.Y);
        if (index < 0) return;

        e.Handled = true;
        if (e.Kind == PointerKind.Touch) return;
        Focus();
        ActivateIndex(index);
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        if (_sbDragging)
        {
            e.Handled = true;
            Rect b = LayoutBounds;
            float totalH = TotalHeight;
            float maxOff = MathF.Max(0f, totalH - b.Height);
            float thumbH = MathF.Max(MinThumb, b.Height * b.Height / totalH);
            float track = MathF.Max(1f, b.Height - thumbH);
            ScrollTo(_sbDragStartOff + (e.Y - _sbDragStartY) * maxOff / track);
            return;
        }

        int nextHover = HasScrollbar && e.X >= LayoutBounds.Right - SbWidth ? -1 : RowIndexAt(e.Y);
        SetHoverIndex(nextHover);
    }

    protected override void OnPointerExited(PointerEventArgs e) => SetHoverIndex(-1);

    protected override void OnPointerCaptureLost() => _sbDragging = false;

    protected override void OnPointerReleased(PointerEventArgs e)
    {
        if (_sbDragging && e.Button == PointerButton.Left)
        {
            _sbDragging = false;
            ReleasePointerCapture();
            e.Handled = true;
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (_items.Count == 0) return;

        int pageStep = Math.Max(1, (int)(LayoutBounds.Height / _rowHeight));
        int current = _currentIndex >= 0 ? _currentIndex : 0;
        int next = e.Key switch
        {
            Key.Up => Math.Max(0, current - 1),
            Key.Down => Math.Min(_items.Count - 1, current + 1),
            Key.Home => 0,
            Key.End => _items.Count - 1,
            Key.PageUp => Math.Max(0, current - pageStep),
            Key.PageDown => Math.Min(_items.Count - 1, current + pageStep),
            _ => -1,
        };

        if (next < 0) return;
        e.Handled = true;
        ScrollToIndex(next);
        if (next != _currentIndex) ActivateIndex(next);
    }

    private void ActivateIndex(int index)
    {
        if (index < 0 || index >= _items.Count) return;
        ItemActivated?.Invoke(index);
    }

    private int RowIndexAt(float y)
    {
        if (_items.Count == 0) return -1;
        Rect b = LayoutBounds;
        if (y < b.Y || y >= b.Bottom) return -1;
        int index = (int)((y - b.Y + _scrollOff) / _rowHeight);
        return index >= 0 && index < _items.Count ? index : -1;
    }

    private void SetHoverIndex(int index)
    {
        if (_hoverIndex == index) return;
        _hoverIndex = index;
        Invalidate();
    }

    private void ClampScroll()
    {
        float maxOff = MaxScrollOffset;
        if (_scrollOff > maxOff) _scrollOff = maxOff;
        if (_scrollOff < 0f) _scrollOff = 0f;
    }

    // ── Drawing ───────────────────────────────────────────────────────────────

    protected override void DrawCore(DrawContext ctx)
    {
        Rect b = LayoutBounds;
        if (b.Width <= 0f || b.Height <= 0f) return;

        Theme t = ctx.Theme;
        using var clip = ctx.PushClip(b);

        bool hasScrollbar = HasScrollbar;
        float contentRight = hasScrollbar ? b.Right - SbWidth - 2f : b.Right;
        float contentWidth = MathF.Max(0f, contentRight - b.X);

        EnsureCacheMetrics(t, contentWidth);

        if (_items.Count == 0)
        {
            DrawEmptyState(ctx, b, t);
            return;
        }

        int first = Math.Max(0, (int)MathF.Floor(_scrollOff / _rowHeight));
        int last = Math.Min(_items.Count - 1, (int)MathF.Ceiling((_scrollOff + b.Height) / _rowHeight));

        SKFont bodyFont = ctx.GetFont(t.FontSizeSmall);
        SKFont boldFont = ctx.GetFont(t.FontSizeSmall, bold: true);
        float badgeFontSize = MathF.Max(9f, t.FontSizeSmall - 1.5f);
        SKFont badgeFont = ctx.GetFont(badgeFontSize);

        float railX = b.X + RailX;
        SKColor pastLine = t.Border;
        SKColor futureLine = t.BorderSubtle;
        SKColor currentBg = t.Primary.WithAlpha(0.16f);
        SKColor hoverBg = t.SurfaceHover;
        SKColor futureText = t.OnSurfaceMuted.WithAlpha(0.65f);
        SKColor badgeBg = t.Success.WithAlpha(0.18f);
        SKColor badgeFg = t.Success;

        for (int i = first; i <= last; i++)
        {
            float rowY = b.Y + i * _rowHeight - _scrollOff;
            var rowRect = new Rect(b.X + 2f, rowY + 1f, MathF.Max(0f, contentWidth - 4f), MathF.Max(0f, _rowHeight - 2f));
            bool isCurrent = i == _currentIndex;
            bool isFuture = _currentIndex >= 0 && i > _currentIndex;
            bool isHovered = i == _hoverIndex;
            HistoryListItem item = _items[i];

            if (isCurrent)
            {
                ctx.FillRoundRect(rowRect, t.CornerRadiusSmall, currentBg);
                ctx.FillRect(new Rect(rowRect.X, rowRect.Y + 3f, 2.5f, MathF.Max(0f, rowRect.Height - 6f)), t.Primary);
            }
            else if (isHovered)
            {
                ctx.FillRoundRect(rowRect, t.CornerRadiusSmall, hoverBg);
            }

            // Timeline connector lines above and below the step node.
            float centerY = rowY + _rowHeight * 0.5f;
            float dotRadius = isCurrent ? 4f : 3f;
            if (i > 0)
            {
                SKColor topSeg = _currentIndex >= 0 && i > _currentIndex ? futureLine : pastLine;
                ctx.DrawLine(railX, rowY, railX, centerY - dotRadius - 1f, topSeg, 1.25f, SKStrokeCap.Butt);
            }

            if (i < _items.Count - 1)
            {
                SKColor botSeg = _currentIndex >= 0 && i >= _currentIndex ? futureLine : pastLine;
                ctx.DrawLine(railX, centerY + dotRadius + 1f, railX, rowY + _rowHeight, botSeg, 1.25f, SKStrokeCap.Butt);
            }

            // Step dot on the timeline rail.
            if (isCurrent)
            {
                ctx.FillCircle(railX, centerY, dotRadius + 2.5f, t.Primary.WithAlpha(0.24f));
                ctx.FillCircle(railX, centerY, dotRadius, t.Primary);
            }
            else if (isFuture)
            {
                ctx.FillCircle(railX, centerY, dotRadius, t.Surface);
                ctx.StrokeCircle(railX, centerY, dotRadius, t.OnSurfaceMuted.WithAlpha(0.55f), 1.3f);
            }
            else
            {
                ctx.FillCircle(railX, centerY, dotRadius, item.IsPinned ? t.Success : t.OnSurfaceMuted);
            }

            if (item.IsPinned && isCurrent)
            {
                ctx.StrokeCircle(railX, centerY, dotRadius + 2f, t.Success, 1.2f);
            }

            // Ensure cached text blobs for this row.
            CachedRowBlobs cached = EnsureRowBlobs(i, item, isCurrent, contentWidth, isCurrent ? boldFont : bodyFont, badgeFont);

            float rightCursor = contentRight - RowRightPad;

            // Right-aligned subtitle (e.g., timestamp).
            if (cached.SubtitleBlob is not null && cached.SubtitleWidth > 0f)
            {
                float subX = rightCursor - cached.SubtitleWidth;
                var subRect = new Rect(subX, rowY, cached.SubtitleWidth, _rowHeight);
                ctx.DrawText(cached.SubtitleBlob, subRect, isFuture ? futureText : t.OnSurfaceMuted, badgeFontSize);
                rightCursor = subX - SubtitleGap;
            }

            // Optional badge pill (e.g., "Saved").
            if (cached.BadgeBlob is not null && cached.BadgeWidth > 0f)
            {
                float pillW = cached.BadgeWidth + BadgePadH * 2f;
                float pillH = MathF.Min(_rowHeight - 8f, badgeFontSize + 5f);
                float pillX = rightCursor - pillW;
                float pillY = rowY + (_rowHeight - pillH) * 0.5f;
                ctx.FillRoundRect(new Rect(pillX, pillY, pillW, pillH), pillH * 0.5f, badgeBg);
                ctx.DrawText(cached.BadgeBlob, new Rect(pillX + BadgePadH, pillY, cached.BadgeWidth, pillH), badgeFg, badgeFontSize);
                rightCursor = pillX - BadgeGap;
            }

            // Main label.
            if (cached.LabelBlob is not null)
            {
                float labelX = b.X + LabelLeft;
                float labelW = MathF.Max(0f, rightCursor - labelX);
                if (labelW > 2f)
                {
                    SKColor labelColor = isCurrent ? t.OnSurface : isFuture ? futureText : t.OnSurface;
                    ctx.DrawText(cached.LabelBlob, new Rect(labelX, rowY, labelW, _rowHeight), labelColor, t.FontSizeSmall);
                }
            }
        }

        if (hasScrollbar) DrawScrollbar(ctx, b, t);

        if (IsFocused)
        {
            ctx.StrokeRoundRect(new Rect(b.X + 0.5f, b.Y + 0.5f, MathF.Max(0f, b.Width - 1f), MathF.Max(0f, b.Height - 1f)), t.CornerRadiusSmall, t.FocusRing, 1f);
        }
    }

    private void DrawEmptyState(DrawContext ctx, Rect b, Theme t)
    {
        if (string.IsNullOrEmpty(_emptyText)) return;
        if (_emptyBlob is null)
        {
            SKFont font = ctx.GetFont(t.FontSizeSmall);
            _emptyBlob = SKTextBlob.Create(_emptyText, font);
            _emptyBlobWidth = font.MeasureText(_emptyText);
        }

        if (_emptyBlob is null) return;
        float x = b.X + MathF.Max(8f, (b.Width - _emptyBlobWidth) * 0.5f);
        ctx.DrawText(_emptyBlob, new Rect(x, b.Y + 12f, _emptyBlobWidth, _rowHeight), t.OnSurfaceMuted, t.FontSizeSmall);
    }

    private void DrawScrollbar(DrawContext ctx, Rect b, Theme t)
    {
        float totalH = TotalHeight;
        float maxOff = MathF.Max(1f, totalH - b.Height);
        float thumbH = MathF.Max(MinThumb, b.Height * b.Height / totalH);
        float thumbY = b.Y + (_scrollOff / maxOff) * (b.Height - thumbH);
        float pad = MathF.Max(1f, (SbWidth - 4f) * 0.5f);
        var thumb = new Rect(b.Right - SbWidth + pad, thumbY + 1f, MathF.Max(3f, SbWidth - pad * 2f), MathF.Max(4f, thumbH - 2f));
        ctx.FillRoundRect(thumb, thumb.Width * 0.5f, _sbDragging ? t.OnSurfaceMuted : t.Border);
    }

    // ── Text Blob Cache ───────────────────────────────────────────────────────

    private void EnsureCacheMetrics(Theme t, float contentWidth)
    {
        float smallSize = MathF.Max(9f, t.FontSizeSmall - 1.5f);
        if (_cachedFontFamily == t.FontFamily
            && MathF.Abs(_cachedBodySize - t.FontSizeSmall) < 0.01f
            && MathF.Abs(_cachedSmallSize - smallSize) < 0.01f
            && MathF.Abs(_cachedContentWidth - contentWidth) < 0.5f)
        {
            return;
        }

        DisposeRowCache();
        _emptyBlob?.Dispose();
        _emptyBlob = null;
        _cachedFontFamily = t.FontFamily;
        _cachedBodySize = t.FontSizeSmall;
        _cachedSmallSize = smallSize;
        _cachedContentWidth = contentWidth;

        for (int i = 0; i < _items.Count; i++) _rowCache.Add(default);
    }

    private CachedRowBlobs EnsureRowBlobs(
        int index,
        HistoryListItem item,
        bool bold,
        float contentWidth,
        SKFont labelFont,
        SKFont metaFont)
    {
        CachedRowBlobs cached = _rowCache[index];
        if (cached.Valid && cached.Bold == bold) return cached;

        cached.Dispose();

        SKTextBlob? subBlob = null;
        float subW = 0f;
        if (!string.IsNullOrEmpty(item.Subtitle))
        {
            subBlob = SKTextBlob.Create(item.Subtitle, metaFont);
            subW = metaFont.MeasureText(item.Subtitle);
        }

        SKTextBlob? badgeBlob = null;
        float badgeW = 0f;
        if (!string.IsNullOrEmpty(item.Badge))
        {
            badgeBlob = SKTextBlob.Create(item.Badge, metaFont);
            badgeW = metaFont.MeasureText(item.Badge);
        }

        float availLabelW = contentWidth - LabelLeft - RowRightPad;
        if (subW > 0f) availLabelW -= subW + SubtitleGap;
        if (badgeW > 0f) availLabelW -= badgeW + BadgePadH * 2f + BadgeGap;

        SKTextBlob? labelBlob = CreateElidedBlob(item.Label, labelFont, MathF.Max(0f, availLabelW));

        cached = new CachedRowBlobs(true, bold, labelBlob, subBlob, subW, badgeBlob, badgeW);
        _rowCache[index] = cached;
        return cached;
    }

    private static SKTextBlob? CreateElidedBlob(string text, SKFont font, float maxWidth)
    {
        if (string.IsNullOrEmpty(text) || maxWidth <= 2f) return null;
        if (font.MeasureText(text) <= maxWidth) return SKTextBlob.Create(text, font);

        const string ellipsis = "…";
        float ellW = font.MeasureText(ellipsis);
        if (ellW >= maxWidth) return SKTextBlob.Create(ellipsis, font);

        int lo = 0;
        int hi = text.Length;
        while (lo < hi)
        {
            int mid = (lo + hi + 1) >> 1;
            if (font.MeasureText(text.AsSpan(0, mid)) + ellW <= maxWidth) lo = mid;
            else hi = mid - 1;
        }

        if (lo <= 0) return SKTextBlob.Create(ellipsis, font);

        Span<char> buf = lo + 1 <= 256 ? stackalloc char[lo + 1] : new char[lo + 1];
        text.AsSpan(0, lo).CopyTo(buf);
        buf[lo] = '…';
        return SKTextBlob.Create(buf, font);
    }

    private void InvalidateRowCache(int index)
    {
        if (index < 0 || index >= _rowCache.Count) return;
        _rowCache[index].Dispose();
        _rowCache[index] = default;
    }

    private void DisposeRowCache()
    {
        for (int i = 0; i < _rowCache.Count; i++) _rowCache[i].Dispose();
        _rowCache.Clear();
    }

    protected override void OnDetached()
    {
        DisposeRowCache();
        _emptyBlob?.Dispose();
        _emptyBlob = null;
        base.OnDetached();
    }

    private struct CachedRowBlobs
    {
        public bool Valid;
        public bool Bold;
        public SKTextBlob? LabelBlob;
        public SKTextBlob? SubtitleBlob;
        public float SubtitleWidth;
        public SKTextBlob? BadgeBlob;
        public float BadgeWidth;

        public CachedRowBlobs(
            bool valid,
            bool bold,
            SKTextBlob? labelBlob,
            SKTextBlob? subtitleBlob,
            float subtitleWidth,
            SKTextBlob? badgeBlob,
            float badgeWidth)
        {
            Valid = valid;
            Bold = bold;
            LabelBlob = labelBlob;
            SubtitleBlob = subtitleBlob;
            SubtitleWidth = subtitleWidth;
            BadgeBlob = badgeBlob;
            BadgeWidth = badgeWidth;
        }

        public void Dispose()
        {
            LabelBlob?.Dispose();
            SubtitleBlob?.Dispose();
            BadgeBlob?.Dispose();
            LabelBlob = null;
            SubtitleBlob = null;
            BadgeBlob = null;
            Valid = false;
        }
    }
}
