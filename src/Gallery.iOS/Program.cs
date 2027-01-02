using ApexUI.Gallery.Examples;
using ApexUI.iOS;
using Foundation;
using UIKit;

UIApplication.Main(args, null, typeof(ApexUI.Gallery.AppDelegate));

namespace ApexUI.Gallery
{
    [Register("AppDelegate")]
    public class AppDelegate : UIApplicationDelegate;

    /// Named in Info.plist.
    [Register("SceneDelegate")]
    public class SceneDelegate : ApexSceneDelegate
    {
        protected override void Launch(IosPlatform platform) => GalleryApp.Run(new UiHost(platform));
    }
}
