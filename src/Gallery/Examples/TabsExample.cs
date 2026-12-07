namespace ApexUI.Gallery.Examples;

public class TabsExample : Widget
{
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

        var tabs = new Tabs(TabPosition.Top)
            .AddTab("Counter",  new Scroll(new CounterExample()))
            .AddTab("Controls", new Scroll(new ControlsExample()))
            .AddTab("Inputs",   new Scroll(new InputsExample()))
            .AddTab("Layout",   new Scroll(new LayoutExample()))
            .AddTab("Data",     new Scroll(new DataExample()))
            .AddTab("Graphics", new Scroll(new GraphicsExample()))
            .AddTab("Overlays", new Scroll(new OverlaysExample()))
            .AddTab("System",   new Scroll(new SystemExample()))
            .AddTab("Settings", new Scroll(settings));

        AddChild(tabs);
    }
}
