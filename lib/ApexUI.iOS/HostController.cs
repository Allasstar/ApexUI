namespace ApexUI.iOS;

internal sealed class HostController(HostView view) : UIViewController
{
    private UIStatusBarStyle _statusBar = UIStatusBarStyle.Default;

    public override void LoadView() => View = view;

    public override UIStatusBarStyle PreferredStatusBarStyle() => _statusBar;

    public void SetStatusBar(UIStatusBarStyle style)
    {
        if (_statusBar == style) return;
        _statusBar = style;
        SetNeedsStatusBarAppearanceUpdate();
    }
}
