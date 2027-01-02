namespace ApexUI.Gallery.Examples;

/// The Gallery's pages: tabs on a wide window, a list that opens one page at a time on a phone.
/// Both show the same page widgets, so turning the phone keeps what was typed and scrolled.
public class TabsExample : Widget
{
    private const int PageList = -1;

    private readonly (string Title, Widget Content)[] _pages;
    private int _openPage = PageList;

    public Bindable<float>  Scale           { get; }
    public Bindable<bool>   DarkMode        { get; }
    public Bindable<string> FontFamily      { get; }
    public Bindable<string> Preset          { get; }
    public Bindable<float>  ResizeFrameRate { get; }

    public TabsExample(ThemeRegistry themes)
    {
        var settings = new SettingsExample(themes);
        Scale           = settings.Scale;
        DarkMode        = settings.DarkMode;
        FontFamily      = settings.FontFamily;
        Preset          = settings.Preset;
        ResizeFrameRate = settings.ResizeFrameRate;

        _pages =
        [
            ("Counter",  new Scroll(new CounterExample())),
            ("Controls", new Scroll(new ControlsExample())),
            ("Inputs",   new Scroll(new InputsExample())),
            ("Layout",   new Scroll(new LayoutExample())),
            ("Adaptive", new Scroll(new AdaptiveExample())),
            ("Data",     new Scroll(new DataExample())),
            ("Graphics", new Scroll(new GraphicsExample())),
            ("Overlays", new Scroll(new OverlaysExample())),
            ("System",   new Scroll(new SystemExample())),
            ("Settings", new Scroll(settings)),
        ];

        AddChild(new Adaptive(size => size == WindowClass.Compact ? BuildPhone() : BuildTabs()));
    }

    private Widget BuildPhone()
    {
        var navigation = new PhoneNavigation("ApexUI", _pages);
        if (_openPage != PageList) navigation.Open(_openPage);
        navigation.PageChanged += page => _openPage = page;
        return navigation;
    }

    private Widget BuildTabs()
    {
        var tabs = new Tabs(TabPosition.Top);
        foreach (var (title, content) in _pages) tabs.AddTab(title, content);
        if (_openPage != PageList) tabs.SelectedIndex = _openPage;
        tabs.SelectionChanged += page => _openPage = page;
        return tabs;
    }
}
