namespace ApexUI.Gallery.Examples;

/// Demonstrates SplitPanel and Section: a three-pane layout whose side panes keep their width
/// while the middle one grows, and collapsible sections in a scrolling inspector.
public class PanelsExample : Widget
{
    public PanelsExample()
    {
        var info = new Label { Text = "Drag a divider; double-click it to collapse or restore the pane.", Role = TextRole.Small };

        var left = Pane("Left pane: 200 wide, fixed, 120 to 400.");
        var center = Pane("Center pane: takes what the side panes leave, at least 160.");

        var rail = new IconTabRail()
            .AddTab(new Icon("M4 4h16v16H4z", IconStyle.Stroke), "Transform")
            .AddTab(new Icon("M12 3l9 18H3z", IconStyle.Stroke), "Appearance", hasDot: true)
            .AddTab(new Icon("M12 5a7 7 0 1 0 0 14a7 7 0 1 0 0-14z", IconStyle.Stroke), "Advanced");

        var transformBody = new Column(
            new PropertyRow("Position", new PropertyStack(
                new NumberField("X", 120f).WithUnits("px"),
                new NumberField("Y", 80f).WithUnits("px"))),
            new PropertyRow("Rotation", new NumberField("", 0f).WithUnits("°")),
            new SubSection("Limits", new Column(
                new PropertyRow("Lock aspect", new Checkbox()),
                new PropertyRow("Scale", new PropertyStack(
                    new NumberField("X", 1f).WithStep(0.1f),
                    new NumberField("Y", 1f).WithStep(0.1f)))) { Spacing = 6f })
        ) { Spacing = 6f, Padding = new Thickness(10f) };

        var transformPage = new Scroll(new Column(
            new Section("Transform", transformBody),
            new Section("Size", Fields("Width", "Height"))));
        var appearancePage = new Scroll(new Column(
            new Section("Appearance", Fields("Fill", "Stroke", "Opacity")))) { IsVisible = false };
        var advancedPage = new Scroll(new Column(
            new Section("Advanced", Fields("Blend", "Mask")))) { IsVisible = false };

        Widget[] pages = [transformPage, appearancePage, advancedPage];
        rail.SelectionChanged += i =>
        {
            for (int p = 0; p < pages.Length; p++) pages[p].IsVisible = p == i;
        };

        var stack = new Stack(transformPage, appearancePage, advancedPage) { Grow = 1f };
        var inspector = new Row(rail, stack);

        var right = new SplitPanel(center, inspector)
            .WithFixedSide(SplitSide.Second)
            .WithSplitRange(220, 420)
            .WithSplitSize(280)
            .WithMinOtherSize(160);

        var split = new SplitPanel(left, right)
            .WithSplitRange(120, 400)
            .WithSplitSize(200)
            .WithMinOtherSize(320);
        split.Grow = 1f;
        split.SplitSizeChanged += s => info.Text = $"Left pane: {s:0} wide";
        split.CollapsedChanged += c => info.Text = c ? "Left pane collapsed" : "Left pane restored";

        AddChild(new Column(
            new Label { Text = "Split panels and sections", Bold = true, Role = TextRole.Heading },
            info,
            new Row(split) { Height = 420f, BackgroundSource = t => t.Surface, CornerRadius = 8f }
        ) { Spacing = 12f, Padding = new Thickness(24f) });
    }

    private static Widget Pane(string text) => new Label
    {
        Text     = text,
        WordWrap = true,
        Padding  = new Thickness(12f),
        VAlign   = VAlign.Top,
    };

    private static Widget Fields(params string[] names)
    {
        var column = new Column { Spacing = 6f, Padding = new Thickness(10f) };
        foreach (var name in names)
            column.Add(new PropertyRow(name, new TextInput()));
        return column;
    }
}
