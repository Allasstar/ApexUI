namespace ApexUI.Gallery.Examples;

/// Demonstrates app-level & platform features: ButtonGroup toolbars, live KeyHint status bar (ModifiersChanged),
/// CommandManager shortcuts with KeyRepeat, native file dialogs, window title control and the GPU worker.
public class SystemExample : Widget
{
    private const string Pointer = "M5 3l14 8-6 2-3 6z";
    private const string Hand    = "M7 11V6a2 2 0 0 1 4 0v5 M11 10V4a2 2 0 0 1 4 0v6 M15 10V6a2 2 0 0 1 4 0v8a7 7 0 0 1-7 7h-1a7 7 0 0 1-6-4l-2-4a2 2 0 0 1 3-2l2 3";
    private const string Square  = "M4 4h16v16H4z";
    private const string Circle  = "M12 3a9 9 0 1 0 0 18a9 9 0 1 0 0-18z";
    private const string Undo    = "M9 14L4 9l5-5 M4 9h11a5 5 0 0 1 0 10h-3";
    private const string Redo    = "M15 14l5-5-5-5 M20 9H9a5 5 0 0 0 0 10h3";
    private const string Minus   = "M6 12h12";
    private const string Plus    = "M6 12h12 M12 6v12";
    private const int    PictureSize = 192;

    private static readonly (string Key, string Text, KeyHintKind Kind)[] Hints =
    [
        ("LMB",   "Select",  KeyHintKind.Mouse),
        ("Drag",  "Marquee", KeyHintKind.Mouse),
        ("Shift", "Add",     KeyHintKind.Key),
        ("Ctrl",  "Deepest", KeyHintKind.Key),
        ("Alt",   "Measure", KeyHintKind.Key),
    ];

    private readonly CommandManager _commands = new();
    private readonly Label _repeat = new() { WordWrap = true, Role = TextRole.Small, ColorSource = t => t.OnSurfaceMuted };
    private readonly KeyHint[] _hints = new KeyHint[Hints.Length];
    private UiHost? _host;

