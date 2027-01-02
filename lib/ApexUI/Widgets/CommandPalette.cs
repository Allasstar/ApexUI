namespace ApexUI.Widgets;

/// A single actionable entry displayed in a CommandPalette.
public sealed class CommandPaletteItem
{
    public required string Id { get; init; }

    public required string Title { get; init; }

    public string Category { get; init; } = "";

    public string Shortcut { get; init; } = "";

    public string Keywords { get; init; } = "";

    public required Action Execute { get; init; }

    public Func<bool>? CanExecute { get; init; }

    public bool IsEnabled => CanExecute is null || CanExecute();
}

/// Bitmask tracking matched character positions up to 128 characters without heap allocations.
public readonly record struct MatchBits(ulong Low, ulong High)
{
    public bool IsEmpty => Low == 0UL && High == 0UL;

    public MatchBits With(int index)
    {
        if ((uint)index < 64u) return new MatchBits(Low | (1UL << index), High);
        if ((uint)index < 128u) return new MatchBits(Low, High | (1UL << (index - 64)));
        return this;
    }

    public bool Contains(int index)
    {
        if ((uint)index < 64u) return (Low & (1UL << index)) != 0UL;
        if ((uint)index < 128u) return (High & (1UL << (index - 64))) != 0UL;
        return false;
    }

    public MatchBits Union(MatchBits other) => new(Low | other.Low, High | other.High);
}

/// Allocation-free fuzzy subsequence matcher with prefix, word-boundary, and camelCase scoring.
public static class CommandPaletteMatcher
{
    private const int ExactMatchBonus = 120;
    private const int PrefixBonus = 60;
    private const int BoundaryBonus = 24;
    private const int ConsecutiveBaseBonus = 16;
    private const int ConsecutiveStepBonus = 4;
    private const int BaseMatchCharScore = 6;
    private const int MaxGapPenalty = 16;
    private const int MaxStartPenalty = 20;

    public static bool TryMatch(
        ReadOnlySpan<char> query,
        ReadOnlySpan<char> title,
        ReadOnlySpan<char> category,
        ReadOnlySpan<char> keywords,
        out int score,
        out MatchBits titleHits,
        out MatchBits categoryHits)
    {
        query = query.Trim();
        if (query.IsEmpty)
        {
            score = 0;
            titleHits = default;
            categoryHits = default;
            return true;
        }

        bool hasSpace = query.IndexOf(' ') >= 0;
        bool matched = false;
        int bestScore = int.MinValue;
        MatchBits bestTitle = default;
        MatchBits bestCategory = default;

        // 1. Direct subsequence match against title (highest priority).
        if (TryMatchField(query, title, out int directTitleScore, out MatchBits directTitleHits))
        {
            matched = true;
            bestScore = directTitleScore + 40;
            bestTitle = directTitleHits;
            bestCategory = default;
        }

        // 2. Multi-token match across title, category, and keywords when query has spaces.
        if (hasSpace && TryMatchTokens(query, title, category, keywords, out int tokenScore, out MatchBits tokenTitle, out MatchBits tokenCategory))
        {
            if (!matched || tokenScore > bestScore)
            {
                matched = true;
                bestScore = tokenScore;
                bestTitle = tokenTitle;
                bestCategory = tokenCategory;
            }
        }

        // 3. Single-token fallbacks: category, category+title boundary span, and keywords.
        if (!hasSpace)
        {
            if (!category.IsEmpty && TryMatchField(query, category, out int catScore, out MatchBits catHits))
            {
                int weighted = (catScore * 3) / 4;
                if (!matched || weighted > bestScore)
                {
                    matched = true;
                    bestScore = weighted;
                    bestTitle = default;
                    bestCategory = catHits;
                }
            }

            if (!category.IsEmpty && TryMatchCombined(query, category, title, out int combScore, out MatchBits combCat, out MatchBits combTitle))
            {
                int weighted = combScore - 10;
                if (!matched || weighted > bestScore)
                {
                    matched = true;
                    bestScore = weighted;
                    bestTitle = combTitle;
                    bestCategory = combCat;
                }
            }

            if (!keywords.IsEmpty && TryMatchField(query, keywords, out int kwScore, out _))
            {
                int weighted = kwScore / 2;
                if (!matched || weighted > bestScore)
                {
                    matched = true;
                    bestScore = weighted;
                    bestTitle = default;
                    bestCategory = default;
                }
            }
        }

        if (!matched)
        {
            score = 0;
            titleHits = default;
            categoryHits = default;
            return false;
        }

        score = bestScore;
        titleHits = bestTitle;
        categoryHits = bestCategory;
        return true;
    }

