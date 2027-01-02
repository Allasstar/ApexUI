namespace ApexUI.Core;

public enum PlatformKind { Windows, MacOS, Linux, Web, Android, iOS }

/// What the app is running on, for features that differ per system:
///
///   if (AppPlatform.IsMobile) ...
///   switch (AppPlatform.Kind) { case PlatformKind.Android: ... }
///
/// For layout, use UiHost.WindowClass (or the Adaptive widget) instead: a desktop window can be as narrow as a
/// phone, and a browser can run on either.
public static class AppPlatform
{
    public static PlatformKind Kind { get; } = Detect();

    public static bool IsWindows => Kind == PlatformKind.Windows;
    public static bool IsMacOS   => Kind == PlatformKind.MacOS;
    public static bool IsLinux   => Kind == PlatformKind.Linux;
    public static bool IsWeb     => Kind == PlatformKind.Web;
    public static bool IsAndroid => Kind == PlatformKind.Android;
    public static bool IsIOS     => Kind == PlatformKind.iOS;

    public static bool IsDesktop => Kind is PlatformKind.Windows or PlatformKind.MacOS or PlatformKind.Linux;
    /// Android and iOS apps. False in a browser, also on a phone: see UiHost.PrefersTouch.
    public static bool IsMobile  => Kind is PlatformKind.Android or PlatformKind.iOS;

    private static PlatformKind Detect()
    {
        if (OperatingSystem.IsBrowser())     return PlatformKind.Web;
        if (OperatingSystem.IsAndroid())     return PlatformKind.Android;
        // IsIOS is also true on Mac Catalyst.
        if (OperatingSystem.IsMacCatalyst()) return PlatformKind.MacOS;
        if (OperatingSystem.IsIOS())         return PlatformKind.iOS;
        if (OperatingSystem.IsMacOS())       return PlatformKind.MacOS;
        return OperatingSystem.IsWindows() ? PlatformKind.Windows : PlatformKind.Linux;
    }
}