    public SystemExample()
    {
        // ── Toolbar (ButtonGroup) ─────────────────────────────────────────────
        IconButton pointer = ToolButton(Pointer), hand = ToolButton(Hand), square = ToolButton(Square), circle = ToolButton(Circle);
        IconButton[] tools = [pointer, hand, square, circle];
        foreach (var tool in tools)
        {
            tool.OnPress(() =>
            {
                foreach (var other in tools) other.IsSelected = other == tool;
            });
        }
        pointer.IsSelected = true;

        int zoom = 100;
        var zoomLabel = new Label { Text = "100%", Role = TextRole.Small, MinWidth = 40f };
        void Zoom(int step)
        {
            zoom = Math.Clamp(zoom + step, 10, 400);
            zoomLabel.Text = $"{zoom}%";
        }

        var file = new MenuButton("File")
            .AddItem("Open…", () => { })
            .AddItem("Save", () => { })
            .AddSeparator()
            .AddItem("Export…", () => { });

        var select  = new ButtonGroup(pointer, hand);
        var draw    = new ButtonGroup(square, circle);
        var history = new ButtonGroup(ToolButton(Undo), ToolButton(Redo));
        var view    = new ButtonGroup(
            new IconButton(new Icon(Minus, IconStyle.Stroke), () => Zoom(-10)),
            zoomLabel,
            new IconButton(new Icon(Plus, IconStyle.Stroke), () => Zoom(10))).WithChildrenCentered();
        var menu    = new ButtonGroup(file);

        var toolbar = new Adaptive(size => size == WindowClass.Compact
            ? new Wrap(select, draw, history, view, menu).WithSpacing(8f, 8f)
            : new Row(select, draw, new Spacer(), history, view, menu) { SpacingSource = t => t.SpacingSm })
        {
            Padding          = new Thickness(8f, 6f),
            BackgroundSource = t => t.Background,
            CornerRadius     = 8f,
        };

        var verticalGroup = new ButtonGroup(Orientation.Vertical, ToolButton(Square), ToolButton(Circle)) { HAlign = HAlign.Left };

        // ── KeyHint status bar ────────────────────────────────────────────────
        for (int i = 0; i < Hints.Length; i++)
            _hints[i] = new KeyHint(Hints[i].Key, Hints[i].Text, Hints[i].Kind);
        var statusBar = new Wrap(_hints)
        {
            HorizontalSpacing = 12f,
            VerticalSpacing   = 4f,
            Padding           = new Thickness(8f, 4f),
            BackgroundSource  = t => t.Background,
            CornerRadius      = 8f,
        };

        // ── CommandManager ────────────────────────────────────────────────────
        int count = 0;
        var counter = new Label { Text = "Count: 0", Role = TextRole.Subheading, Bold = true };
        var cmdLog  = new Label { Text = "Press a shortcut…", Role = TextRole.Small, ColorSource = t => t.OnSurfaceMuted };

        void SetCount(int value)
        {
            count = value;
            counter.Text = $"Count: {count}";
        }

        var increment = _commands.Add("count.up",    "Increment", () => SetCount(count + 1), "Mod+Up", "Equal");
        var decrement = _commands.Add("count.down",  "Decrement", () => SetCount(count - 1), "Mod+Down", "Minus");
        var reset     = _commands.Add("count.reset", "Reset",     () => SetCount(0),         "R");
        increment.Repeats = true;
        decrement.Repeats = true;
        _commands.Executed += c => cmdLog.Text = $"Ran \"{c.Label}\"";

        var enabled = new Checkbox(true, "Commands enabled", on =>
        {
            increment.IsEnabled = on;
            decrement.IsEnabled = on;
            reset.IsEnabled     = on;
        });

        // ── Platform: file dialogs & window title ─────────────────────────────
        var path    = new Label { Text = "No file chosen", WordWrap = true, Role = TextRole.Small, ColorSource = t => t.OnSurfaceMuted };
        var filters = new[] { new FileFilter("Text files", ["txt", "md"]), new FileFilter("All files", ["*"]) };

        async void Open()
        {
            string? chosen = await Host!.Platform.OpenFileAsync(new FileDialogOptions("Open a file", filters));
            path.Text = chosen ?? "Cancelled";
        }

        async void Save()
        {
            string? chosen = await Host!.Platform.SaveFileAsync(new FileDialogOptions("Save a file", filters, "notes.txt"));
            path.Text = chosen ?? "Cancelled";
        }

        async void PickFolder()
        {
            string? chosen = await Host!.Platform.PickFolderAsync("Choose a folder");
            path.Text = chosen ?? "Cancelled";
        }

        var title = new TextInput { Grow = 1f }.WithValue("ApexUI Demo");

        // ── Platform: GPU worker ──────────────────────────────────────────────
        Image picture;
        using (var blank = new SKBitmap(PictureSize, PictureSize))
        {
            blank.Erase(SKColors.Black);
            picture = Image.FromBitmap(blank).WithSize(PictureSize, PictureSize);
        }

        var gpuStatus = new Label
        {
            Text = "Draws a picture off the UI thread: on IPlatform.GpuWorker when the platform has one, else on the CPU. Headless tools can create one directly with DesktopGpuWorker.TryCreateStandalone().",
            WordWrap = true,
            Role = TextRole.Small,
            ColorSource = t => t.OnSurfaceMuted,
        };
        int seed = 0;

        async void RenderOffThread()
        {
            int pictureSeed = ++seed;
            TimeSpan start = Host!.Platform.Now;
            IGpuWorker? gpu = Host.Platform.GpuWorker;
            using SKBitmap bitmap = gpu is null
                ? await Task.Run(() => DrawPicture(null, pictureSeed))
                : await gpu.RunAsync(context => DrawPicture(context, pictureSeed));
            picture.SetBitmap(bitmap);
            string where = gpu is null ? "CPU (no GPU worker on this platform)" : "GPU worker";
            gpuStatus.Text = $"{where}: {(Host.Platform.Now - start).TotalMilliseconds:0} ms";
        }

        AddChild(new PaddingBox(
            new Column(

                // ── Toolbar & KeyHints ────────────────────────────────────────
                new Label { Text = "Toolbar (ButtonGroup) & KeyHint", Bold = true, Role = TextRole.Heading },
                MakeCard(new Column(
                    new Label { Text = "Grouped toolbars on a shared rounded surface:", WordWrap = true },
                    toolbar,
                    new Row(new Label { Text = "Vertical:", VAlign = VAlign.Center }, verticalGroup).WithSpacing(12f),
                    new Separator { Margin = new Thickness(0, 4f) },
                    new Label { Text = "Hold Shift, Ctrl or Alt to filter & highlight the active modifier hint:", WordWrap = true },
                    statusBar,
                    new Toggle(false, "Larger hints (theme tokens)").OnChange(UseLargerHints),
                    new Wrap(
                        new KeyHint("Enter", "Finish"),
                        new KeyHint("Esc",   "Cancel"),
                        new KeyHint("RMB",   "Cancel", KeyHintKind.Mouse),
                        new KeyHint("Shift", "Highlighted") { IsHighlighted = true }
                    ).WithSpacing(16f, 8f)
                ).WithSpacing(10f)),

                new Separator { Margin = new Thickness(0, 4f) },

                // ── Commands & KeyRepeat ──────────────────────────────────────
                new Label { Text = "Commands & Keyboard Shortcuts", Bold = true, Role = TextRole.Heading },
                MakeCard(new Column(
                    new Label
                    {
                        Text     = "Shortcuts run when no focused widget consumes the key. Single-key shortcuts (R, =, -) suspend while a text field has focus; all shortcuts pause while a modal dialog is open.",
                        WordWrap = true,
                    },
                    counter,
                    new Row(
                        new Tooltip(new Button("−").WithCommand(decrement), decrement.Tooltip),
                        new Tooltip(new Button("+").WithCommand(increment), increment.Tooltip),
                        new Tooltip(new Button("Reset").WithVariant(ButtonVariant.Secondary).WithCommand(reset), reset.Tooltip)
                    ).WithSpacing(8f),
                    enabled,
                    cmdLog,
                    _repeat,
                    new TextInput("Type here: R stays a letter; hold an arrow or Backspace")
                ).WithSpacing(10f)),

                new Separator { Margin = new Thickness(0, 4f) },

                // ── Platform integration ──────────────────────────────────────
                new Label { Text = "Platform — File Dialogs & Window Title", WordWrap = true, Bold = true, Role = TextRole.Heading },
                MakeCard(new Column(
                    new Wrap(
                        new Button("Open…", Open),
                        new Button("Save as…", Save) { IsEnabled = !AppPlatform.IsMobile }.WithVariant(ButtonVariant.Secondary),
                        new Button("Folder…", PickFolder) { IsEnabled = !AppPlatform.IsMobile }.WithVariant(ButtonVariant.Secondary)
                    ).WithSpacing(8f, 8f),
                    path,
                    new Separator { Margin = new Thickness(0, 4f) },
                    new Row(title, new Button("Set Window Title", () => Host!.Platform.SetTitle(title.Value))).WithSpacing(8f)
                ).WithSpacing(10f)),

                new Separator { Margin = new Thickness(0, 4f) },

                new Label { Text = "Platform — GPU Worker", Bold = true, Role = TextRole.Heading },
                MakeCard(new Column(
                    new Button("Render off the UI thread", RenderOffThread),
                    gpuStatus,
                    picture
                ).WithSpacing(10f))

            ).WithSpacing(16f),
            new Thickness(24f)
        ));
    }