    private static bool TryMatchTokens(
        ReadOnlySpan<char> query,
        ReadOnlySpan<char> title,
        ReadOnlySpan<char> category,
        ReadOnlySpan<char> keywords,
        out int totalScore,
        out MatchBits titleHits,
        out MatchBits categoryHits)
    {
        totalScore = 0;
        titleHits = default;
        categoryHits = default;

        int pos = 0;
        int tokenCount = 0;
        while (pos < query.Length)
        {
            while (pos < query.Length && query[pos] == ' ') pos++;
            if (pos >= query.Length) break;

            int start = pos;
            while (pos < query.Length && query[pos] != ' ') pos++;
            ReadOnlySpan<char> token = query[start..pos];
            tokenCount++;

            int tokenBest = int.MinValue;
            MatchBits tokenTitle = default;
            MatchBits tokenCategory = default;
            bool tokenMatched = false;

            if (TryMatchField(token, title, out int ts, out MatchBits th))
            {
                tokenMatched = true;
                tokenBest = ts + 25;
                tokenTitle = th;
            }

            if (!category.IsEmpty && TryMatchField(token, category, out int cs, out MatchBits ch))
            {
                int weighted = (cs * 3) / 4;
                if (!tokenMatched || weighted > tokenBest)
                {
                    tokenMatched = true;
                    tokenBest = weighted;
                    tokenTitle = default;
                    tokenCategory = ch;
                }
            }

            if (!keywords.IsEmpty && TryMatchField(token, keywords, out int ks, out _))
            {
                int weighted = ks / 2;
                if (!tokenMatched || weighted > tokenBest)
                {
                    tokenMatched = true;
                    tokenBest = weighted;
                    tokenTitle = default;
                    tokenCategory = default;
                }
            }

            if (!tokenMatched)
            {
                totalScore = 0;
                titleHits = default;
                categoryHits = default;
                return false;
            }

            totalScore += tokenBest;
            titleHits = titleHits.Union(tokenTitle);
            categoryHits = categoryHits.Union(tokenCategory);
        }

        return tokenCount > 0;
    }

    // Matches a single query spanning category followed by title (e.g. "vout" -> "View" + "Outline").
    private static bool TryMatchCombined(
        ReadOnlySpan<char> query,
        ReadOnlySpan<char> category,
        ReadOnlySpan<char> title,
        out int score,
        out MatchBits categoryHits,
        out MatchBits titleHits)
    {
        score = 0;
        categoryHits = default;
        titleHits = default;
        if (query.Length < 2) return false;

        int bestScore = int.MinValue;
        MatchBits bestCat = default;
        MatchBits bestTitle = default;
        bool matched = false;

        for (int split = 1; split < query.Length; split++)
        {
            ReadOnlySpan<char> left = query[..split];
            ReadOnlySpan<char> right = query[split..];
            if (!TryMatchField(left, category, out int cs, out MatchBits ch)) continue;
            if (!TryMatchField(right, title, out int ts, out MatchBits th)) continue;

            int combined = (cs * 3) / 4 + ts;
            if (!matched || combined > bestScore)
            {
                matched = true;
                bestScore = combined;
                bestCat = ch;
                bestTitle = th;
            }
        }

        if (!matched) return false;
        score = bestScore;
        categoryHits = bestCat;
        titleHits = bestTitle;
        return true;
    }

    internal static bool TryMatchField(
        ReadOnlySpan<char> query,
        ReadOnlySpan<char> text,
        out int score,
        out MatchBits hits)
    {
        score = 0;
        hits = default;
        if (query.IsEmpty) return true;
        if (query.Length > text.Length) return false;

        // Fast O(N) subsequence rejection before scoring.
        int qi = 0;
        for (int ti = 0; ti < text.Length && qi < query.Length; ti++)
        {
            if (CharEqualsIgnoreCase(query[qi], text[ti])) qi++;
        }

        if (qi < query.Length) return false;

        // Try starting from every occurrence of query[0] and pick the highest-scoring alignment.
        int bestScore = int.MinValue;
        MatchBits bestHits = default;
        char first = query[0];

        for (int start = 0; start <= text.Length - query.Length; start++)
        {
            if (!CharEqualsIgnoreCase(first, text[start])) continue;

            if (!TryScoreFrom(query, text, start, out int candidateScore, out MatchBits candidateHits))
                break;

            if (candidateScore > bestScore)
            {
                bestScore = candidateScore;
                bestHits = candidateHits;
            }
        }

        if (bestScore == int.MinValue) return false;

        // Prefix and exact match bonuses.
        bool isPrefix = true;
        for (int i = 0; i < query.Length; i++)
        {
            if (!CharEqualsIgnoreCase(query[i], text[i]))
            {
                isPrefix = false;
                break;
            }
        }

        if (isPrefix)
        {
            bestScore += PrefixBonus;
            if (query.Length == text.Length) bestScore += ExactMatchBonus;
        }

        bestScore -= text.Length / 4;
        score = bestScore;
        hits = bestHits;
        return true;
    }

