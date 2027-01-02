using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using Android.Views;
using Android.Window;
using AndroidColor = Android.Graphics.Color;

namespace ApexUI.Android;

/// The one activity of an ApexUI app. Create the UiHost in Launch:
///
///   [Activity(MainLauncher = true, Exported = true, Theme = "@android:style/Theme.Material.Light.NoActionBar",
///             ConfigurationChanges = ApexActivity.HandledChanges, WindowSoftInputMode = SoftInput.AdjustResize)]
///   public class MainActivity : ApexActivity
///   {
///       protected override void Launch(AndroidPlatform platform) => new UiHost(platform).Run(new MyRoot());
///   }
public abstract class ApexActivity : Activity
{
    /// Changes the running app adapts to. Without them Android would recreate the activity, and with it the whole
    /// widget tree, on every rotation.
    public const ConfigChanges HandledChanges =
        ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.SmallestScreenSize | ConfigChanges.ScreenLayout
        | ConfigChanges.Density | ConfigChanges.UiMode | ConfigChanges.Keyboard | ConfigChanges.KeyboardHidden
        | ConfigChanges.Navigation | ConfigChanges.FontScale | ConfigChanges.LayoutDirection | ConfigChanges.Locale;

    private AndroidPlatform? _platform;

    /// Creates the UiHost and calls Run, which returns at once.
    protected abstract void Launch(AndroidPlatform platform);

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        DrawBehindSystemBars();

        _platform = new AndroidPlatform(this);
        SetContentView(_platform.View);
        Launch(_platform);
        _platform.View.RequestFocus();

        if (OperatingSystem.IsAndroidVersionAtLeast(33))
            OnBackInvokedDispatcher.RegisterOnBackInvokedCallback(IOnBackInvokedDispatcher.PriorityDefault, new BackCallback(GoBack));
    }

    protected override void OnDestroy()
    {
        _platform?.Close();
        _platform = null;
        base.OnDestroy();
    }

    protected override void OnActivityResult(int requestCode, Result resultCode, Intent? data)
    {
        base.OnActivityResult(requestCode, resultCode, data);
        _platform?.OnActivityResult(requestCode, resultCode, data);
    }

    // Called before Android 13, and after it while the app has not opted in to OnBackInvokedCallback.
#pragma warning disable CA1422, CS0672, CS0618
    public override void OnBackPressed() => GoBack();
#pragma warning restore CA1422, CS0672, CS0618

    // The app stays in memory, as it does after Home.
    private void GoBack()
    {
        if (_platform is null || !_platform.Back()) MoveTaskToBack(true);
    }

    private void DrawBehindSystemBars()
    {
        if (Window is not { } window) return;
        if (OperatingSystem.IsAndroidVersionAtLeast(28) && window.Attributes is { } attributes)
        {
            attributes.LayoutInDisplayCutoutMode = LayoutInDisplayCutoutMode.ShortEdges;
            window.Attributes = attributes;
        }

        // From Android 15 on, every app draws behind the bars and these calls do nothing.
        if (OperatingSystem.IsAndroidVersionAtLeast(35)) return;
#pragma warning disable CA1422, CS0618
        window.SetStatusBarColor(AndroidColor.Transparent);
        window.SetNavigationBarColor(AndroidColor.Transparent);
        if (OperatingSystem.IsAndroidVersionAtLeast(30)) window.SetDecorFitsSystemWindows(false);
#pragma warning restore CA1422, CS0618
    }

    [System.Runtime.Versioning.SupportedOSPlatform("android33.0")]
    private sealed class BackCallback(Action back) : Java.Lang.Object, IOnBackInvokedCallback
    {
        public void OnBackInvoked() => back();
    }
}