    protected override void OnAttached(UiHost host)
    {
        _host = host;
        _commands.Attach(host);
        host.ModifiersChanged += ShowHeld;
        ShowHeld(host.Modifiers);

        KeyRepeat repeat = host.KeyRepeat;
        _repeat.Text = $"Hold a shortcut: + and − repeat, Reset runs once. Keys repeat after {repeat.Delay.TotalMilliseconds:0} ms, " +
            $"{1 / repeat.Interval.TotalSeconds:0.#} times a second.";
    }

    protected override void OnDetached()
    {
        _commands.Detach();
        if (_host is not null) _host.ModifiersChanged -= ShowHeld;
        _host = null;
    }

    private void UseLargerHints(bool on)
    {
        if (_host is null) return;
        Theme theme = _host.Theme;
        _host.Theme = on
            ? theme with { KeyHintFontSize = theme.FontSizeSmall * 1.25f, KeyHintText = theme.OnSurface, KeyHintBorder = theme.OnSurfaceMuted }
            : theme with { KeyHintFontSize = 0f, KeyHintText = SKColor.Empty, KeyHintBorder = SKColor.Empty };
    }

    private void ShowHeld(KeyModifiers held)
    {
        for (int i = 0; i < _hints.Length; i++)
        {
            KeyModifiers key = Hints[i].Key switch
            {
                "Shift" => KeyModifiers.Shift,
                "Ctrl"  => KeyModifiers.Control,
                "Alt"   => KeyModifiers.Alt,
                _       => KeyModifiers.None,
            };
            bool holding = (held & (KeyModifiers.Shift | KeyModifiers.Control | KeyModifiers.Alt)) != 0;
            _hints[i].IsVisible     = !holding || (key & held) != 0;
            _hints[i].IsHighlighted = holding && (key & held) != 0;
        }
    }

    // Runs on the worker's thread; the GPU surface never leaves it, only the pixels read back.
    private static SKBitmap DrawPicture(GRContext? gpu, int seed)
    {
        var info = new SKImageInfo(PictureSize, PictureSize, SKColorType.Rgba8888, SKAlphaType.Premul);
        using SKSurface surface = (gpu is null ? null : SKSurface.Create(gpu, false, info)) ?? SKSurface.Create(info);
        SKCanvas canvas = surface.Canvas;
        canvas.Clear(SKColors.Black);
        var random = new Random(seed);
        using var paint = new SKPaint { IsAntialias = true, BlendMode = SKBlendMode.Plus };
        for (int i = 0; i < 400; i++)
        {
            paint.Color = SKColor.FromHsv(random.Next(360), 70f, 60f, 90);
            canvas.DrawCircle(random.Next(PictureSize), random.Next(PictureSize), 4 + random.Next(28), paint);
        }

        var bitmap = new SKBitmap(info);
        surface.ReadPixels(info, bitmap.GetPixels(), bitmap.RowBytes, 0, 0);
        return bitmap;
    }

    private static IconButton ToolButton(string path) => new(new Icon(path, IconStyle.Stroke));

    private static Widget MakeCard(Widget content)
        => new PaddingBox(content, 16f)
        {
            BackgroundSource = t => t.Surface,
            CornerRadius     = 8f,
        };
}