    private static bool TryScoreFrom(
        ReadOnlySpan<char> query,
        ReadOnlySpan<char> text,
        int firstIndex,
        out int score,
        out MatchBits hits)
    {
        hits = default;
        hits = hits.With(firstIndex);
        score = BaseMatchCharScore;
        if (IsWordBoundary(text, firstIndex)) score += BoundaryBonus;
        score -= Math.Min(firstIndex, MaxStartPenalty);

        int prev = firstIndex;
        int streak = 0;

        for (int qi = 1; qi < query.Length; qi++)
        {
            char target = query[qi];
            int remaining = query.Length - qi - 1;
            int searchEnd = text.Length - remaining;
            int chosen = -1;

            // Prefer immediate consecutive match first.
            if (prev + 1 < searchEnd && CharEqualsIgnoreCase(target, text[prev + 1]))
            {
                chosen = prev + 1;
            }
            else
            {
                // Otherwise prefer the earliest word-boundary match that still allows the rest of the query.
                int firstAny = -1;
                for (int ti = prev + 1; ti < searchEnd; ti++)
                {
                    if (!CharEqualsIgnoreCase(target, text[ti])) continue;
                    if (firstAny < 0) firstAny = ti;
                    if (IsWordBoundary(text, ti) && CanComplete(query[(qi + 1)..], text[(ti + 1)..]))
                    {
                        chosen = ti;
                        break;
                    }
                }

                if (chosen < 0) chosen = firstAny;
            }

            if (chosen < 0)
            {
                score = int.MinValue;
                hits = default;
                return false;
            }

            hits = hits.With(chosen);
            score += BaseMatchCharScore;

            if (chosen == prev + 1)
            {
                streak++;
                score += ConsecutiveBaseBonus + Math.Min(streak, 6) * ConsecutiveStepBonus;
            }
            else
            {
                streak = 0;
                int gap = chosen - prev - 1;
                score -= Math.Min(gap, MaxGapPenalty);
            }

            if (IsWordBoundary(text, chosen)) score += BoundaryBonus;
            prev = chosen;
        }

        return true;
    }

    private static bool CanComplete(ReadOnlySpan<char> query, ReadOnlySpan<char> text)
    {
        int qi = 0;
        for (int ti = 0; ti < text.Length && qi < query.Length; ti++)
        {
            if (CharEqualsIgnoreCase(query[qi], text[ti])) qi++;
        }

        return qi == query.Length;
    }

    private static bool IsWordBoundary(ReadOnlySpan<char> text, int index)
    {
        if (index == 0) return true;
        char prev = text[index - 1];
        if (prev is ' ' or '-' or '_' or '/' or '.' or ':' or '(' or '[' or '·' or '—') return true;
        return char.IsUpper(text[index]) && char.IsLower(prev);
    }

    private static bool CharEqualsIgnoreCase(char a, char b)
    {
        if (a == b) return true;
        if ((uint)(a - 'A') <= 'Z' - 'A') a = (char)(a + 32);
        if ((uint)(b - 'A') <= 'Z' - 'A') b = (char)(b + 32);
        return a == b || char.ToUpperInvariant(a) == char.ToUpperInvariant(b);
    }
}

/// Modal searchable command palette overlay with fuzzy subsequence matching, highlight spans,
/// category and shortcut columns, keyboard navigation, and MRU recency boosting.
public sealed class CommandPalette
{
    private const float DefaultPanelWidth = 560f;
    private const float TopOffset = 72f;
    private const float RowHeight = 36f;
    private const float EmptyStateHeight = 48f;
    private const int DefaultMaxVisibleRows = 10;

    private static readonly MatchRowComparer RowComparer = new();

    private readonly Overlay _overlay;
    private readonly Panel _panel;
    private readonly SearchInput _search;
    private readonly ResultList _results;
    private readonly List<CommandPaletteItem> _items = [];
    private readonly Dictionary<string, int> _mru = new(StringComparer.Ordinal);
    private MatchRow[] _matches = [];
    private int _matchCount;
    private int _mruSequence;
    private int _highlightedIndex = -1;
    private UiHost? _host;
    private Widget? _previousFocus;
    private Action<KeyEventArgs>? _onUnhandledKey;
    private bool _suppressQueryChange;

    public CommandPalette()
    {
        _search = new SearchInput(HandleKey, OnQueryChanged)
        {
            Placeholder = "Type a command…",
            Grow = 1f,
        };
        _results = new ResultList(this);
        _panel = new Panel(this, _search, _results, HandleKey);

        _overlay = new Overlay
        {
            IsModal = true,
            DismissOnClickOutside = true,
            ContentHAlign = HAlign.Center,
            ContentVAlign = VAlign.Top,
            PositionY = TopOffset,
            Content = _panel,
        };
        _overlay.Closed += OnOverlayClosed;
    }

    public IReadOnlyList<CommandPaletteItem> Items => _items;

    public bool IsOpen => _overlay.IsVisible;

    public string Query
    {
        get => _search.Value;
        set => _search.Value = value;
    }

    public string Placeholder
    {
        get => _search.Placeholder;
        set => _search.Placeholder = value;
    }

    public string EmptyText { get; set; } = "No matching commands";

    public bool ShowDisabled { get; set; }

    public float PanelWidth
    {
        get => _panel.PreferredWidth;
        set => _panel.PreferredWidth = Math.Max(280f, value);
    }

    public int MaxVisibleRows
    {
        get => _results.MaxVisibleRows;
        set => _results.MaxVisibleRows = Math.Clamp(value, 3, 24);
    }

    /// Optional shortcut that closes the palette when pressed while open (e.g. Mod+K).
    public KeyGesture? ToggleGesture { get; set; }

    public int VisibleCount => _matchCount;

