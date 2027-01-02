namespace ApexUI.Layout;

/// Content that differs by window width. build runs for the current WindowClass, and again each time it changes:
///
///   new Adaptive(size => size == WindowClass.Compact ? BuildPhone() : BuildDesktop())
///
/// Keep state in Bindables, or reuse the same widgets in every variant: a widget built by one variant and used in
/// the next one is moved there with its state. Before it is shown, the content is built for WindowClass.Expanded.
public sealed class Adaptive : Widget
{
    private readonly Func<WindowClass, Widget> _build;
    private readonly Action<WindowClass> _rebuild;
    private WindowClass? _built;

    public Adaptive(Func<WindowClass, Widget> build)
    {
        _build   = build;
        _rebuild = Rebuild;
    }

    public Widget? Content => Children.Count > 0 ? Children[0] : null;

    protected override void OnAttached(UiHost host)
    {
        host.WindowClassChanged += _rebuild;
        Rebuild(host.WindowClass);
    }

    protected override void OnDetached() => Host!.WindowClassChanged -= _rebuild;

    protected override Size MeasureCore(Size available)
    {
        if (_built is null) Rebuild(WindowClass.Expanded);
        return base.MeasureCore(available);
    }

    private void Rebuild(WindowClass windowClass)
    {
        if (_built == windowClass) return;
        _built = windowClass;
        if (Host is { } host) host.MoveWidgets(Replace);
        else Replace();

        void Replace()
        {
            // Built while the old content is still here, so the new one can take widgets over from it.
            var next = _build(windowClass);
            var old  = Content;
            if (ReferenceEquals(next, old)) return;
            AddChild(next);
            if (old is not null && old.Parent == this) RemoveChild(old);
        }
    }
}
