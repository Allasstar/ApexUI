using Android.App;
using Android.Views;
using ApexUI.Android;
using ApexUI.Gallery.Examples;

namespace ApexUI.Gallery;

[Activity(
    Label = "ApexUI",
    MainLauncher = true,
    Exported = true,
    Icon = "@mipmap/appicon",
    Theme = "@android:style/Theme.Material.Light.NoActionBar",
    ConfigurationChanges = HandledChanges,
    WindowSoftInputMode = SoftInput.AdjustResize)]
public class MainActivity : ApexActivity
{
    protected override void Launch(AndroidPlatform platform) => GalleryApp.Run(new UiHost(platform));
}