    public int HighlightedIndex => _highlightedIndex;

    public CommandPaletteItem? HighlightedItem =>
        (uint)_highlightedIndex < (uint)_matchCount
            ? _items[_matches[_highlightedIndex].ItemIndex]
            : null;

    public event Action? Opened;

    public event Action? Closed;

    public event Action<CommandPaletteItem>? Executed;

    public CommandPaletteItem GetVisibleItem(int index) => _items[_matches[index].ItemIndex];

    public MatchBits GetVisibleTitleHits(int index) => _matches[index].TitleHits;

    public MatchBits GetVisibleCategoryHits(int index) => _matches[index].CategoryHits;

    public void SetItems(IReadOnlyList<CommandPaletteItem> items)
    {
        _items.Clear();
        for (int i = 0; i < items.Count; i++) _items.Add(items[i]);
        EnsureMatchCapacity(_items.Count);
        Refilter();
    }

    public void AddItem(CommandPaletteItem item)
    {
        _items.Add(item);
        EnsureMatchCapacity(_items.Count);
        Refilter();
    }

    public void ClearItems()
    {
        _items.Clear();
        _matchCount = 0;
        _highlightedIndex = -1;
        _results.ResetScroll();
        _results.InvalidateLayout();
    }

    public void RecordUsage(string id)
    {
        if (string.IsNullOrEmpty(id)) return;
        _mru[id] = ++_mruSequence;
    }

    public void ClearRecent()
    {
        _mru.Clear();
        _mruSequence = 0;
        if (IsOpen) Refilter();
    }

    public void Open(UiHost host)
    {
        _previousFocus = host.FocusedWidget;
        _suppressQueryChange = true;
        _search.Value = "";
        _suppressQueryChange = false;

        Refilter();
        _results.ResetScroll();
        _overlay.Open(host);

        _onUnhandledKey ??= OnHostUnhandledKey;
        if (_host != host)
        {
            if (_host is not null) _host.UnhandledKeyDown -= _onUnhandledKey;
            _host = host;
            host.UnhandledKeyDown += _onUnhandledKey;
        }

        _search.Focus();
        Opened?.Invoke();
    }

    public void Close()
    {
        if (!_overlay.IsVisible) return;
        CloseCore(restoreFocus: true);
    }

    public void Toggle(UiHost host)
    {
        if (IsOpen) Close();
        else Open(host);
    }

    public void Detach()
    {
        DetachKeyListener();
        _overlay.Detach();
    }

    public bool ExecuteHighlighted()
    {
        if ((uint)_highlightedIndex >= (uint)_matchCount) return false;
        return ExecuteMatch(_highlightedIndex);
    }

    // ── Filtering & execution ─────────────────────────────────────────────────

    private void EnsureMatchCapacity(int count)
    {
        if (_matches.Length >= count) return;
        int next = Math.Max(count, _matches.Length == 0 ? 32 : _matches.Length * 2);
        _matches = new MatchRow[next];
    }

    private void OnQueryChanged(string _)
    {
        if (_suppressQueryChange) return;
        Refilter();
        _results.ResetScroll();
    }

    private void Refilter()
    {
        ReadOnlySpan<char> query = _search.Value.AsSpan().Trim();
        bool hasQuery = !query.IsEmpty;
        int count = 0;
        int maxMru = _mruSequence;

        for (int i = 0; i < _items.Count; i++)
        {
            CommandPaletteItem item = _items[i];
            bool enabled = item.IsEnabled;
            if (!enabled && !ShowDisabled) continue;

            if (!CommandPaletteMatcher.TryMatch(
                query,
                item.Title.AsSpan(),
                item.Category.AsSpan(),
                item.Keywords.AsSpan(),
                out int score,
                out MatchBits titleHits,
                out MatchBits categoryHits))
            {
                continue;
            }

            _mru.TryGetValue(item.Id, out int mruStamp);
            if (hasQuery && mruStamp > 0 && maxMru > 0)
            {
                // Modest MRU recency boost (12..24) so recently used commands float above near ties
                // without overpowering exact prefix matches.
                int recency = (int)((long)mruStamp * 12 / maxMru);
                score += 12 + recency;
            }

            if (!enabled) score -= 500;

            _matches[count++] = new MatchRow(i, score, mruStamp, enabled, titleHits, categoryHits);
        }

        _matchCount = count;
        if (count > 1)
        {
            _matches.AsSpan(0, count).Sort(RowComparer);
        }

        _highlightedIndex = FindFirstEnabled();
        _panel.UpdateCountText();
        _results.InvalidateLayout();
        _results.Invalidate();
    }

    private int FindFirstEnabled()
    {
        for (int i = 0; i < _matchCount; i++)
        {
            if (_matches[i].Enabled) return i;
        }

        return _matchCount > 0 ? 0 : -1;
    }

    private bool ExecuteMatch(int matchIndex)
    {
        if ((uint)matchIndex >= (uint)_matchCount) return false;
        MatchRow row = _matches[matchIndex];
        CommandPaletteItem item = _items[row.ItemIndex];
        if (!item.IsEnabled) return false;

        RecordUsage(item.Id);
        // Close before invoking Execute so actions that open dialogs or focus widgets work cleanly.
        CloseCore(restoreFocus: true);
        item.Execute();
        Executed?.Invoke(item);
        return true;
    }

