namespace ApexUI.Widgets;

public class Label : Widget
{
    public string Text
    {
        get;
        set => SetLayoutProperty(ref field, value);
    } = "";

    public float FontSize
    {
        get;
        set => SetLayoutProperty(ref field, value);
    } = float.NaN; // NaN = the theme's size for Role

    /// When set, gives the font size from the current theme, ahead of FontSize and Role, for a theme token
    /// other than the role sizes.
    public Func<Theme, float>? FontSizeSource
    {
        get;
        set => SetLayoutProperty(ref field, value);
    }

    /// Which of the theme's font sizes the label uses while FontSize is not set.
    public TextRole Role
    {
        get;
        set => SetLayoutProperty(ref field, value);
    }

    public bool Bold
    {
        get;
        set => SetLayoutProperty(ref field, value);
    }

    public bool WordWrap
    {
        get;
        set => SetLayoutProperty(ref field, value);
    }

    public SKTextAlign TextAlign
    {
        get;
        set => SetRenderProperty(ref field, value);
    } = SKTextAlign.Left;

    /// When true and WordWrap is false, trims overflowing text with an ellipsis to fit the arranged width.
    public bool Ellipsis
    {
        get;
        set => SetLayoutProperty(ref field, value);
    }

    public SKColor? Color { get; set => SetRenderProperty(ref field, value); }

    /// When set, overrides Color at draw time using the current theme. It may read other widgets' state
    /// (a button's hover, a tab's selection); whatever changes that state must invalidate.
    public Func<Theme, SKColor>? ColorSource { get; set => SetRenderProperty(ref field, value); }

    /// Optional widget this label names. Right-clicking the label opens that widget's ResetHook menu
    /// when the label does not have its own reset hook.
    public Widget? Target { get; set; }

    public Label WithText(string text)    { Text = text;  return this; }
    public Label WithSize(float size)     { FontSize = size; return this; }
    public Label WithRole(TextRole role)  { Role = role; return this; }
    public Label WithColor(SKColor color) { Color = color; return this; }
    public Label AsBold()                 { Bold = true;  return this; }
    public Label WithWordWrap()           { WordWrap = true; return this; }
    public Label WithAlign(SKTextAlign align) { TextAlign = align; return this; }
    public Label WithEllipsis(bool ellipsis = true) { Ellipsis = ellipsis; return this; }
    public Label For(Widget target)       { Target = target; return this; }
    public Label WithReset(Func<bool> isDefault, Action reset, Action<ContextMenu>? extendMenu = null)
    {
        ResetHook.Attach(this, isDefault, reset, extendMenu: extendMenu);
        return this;
    }

    // Text measurement results, reused until text, font or wrap width change.
    private readonly List<string> _lines = [];
    private TextKey _linesKey;
    private float   _linesWidth = float.NaN;
    private TextKey _widthKey;
    private float   _width;

    // One blob per drawn line, rebuilt when text, font or wrap width change; null for an empty line.
    private readonly List<SKTextBlob?> _blobs = [];
    private TextKey _blobsKey;
    private float   _blobsWidth;
    private float   _singleBlobWidth;
    private bool    _blobsEllipsis;
    private bool    _hasBlobs;

    private readonly record struct TextKey(string? Text, string? Family, float FontSize, bool Bold);

    protected override Size MeasureCore(Size available)
    {
        // Must match the size DrawCore uses, or the measured box and the drawn text disagree.
        var   theme    = Theme;
        float fontSize = ResolvedFontSize(theme);
        float lineH    = fontSize * theme.LineHeight;

        if (!WordWrap || float.IsInfinity(available.Width))
        {
            float w = SingleLineWidth(fontSize) + 2;
            if (Ellipsis && !WordWrap && !float.IsInfinity(available.Width)) w = Math.Min(w, available.Width);
            return new Size(w, lineH);
        }

        return new Size(available.Width, Lines(fontSize, available.Width).Count * lineH);
    }

    protected override void DrawCore(DrawContext ctx)
    {
        float fontSize = ResolvedFontSize(ctx.Theme);
        var color = ColorSource?.Invoke(ctx.Theme) ?? Color ?? ctx.Theme.OnSurface;

        var blobs   = Blobs(ctx, fontSize);
        var content = ContentBounds;
        if (!WordWrap)
        {
            float x = TextAlign switch
            {
                SKTextAlign.Right  => Math.Max(content.X, content.Right - _singleBlobWidth),
                SKTextAlign.Center => content.X + Math.Max(0f, (content.Width - _singleBlobWidth) * 0.5f),
                _                  => content.X,
            };
            ctx.DrawText(blobs[0], new Rect(x, content.Y, content.Width, content.Height), color, fontSize, Bold);
            return;
        }

        float lineH = fontSize * ctx.Theme.LineHeight;
        for (int i = 0; i < blobs.Count; i++)
        {
            var lineRect = new Rect(content.X, content.Y + i * lineH, content.Width, lineH);
            ctx.DrawText(blobs[i], lineRect, color, fontSize, Bold);
        }
    }

