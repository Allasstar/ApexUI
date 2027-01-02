namespace ApexUI.Gallery.Examples;

/// Two columns of equal width, one above the other on a phone.
public class SideBySide : Widget
{
    public SideBySide(Widget first, Widget second)
        => AddChild(new Adaptive(size => size == WindowClass.Compact
            ? new Column(first, new Separator(), second).WithSpacing(16f)
            : new Grid().WithColumns(2).WithSpacing(24f, 8f).Add(first, 0, 0).Add(second, 1, 0)));
}