    private void CloseCore(bool restoreFocus)
    {
        Widget? previous = _previousFocus;
        UiHost? host = _host;
        _previousFocus = null;
        DetachKeyListener();
        _overlay.Close();

        if (restoreFocus && host is not null)
        {
            if (previous is not null && previous.Host == host && previous.Focusable && previous.IsEnabledInTree)
                previous.Focus();
            else if (ReferenceEquals(host.FocusedWidget, _search))
                host.ClearFocus();
        }
    }

    private void OnOverlayClosed()
    {
        Widget? previous = _previousFocus;
        UiHost? host = _host;
        _previousFocus = null;
        DetachKeyListener();

        if (host is not null && ReferenceEquals(host.FocusedWidget, _search))
        {
            if (previous is not null && previous.Host == host && previous.Focusable && previous.IsEnabledInTree)
                previous.Focus();
            else
                host.ClearFocus();
        }

        Closed?.Invoke();
    }

    private void DetachKeyListener()
    {
        if (_host is null) return;
        if (_onUnhandledKey is not null) _host.UnhandledKeyDown -= _onUnhandledKey;
        _host = null;
    }

    // ── Keyboard navigation ───────────────────────────────────────────────────

    private void OnHostUnhandledKey(KeyEventArgs e)
    {
        if (HandleKey(e)) e.Handled = true;
    }

    private bool HandleKey(KeyEventArgs e)
    {
        if (!IsOpen || e.Handled) return false;

        if (ToggleGesture is { } toggle && toggle.Matches(e))
        {
            Close();
            return true;
        }

        if (e.Modifiers != KeyModifiers.None) return false;

        switch (e.Key)
        {
            case Key.Escape:
                Close();
                return true;
            case Key.Down:
                MoveHighlight(1, wrap: true);
                return true;
            case Key.Up:
                MoveHighlight(-1, wrap: true);
                return true;
            case Key.PageDown:
                MoveHighlight(Math.Max(1, _results.VisiblePageRows - 1), wrap: false);
                return true;
            case Key.PageUp:
                MoveHighlight(-Math.Max(1, _results.VisiblePageRows - 1), wrap: false);
                return true;
            case Key.Enter or Key.KeypadEnter:
                ExecuteHighlighted();
                return true;
            default:
                return false;
        }
    }

    private void MoveHighlight(int delta, bool wrap)
    {
        if (_matchCount == 0) return;

        int next;
        if (wrap)
        {
            int step = delta >= 0 ? 1 : -1;
            next = _highlightedIndex < 0
                ? (step > 0 ? 0 : _matchCount - 1)
                : (_highlightedIndex + step + _matchCount) % _matchCount;

            // Skip disabled rows when wrapping if any enabled row exists.
            int guard = _matchCount;
            while (guard-- > 0 && !_matches[next].Enabled)
                next = (next + step + _matchCount) % _matchCount;
        }
        else
        {
            int start = _highlightedIndex < 0 ? 0 : _highlightedIndex;
            next = Math.Clamp(start + delta, 0, _matchCount - 1);
        }

        SetHighlight(next, scrollIntoView: true);
    }

    private void SetHighlight(int index, bool scrollIntoView)
    {
        int clamped = (uint)index < (uint)_matchCount ? index : -1;
        if (_highlightedIndex == clamped) return;
        _highlightedIndex = clamped;
        if (scrollIntoView && clamped >= 0) _results.EnsureVisible(clamped);
        _results.Invalidate();
    }

    // ── Data structs ──────────────────────────────────────────────────────────

    private readonly record struct MatchRow(
        int ItemIndex,
        int Score,
        int MruStamp,
        bool Enabled,
        MatchBits TitleHits,
        MatchBits CategoryHits);

    private sealed class MatchRowComparer : IComparer<MatchRow>
    {
        public int Compare(MatchRow a, MatchRow b)
        {
            int scoreCmp = b.Score.CompareTo(a.Score);
            if (scoreCmp != 0) return scoreCmp;

            int mruCmp = b.MruStamp.CompareTo(a.MruStamp);
            if (mruCmp != 0) return mruCmp;

            return a.ItemIndex.CompareTo(b.ItemIndex);
        }
    }

    // ── Internal widgets ──────────────────────────────────────────────────────

    private sealed class SearchInput : TextInput
    {
        private readonly Func<KeyEventArgs, bool> _onPaletteKey;

        public SearchInput(Func<KeyEventArgs, bool> onPaletteKey, Action<string> onChanged)
        {
            _onPaletteKey = onPaletteKey;
            MinWidth = 0f;
            ValueChanged += onChanged;
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (_onPaletteKey(e))
            {
                e.Handled = true;
                return;
            }

            base.OnKeyDown(e);
        }
    }

    private sealed class SearchIcon : Widget
    {
        public SearchIcon()
        {
            Width = 18f;
            Height = 18f;
            VAlign = VAlign.Center;
            IsHitTestVisible = false;
        }

