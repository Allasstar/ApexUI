namespace ApexUI.Core;

/// Width of the window in logical units, in the steps a layout usually changes at.
public enum WindowClass
{
    /// Under 600: a phone held upright, or a narrow window.
    Compact,
    /// 600 to 839: a small tablet, a phone held sideways, or half a desktop screen.
    Medium,
    /// 840 and wider.
    Expanded,
}

public static class WindowClasses
{
    public const float MediumMinWidth   = 600f;
    public const float ExpandedMinWidth = 840f;

    public static WindowClass FromWidth(float width) =>
        width < MediumMinWidth ? WindowClass.Compact : width < ExpandedMinWidth ? WindowClass.Medium : WindowClass.Expanded;

    /// Picks a value per class: windowClass.Select(compact: 1, medium: 2, expanded: 4).
    public static T Select<T>(this WindowClass windowClass, T compact, T medium, T expanded) => windowClass switch
    {
        WindowClass.Compact => compact,
        WindowClass.Medium  => medium,
        _                   => expanded,
    };
}
