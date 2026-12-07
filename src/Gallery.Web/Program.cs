using System.Reflection;
using System.Runtime.Versioning;
using ApexUI.Gallery.Examples;
using ApexUI.Web;

[assembly: SupportedOSPlatform("browser")]

var platform = await WebPlatform.CreateAsync("apexui-canvas", "ApexUI Gallery");
platform.SetMinimumSize(640, 480);

var host = new UiHost(platform);
RegisterBundledFonts(host.Fonts);
SolAndLunaTheme.Register(host.Themes);

var example = new TabsExample(host.Themes);
host.BindFontFamily(example.FontFamily)
    .BindUiScale(example.Scale)
    .BindResizeFrameRate(example.ResizeFrameRate)
    .BindTheme(example.Preset)
    .BindDarkMode(example.DarkMode)
    .Run(example);

await Task.Delay(Timeout.Infinite);

static void RegisterBundledFonts(FontCache fonts)
{
    var assembly = Assembly.GetExecutingAssembly();

    using (var regular = assembly.GetManifestResourceStream("Inter-Regular.ttf"))
    {
        if (regular is not null)
            fonts.RegisterDefault(regular, bold: false);
    }

    using (var bold = assembly.GetManifestResourceStream("Inter-Bold.ttf"))
    {
        if (bold is not null)
            fonts.RegisterDefault(bold, bold: true);
    }
}