        protected override void DrawCore(DrawContext ctx)
        {
            Rect b = LayoutBounds;
            float cx = b.X + b.Width * 0.44f;
            float cy = b.Y + b.Height * 0.44f;
            float r = b.Width * 0.28f;
            SKColor c = ctx.Theme.OnSurfaceMuted;
            ctx.StrokeCircle(cx, cy, r, c, 1.6f);
            float offset = r * 0.72f;
            ctx.DrawLine(cx + offset, cy + offset, b.Right - 2f, b.Bottom - 2f, c, 1.6f, SKStrokeCap.Round);
        }
    }

    private sealed class Panel : Widget
    {
        private readonly CommandPalette _owner;
        private readonly Func<KeyEventArgs, bool> _onKey;
        private readonly Label _countLabel;
        private readonly Column _column;

        public float PreferredWidth { get; set => SetLayoutProperty(ref field, value); } = DefaultPanelWidth;

        public Panel(CommandPalette owner, SearchInput search, ResultList results, Func<KeyEventArgs, bool> onKey)
        {
            _owner = owner;
            _onKey = onKey;
            BackgroundSource = t => t.Surface;

            _countLabel = new Label
            {
                Role = TextRole.Small,
                VAlign = VAlign.Center,
                ColorSource = t => t.OnSurfaceMuted,
                IsHitTestVisible = false,
            };

            var header = new Row(new SearchIcon(), search, _countLabel)
            {
                SpacingSource = t => t.SpacingSm,
                Padding = new Thickness(12f, 10f),
            };

            _column = new Column(header, new Separator(), results);
            AddChild(_column);
        }

        public void UpdateCountText()
        {
            int visible = _owner._matchCount;
            int total = _owner._items.Count;
            _countLabel.Text = visible == total ? $"{total}" : $"{visible} / {total}";
        }

        protected override float DefaultCornerRadius(Theme theme) => theme.CornerRadiusDialog;

        protected override Size MeasureCore(Size available)
        {
            float maxW = float.IsInfinity(available.Width) ? PreferredWidth : Math.Max(260f, available.Width - 32f);
            float width = Math.Min(PreferredWidth, maxW);
            _column.Measure(new Size(width, available.Height));
            return new Size(width, _column.DesiredSize.Height);
        }

        protected override void ArrangeCore(Rect content)
        {
            _column.Arrange(content);
        }

        protected override void DrawCore(DrawContext ctx)
        {
            ctx.StrokeRoundRect(LayoutBounds, CornerRadius, ctx.Theme.Border, 1f);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (_onKey(e)) e.Handled = true;
        }
    }

    private sealed class ResultList : Widget, ITouchScrollable
    {
        private const float ScrollStep = RowHeight * 2.5f;
        private const float HorizontalPadding = 12f;
        private const float VerticalPadding = 4f;
        private const float CategoryGap = 8f;
        private const float ShortcutGap = 10f;

        private readonly CommandPalette _owner;
        private float _scrollY;
        private float _lastPointerX = float.NaN;
        private float _lastPointerY = float.NaN;

        public int MaxVisibleRows { get; set => SetLayoutProperty(ref field, value); } = DefaultMaxVisibleRows;

        public int VisiblePageRows => Math.Max(1, (int)(LayoutBounds.Height / RowHeight));

        public ResultList(CommandPalette owner)
        {
            _owner = owner;
        }

        public void ResetScroll()
        {
            if (_scrollY == 0f) return;
            _scrollY = 0f;
            Invalidate();
        }

        public void EnsureVisible(int index)
        {
            float top = VerticalPadding + index * RowHeight;
            float bottom = top + RowHeight;
            float viewHeight = LayoutBounds.Height;
            if (viewHeight <= 0f) return;

            float maxScroll = MaxScroll(viewHeight);
            if (top < _scrollY + VerticalPadding)
                _scrollY = Math.Clamp(top - VerticalPadding, 0f, maxScroll);
            else if (bottom > _scrollY + viewHeight - VerticalPadding)
                _scrollY = Math.Clamp(bottom - viewHeight + VerticalPadding, 0f, maxScroll);
        }

        private float ContentHeight => _owner._matchCount == 0
            ? EmptyStateHeight
            : VerticalPadding * 2f + _owner._matchCount * RowHeight;

        private float MaxScroll(float viewHeight) => Math.Max(0f, ContentHeight - viewHeight);

        protected override Size MeasureCore(Size available)
        {
            float maxHeight = VerticalPadding * 2f + MaxVisibleRows * RowHeight;
            float h = Math.Min(ContentHeight, maxHeight);
            float w = float.IsInfinity(available.Width) ? DefaultPanelWidth : available.Width;
            return new Size(w, h);
        }

        protected override void OnPointerMoved(PointerEventArgs e)
        {
            // Ignore synthetic/unchanged moves so keyboard navigation doesn't fight a stationary cursor.
            if (MathF.Abs(e.X - _lastPointerX) < 0.5f && MathF.Abs(e.Y - _lastPointerY) < 0.5f) return;
            _lastPointerX = e.X;
            _lastPointerY = e.Y;

            int index = RowIndexAt(e.Y);
            if (index >= 0) _owner.SetHighlight(index, scrollIntoView: false);
        }

