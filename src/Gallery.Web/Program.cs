using System.Reflection;
using System.Runtime.Versioning;
using ApexUI.Gallery.Examples;
using ApexUI.Web;

[assembly: SupportedOSPlatform("browser")]

var platform = await WebPlatform.CreateAsync("apexui-canvas", "ApexUI Gallery");

var host = new UiHost(platform);
RegisterBundledFonts(host.Fonts);
GalleryApp.Run(host);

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
