namespace ApexUI.iOS;

/// The one window of an ApexUI app. Create the UiHost in Launch:
///
///   [Register("SceneDelegate")]
///   public class SceneDelegate : ApexSceneDelegate
///   {
///       protected override void Launch(IosPlatform platform) => new UiHost(platform).Run(new MyRoot());
///   }
///
/// Name the class in Info.plist, under UIApplicationSceneManifest; src/Gallery.iOS shows a complete app.
public abstract class ApexSceneDelegate : UIResponder, IUIWindowSceneDelegate
{
    private IosPlatform? _platform;

    [Export("window")]
    public UIWindow? Window { get; set; }

    /// Creates the UiHost and calls Run, which returns at once.
    protected abstract void Launch(IosPlatform platform);

    [Export("scene:willConnectToSession:options:")]
    public void WillConnect(UIScene scene, UISceneSession session, UISceneConnectionOptions connectionOptions)
    {
        if (scene is not UIWindowScene windowScene) return;
        _platform = new IosPlatform();
        Window    = new UIWindow(windowScene) { RootViewController = _platform.Controller };
        Window.MakeKeyAndVisible();
        Launch(_platform);
    }

    // iOS drops what an app drew while it was in the background.
    [Export("sceneWillEnterForeground:")]
    public void WillEnterForeground(UIScene scene) => _platform?.RequestFrame();

    [Export("sceneDidDisconnect:")]
    public void DidDisconnect(UIScene scene)
    {
        _platform?.Close();
        _platform = null;
    }
}