        protected override void OnPointerPressed(PointerEventArgs e)
        {
            if (e.Button != PointerButton.Left) return;
            int index = RowIndexAt(e.Y);
            if (index < 0) return;

            e.Handled = true;
            _owner.SetHighlight(index, scrollIntoView: false);
            if (e.Kind != PointerKind.Touch) _owner.ExecuteMatch(index);
        }

        // A finger that rests on a row may still scroll, so the command runs when it lifts.
        protected override void OnClick(PointerEventArgs e)
        {
            if (e.Kind != PointerKind.Touch) return;
            int index = RowIndexAt(e.Y);
            if (index < 0) return;

            e.Handled = true;
            _owner.ExecuteMatch(index);
        }

        protected override void OnWheel(WheelEventArgs e)
        {
            if (ScrollTo(_scrollY - e.DeltaY * ScrollStep)) e.Handled = true;
        }

        public bool CanScroll(Axes axis) => (axis & Axes.Vertical) != 0 && MaxScroll(LayoutBounds.Height) > 0f;

        bool ITouchScrollable.ScrollByTouch(float dx, float dy) => ScrollTo(_scrollY - dy);

        private bool ScrollTo(float y)
        {
            float next = Math.Clamp(y, 0f, MaxScroll(LayoutBounds.Height));
            if (MathF.Abs(next - _scrollY) < 0.01f) return false;
            _scrollY = next;
            Invalidate();
            return true;
        }

        private int RowIndexAt(float y)
        {
            if (_owner._matchCount == 0) return -1;
            float localY = y - LayoutBounds.Y + _scrollY - VerticalPadding;
            if (localY < 0f) return -1;
            int index = (int)(localY / RowHeight);
            return (uint)index < (uint)_owner._matchCount ? index : -1;
        }

        protected override void DrawCore(DrawContext ctx)
        {
            Theme t = ctx.Theme;
            Rect bounds = LayoutBounds;
            int count = _owner._matchCount;

            if (count == 0)
            {
                ctx.DrawText(_owner.EmptyText, bounds, t.OnSurfaceMuted, t.FontSizeBody, align: SKTextAlign.Center);
                return;
            }

            float maxScroll = MaxScroll(bounds.Height);
            if (_scrollY > maxScroll) _scrollY = maxScroll;
            bool hasScrollbar = maxScroll > 0.5f;
            float rightReserve = hasScrollbar ? t.ScrollbarSize + 4f : 0f;

            int first = Math.Max(0, (int)((_scrollY - VerticalPadding) / RowHeight));
            int last = Math.Min(count - 1, (int)((_scrollY + bounds.Height - VerticalPadding) / RowHeight) + 1);

            ctx.Canvas.Save();
            ctx.Canvas.ClipRect(new SKRect(bounds.X, bounds.Y, bounds.Right, bounds.Bottom));
            for (int i = first; i <= last; i++)
            {
                float rowY = bounds.Y + VerticalPadding + i * RowHeight - _scrollY;
                var rowRect = new Rect(bounds.X + 4f, rowY, bounds.Width - 8f - rightReserve, RowHeight);
                DrawRow(ctx, t, rowRect, i);
            }

            if (hasScrollbar)
            {
                DrawScrollbar(ctx, t, bounds, maxScroll);
            }
            ctx.Canvas.Restore();
        }

