namespace ApexUI.Gallery.Examples;

/// Phone-style navigation: a list of pages, and the open page under a bar with a back arrow.
/// The system's Back button returns to the list.
public class PhoneNavigation : Widget
{
    private const string BackArrow = "M19 12H5 M11 6l-6 6 6 6";
    private const string Chevron   = "M9 6l6 6-6 6";

    private sealed class PageRow : Widget
    {
        private readonly Action _open;

        public PageRow(string title, Action open)
        {
            _open     = open;
            Focusable = true;
            AddChild(new Row(
                new Label { Text = title, VAlign = VAlign.Center, Grow = 1f },
                new Icon(Chevron, IconStyle.Stroke) { VAlign = VAlign.Center, ColorSource = t => t.OnSurfaceMuted })
            {
                IsHitTestVisible = false,
            });
        }

        protected override Thickness DefaultPadding(Theme theme) => new(theme.SpacingLg, theme.SpacingMd);

        protected override void OnClick(PointerEventArgs e)
        {
            e.Handled = true;
            _open();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.Key is not (Key.Enter or Key.Space)) return;
            e.Handled = true;
            _open();
        }

        protected override void DrawCore(DrawContext ctx)
        {
            if (IsPressed || IsHovered) ctx.FillRect(LayoutBounds, IsPressed ? ctx.Theme.SurfacePressed : ctx.Theme.SurfaceHover);
            var b = LayoutBounds;
            ctx.DrawLine(b.X + Padding.Left, b.Bottom, b.Right, b.Bottom, ctx.Theme.BorderSubtle, cap: SKStrokeCap.Butt);
        }
    }

    private readonly string     _title;
    private readonly IReadOnlyList<(string Title, Widget Content)> _pages;
    private readonly IconButton _back;
    private readonly Label      _heading;
    private readonly Scroll     _list;
    private readonly Stack      _content;

    /// The page on screen, -1 for the list.
    public int OpenPage { get; private set; } = -1;

    public int PageCount => _pages.Count;

    public event Action<int>? PageChanged;

    public PhoneNavigation(string title, IReadOnlyList<(string Title, Widget Content)> pages)
    {
        _title   = title;
        _pages   = pages;
        _back    = new IconButton(new Icon(BackArrow, IconStyle.Stroke), Back) { VAlign = VAlign.Center, IsVisible = false };
        _heading = new Label { Text = title, Bold = true, Role = TextRole.Subheading, VAlign = VAlign.Center, Grow = 1f, Ellipsis = true };

        var rows = new Column();
        for (int i = 0; i < pages.Count; i++)
        {
            int page = i;
            rows.Add(new PageRow(pages[i].Title, () => Open(page)));
        }

        _list    = new Scroll(rows);
        _content = new Stack([_list, .. pages.Select(p => p.Content)]) { Grow = 1f };
        foreach (var page in pages) page.Content.IsVisible = false;

        AddChild(new Column(
            new Row(_back, _heading)
            {
                MinHeight        = 52f,
                SpacingSource    = t => t.SpacingSm,
                Padding          = new Thickness(16f, 4f),
                BackgroundSource = t => t.Surface,
            },
            new Separator(),
            _content));
    }

    public void Open(int page) => Show(page);

    public void Back() => Show(-1);

    private void Show(int page)
    {
        if (page == OpenPage) return;
        if (OpenPage >= 0) _pages[OpenPage].Content.IsVisible = false;
        OpenPage        = page;
        _list.IsVisible = page < 0;
        _back.IsVisible = page >= 0;
        _heading.Text   = page < 0 ? _title : _pages[page].Title;
        if (page >= 0) _pages[page].Content.IsVisible = true;
        PageChanged?.Invoke(page);
    }

    protected override void OnAttached(UiHost host) => host.BackRequested += OnBackRequested;

    protected override void OnDetached() => Host!.BackRequested -= OnBackRequested;

    private void OnBackRequested(BackEventArgs e)
    {
        if (OpenPage < 0) return;
        Back();
        e.Handled = true;
    }
}
