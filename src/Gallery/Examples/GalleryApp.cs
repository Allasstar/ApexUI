namespace ApexUI.Gallery.Examples;

/// The Gallery without its platform: the desktop, web, Android and iOS projects only create a UiHost and call Run.
public static class GalleryApp
{
    public static void Run(UiHost host)
    {
        // Registered before the Settings tab lists the theme names.
        SolAndLunaTheme.Register(host.Themes);

        var example = new TabsExample(host.Themes);
        host.BindFontFamily(example.FontFamily)
            .BindUiScale(example.Scale)
            .BindResizeFrameRate(example.ResizeFrameRate)
            .BindTheme(example.Preset)
            .BindDarkMode(example.DarkMode)
            .Run(example);
    }
}