        private void DrawRow(DrawContext ctx, Theme t, Rect rowRect, int matchIndex)
        {
            MatchRow match = _owner._matches[matchIndex];
            CommandPaletteItem item = _owner._items[match.ItemIndex];
            bool selected = matchIndex == _owner._highlightedIndex;
            bool enabled = match.Enabled;

            if (selected)
            {
                ctx.FillRoundRect(rowRect, t.CornerRadiusControl, t.Primary.WithAlpha(0.16f));
                var bar = new Rect(rowRect.X + 1f, rowRect.Y + 6f, 3f, rowRect.Height - 12f);
                ctx.FillRoundRect(bar, 1.5f, t.Primary);
            }

            float left = rowRect.X + HorizontalPadding;
            float right = rowRect.Right - HorizontalPadding;
            float bodySize = t.FontSizeBody;
            float smallSize = t.FontSizeSmall;

            // Right column: shortcut keycap badge.
            if (!string.IsNullOrEmpty(item.Shortcut))
            {
                float shortcutTextW = ctx.MeasureText(item.Shortcut, smallSize);
                float chipPadX = smallSize * 0.5f;
                float chipW = shortcutTextW + chipPadX * 2f;
                float chipH = Math.Min(rowRect.Height - 10f, smallSize * t.LineHeight + 4f);
                var chipRect = new Rect(right - chipW, rowRect.CenterY - chipH * 0.5f, chipW, chipH);

                ctx.FillRoundRect(chipRect, t.CornerRadiusSmall, t.Background);
                ctx.StrokeRoundRect(chipRect, t.CornerRadiusSmall, t.KeyHintBorder);
                SKColor shortcutColor = enabled ? t.OnSurfaceMuted : t.OnSurfaceMuted.WithAlpha(0.5f);
                ctx.DrawText(item.Shortcut, chipRect, shortcutColor, smallSize, align: SKTextAlign.Center);

                right = chipRect.X - ShortcutGap;
            }

            // Left column: optional category pill.
            if (!string.IsNullOrEmpty(item.Category))
            {
                float catTextW = ctx.MeasureText(item.Category, smallSize);
                float pillPadX = 6f;
                float pillW = catTextW + pillPadX * 2f;
                float pillH = Math.Min(rowRect.Height - 12f, smallSize * t.LineHeight + 2f);
                var pillRect = new Rect(left, rowRect.CenterY - pillH * 0.5f, pillW, pillH);

                ctx.FillRoundRect(pillRect, t.CornerRadiusSmall, selected ? t.Primary.WithAlpha(0.18f) : t.SurfaceHover);
                var catTextRect = new Rect(pillRect.X + pillPadX, pillRect.Y, catTextW, pillRect.Height);
                SKColor catColor = enabled ? t.OnSurfaceMuted : t.OnSurfaceMuted.WithAlpha(0.5f);
                DrawHighlightedText(ctx, item.Category, catTextRect, smallSize, catColor, t.Primary, t.Primary.WithAlpha(0.22f), match.CategoryHits);

                left = pillRect.Right + CategoryGap;
            }

            // Middle column: title with matched-character highlight spans, clipped cleanly before shortcut.
            float titleW = right - left;
            if (titleW > 4f)
            {
                var titleRect = new Rect(left, rowRect.Y, titleW, rowRect.Height);
                SKColor titleColor = enabled ? t.OnSurface : t.OnSurfaceMuted.WithAlpha(0.6f);
                ctx.Canvas.Save();
                ctx.Canvas.ClipRect(new SKRect(titleRect.X, titleRect.Y, titleRect.Right, titleRect.Bottom));
                DrawHighlightedText(ctx, item.Title, titleRect, bodySize, titleColor, t.Primary, t.Primary.WithAlpha(0.20f), match.TitleHits);
                ctx.Canvas.Restore();
            }
        }

        private static void DrawHighlightedText(
            DrawContext ctx,
            string text,
            Rect bounds,
            float fontSize,
            SKColor baseColor,
            SKColor highlightColor,
            SKColor highlightBg,
            MatchBits hits)
        {
            if (hits.IsEmpty)
            {
                ctx.DrawText(text, bounds, baseColor, fontSize);
                return;
            }

            int len = Math.Min(text.Length, 128);
            ReadOnlySpan<char> span = text.AsSpan();
            float pillH = Math.Min(bounds.Height - 4f, fontSize * ctx.Theme.LineHeight);
            float pillY = bounds.CenterY - pillH * 0.5f;

            // 1. Background highlight pills for each contiguous matched run.
            int i = 0;
            while (i < len)
            {
                if (!hits.Contains(i)) { i++; continue; }
                int runStart = i;
                while (i < len && hits.Contains(i)) i++;
                int runEnd = i;

                float x0 = bounds.X + (runStart == 0 ? 0f : ctx.MeasureText(span[..runStart], fontSize));
                float x1 = bounds.X + ctx.MeasureText(span[..runEnd], fontSize);
                ctx.FillRoundRect(new Rect(x0 - 1f, pillY, Math.Max(2f, x1 - x0 + 2f), pillH), 3f, highlightBg);
            }

            // 2. Full text once via cached SKTextBlob (exact kerning, zero allocations).
            ctx.DrawText(text, bounds, baseColor, fontSize);

            // 3. Re-draw matched runs in accent color clipped strictly to each run's span.
            i = 0;
            while (i < len)
            {
                if (!hits.Contains(i)) { i++; continue; }
                int runStart = i;
                while (i < len && hits.Contains(i)) i++;
                int runEnd = i;

                float x0 = bounds.X + (runStart == 0 ? 0f : ctx.MeasureText(span[..runStart], fontSize));
                float x1 = bounds.X + ctx.MeasureText(span[..runEnd], fontSize);
                ctx.Canvas.Save();
                ctx.Canvas.ClipRect(new SKRect(x0, bounds.Y, x1, bounds.Bottom));
                ctx.DrawText(text, bounds, highlightColor, fontSize);
                ctx.Canvas.Restore();
            }
        }

        private void DrawScrollbar(DrawContext ctx, Theme t, Rect bounds, float maxScroll)
        {
            float barW = t.ScrollbarSize;
            float trackX = bounds.Right - barW - 2f;
            float trackY = bounds.Y + 4f;
            float trackH = Math.Max(1f, bounds.Height - 8f);
            var track = new Rect(trackX, trackY, barW, trackH);
            ctx.FillRoundRect(track, barW * 0.5f, t.ScrollbarTrack);

            float ratio = bounds.Height / ContentHeight;
            float thumbH = Math.Max(t.ScrollbarMinThumb, trackH * ratio);
            float thumbY = trackY + (_scrollY / maxScroll) * Math.Max(0f, trackH - thumbH);
            ctx.FillRoundRect(new Rect(trackX, thumbY, barW, thumbH), barW * 0.5f, t.ScrollbarThumb);
        }
    }
}