    protected override void OnPointerReleased(PointerEventArgs e)
    {
        if (e.Button != PointerButton.Right || Host is not { } host) return;
        if (AttachedReset is not null) return;
        if (Target is { IsEnabledInTree: true, AttachedReset: { } reset })
        {
            e.Handled = true;
            reset.Show(host, e.WindowX, e.WindowY);
        }
    }

    protected override void OnDetached() => ReleaseBlobs();

    private float ResolvedFontSize(Theme theme) => FontSizeSource?.Invoke(theme) ?? (float.IsNaN(FontSize) ? theme.FontSize(Role) : FontSize);

    private List<SKTextBlob?> Blobs(DrawContext ctx, float fontSize)
    {
        var   key   = new TextKey(Text, ctx.FontFamily, fontSize, Bold);
        float width = WordWrap || Ellipsis ? ContentBounds.Width : -1f;
        if (_hasBlobs && key == _blobsKey && width == _blobsWidth && Ellipsis == _blobsEllipsis) return _blobs;

        ReleaseBlobs();
        var font = ctx.GetFont(fontSize, Bold);
        if (WordWrap)
        {
            foreach (var line in Lines(fontSize, width))
                _blobs.Add(line.Length == 0 ? null : SKTextBlob.Create(line, font));
            _singleBlobWidth = 0f;
        }
        else if (Ellipsis && Text.Length > 0 && font.MeasureText(Text) > width)
        {
            string elided = Elide(Text, font, width, out float measured);
            _blobs.Add(elided.Length == 0 ? null : SKTextBlob.Create(elided, font));
            _singleBlobWidth = measured;
        }
        else
        {
            _blobs.Add(Text.Length == 0 ? null : SKTextBlob.Create(Text, font));
            _singleBlobWidth = Text.Length == 0 ? 0f : font.MeasureText(Text);
        }
        _blobsKey      = key;
        _blobsWidth    = width;
        _blobsEllipsis = Ellipsis;
        _hasBlobs      = true;
        return _blobs;
    }

    private static string Elide(string text, SKFont font, float maxWidth, out float measured)
    {
        const string Mark = "…";
        float markWidth = font.MeasureText(Mark);
        if (maxWidth <= 0f) { measured = 0f; return ""; }
        if (markWidth > maxWidth) { measured = 0f; return ""; }

        int lo = 0, hi = text.Length;
        while (lo < hi)
        {
            int mid = (lo + hi + 1) / 2;
            if (font.MeasureText(text.AsSpan(0, mid)) + markWidth <= maxWidth) lo = mid;
            else hi = mid - 1;
        }

        string result = lo == 0 ? Mark : string.Concat(text.AsSpan(0, lo), Mark);
        measured = font.MeasureText(result);
        return result;
    }

    private void ReleaseBlobs()
    {
        foreach (var blob in _blobs) blob?.Dispose();
        _blobs.Clear();
        _hasBlobs = false;
    }

    private TextKey CurrentKey(float fontSize)
        => new(Text, Theme.FontFamily, fontSize, Bold);

    private float SingleLineWidth(float fontSize)
    {
        var key = CurrentKey(fontSize);
        if (key == _widthKey) return _width;

        using var font = LayoutFont.Get(Host, fontSize, Bold);
        _width    = font.Font.MeasureText(Text);
        _widthKey = key;
        return _width;
    }

    private List<string> Lines(float fontSize, float maxWidth)
    {
        var key = CurrentKey(fontSize);
        if (key == _linesKey && maxWidth == _linesWidth) return _lines;

        using var font = LayoutFont.Get(Host, fontSize, Bold);
        ComputeLines(Text, font.Font, maxWidth, _lines);
        _linesKey   = key;
        _linesWidth = maxWidth;
        return _lines;
    }

    private static void ComputeLines(string text, SKFont font, float maxWidth, List<string> result)
    {
        result.Clear();
        foreach (var paragraph in text.Split('\n'))
        {
            if (string.IsNullOrEmpty(paragraph)) { result.Add(""); continue; }
            var sb = new System.Text.StringBuilder();
            foreach (var word in paragraph.Split(' '))
            {
                if (sb.Length == 0)
                {
                    sb.Append(word);
                }
                else
                {
                    string candidate = sb + " " + word;
                    if (font.MeasureText(candidate) <= maxWidth)
                        sb.Append(' ').Append(word);
                    else
                    {
                        result.Add(sb.ToString());
                        sb.Clear().Append(word);
                    }
                }
            }
            if (sb.Length > 0) result.Add(sb.ToString());
        }
    }
}
