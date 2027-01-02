namespace ApexUI.Gallery.Examples;

/// Demonstrates adapting to the device: AppPlatform checks, WindowClass, Adaptive, Row.StackBelow, SafeArea
/// and the on-screen keyboard.
public class AdaptiveExample : Widget
{
    private readonly Label _window = new() { WordWrap = true };
    private readonly Action<WindowClass> _showWindow;

    public AdaptiveExample()
    {
        _showWindow = _ => ShowWindow();

        AddChild(new PaddingBox(
            new Column(
                Heading("Platform — AppPlatform"),
                Card(
                    new Label { Text = $"Running on {AppPlatform.Kind}", Bold = true },
                    new Label { Text = PlatformText(), WordWrap = true }),

                Heading("Window — WindowClass"),
                Card(
                    _window,
                    Note("Resize the window, turn the phone, or change UI Scale in Settings. Compact is under 600 wide, Expanded from 840.")),

                Heading("Adaptive — another layout per width"),
                Card(new Adaptive(size => size switch
                {
                    WindowClass.Compact => new Column(Tiles()).WithSpacing(8f),
                    WindowClass.Medium  => TileGrid(columns: 2),
                    _                   => TileGrid(columns: 4),
                })),

                Heading("Row.WithStackBelow — follows its own space"),
                Card(
                    new Row(
                        new TextInput("First name") { Grow = 1f },
                        new TextInput("Last name") { Grow = 1f },
                        new Button("Save")).WithSpacing(8f).WithStackBelow(420f),
                    Note("A column while the row is offered less than 420.")),

                Heading("On-screen keyboard"),
                Card(
                    new TextInput("Text keyboard"),
                    new TextInput("Number keyboard").AsFloat(),
                    Note("On a phone the focused field stays above the keyboard. Hold a field for Copy and Paste."))
            ).WithSpacing(12f),
            new Thickness(20f)));
    }

    protected override void OnAttached(UiHost host)
    {
        host.WindowClassChanged += _showWindow;
        ShowWindow();
    }

    protected override void OnDetached() => Host!.WindowClassChanged -= _showWindow;

    private void ShowWindow()
        => _window.Text = $"WindowClass.{Host!.WindowClass}, {(Host.PrefersTouch ? "used with fingers" : "used with a mouse")}";

    private static string PlatformText()
    {
        if (AppPlatform.IsAndroid) return "Android: Back closes popups first, then goes to the page list.";
        if (AppPlatform.IsIOS)     return "iOS: the page stays out of the notch and the home indicator.";
        if (AppPlatform.IsWeb)     return "Web: the same code runs in the browser.";
        if (AppPlatform.IsMacOS)   return "macOS: shortcuts use Cmd.";
        return "Windows or Linux: shortcuts use Ctrl.";
    }

    private static Widget[] Tiles() =>
    [
        Tile("Sales", "1,204"), Tile("Visitors", "18,310"), Tile("Orders", "342"), Tile("Returns", "7"),
    ];

    private static Widget TileGrid(int columns)
    {
        var grid = new Grid().WithColumns(columns).WithSpacing(8f, 8f);
        var tiles = Tiles();
        for (int i = 0; i < tiles.Length; i++) grid.Add(tiles[i], i % columns, i / columns);
        return grid;
    }

    private static Widget Tile(string title, string value)
        => new Column(
            new Label { Text = title, Role = TextRole.Small, ColorSource = t => t.OnSurfaceMuted },
            new Label { Text = value, Role = TextRole.Heading, Bold = true })
        {
            Padding          = new Thickness(12f),
            CornerRadius     = 8f,
            BackgroundSource = t => t.Background,
        };

    private static Label Heading(string text) => new() { Text = text, Bold = true, Role = TextRole.Heading, WordWrap = true };

    private static Label Note(string text)
        => new() { Text = text, WordWrap = true, Role = TextRole.Small, ColorSource = t => t.OnSurfaceMuted };

    private static Widget Card(params Widget[] children)
        => new Column(children)
        {
            Spacing          = 10f,
            Padding          = new Thickness(16f),
            CornerRadius     = 10f,
            BackgroundSource = t => t.Surface,
        };
}
