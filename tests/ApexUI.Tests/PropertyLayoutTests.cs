namespace ApexUI.Tests;

public class PropertyLayoutTests
{
    [Fact]
    public void PropertyRow_splits_width_at_theme_ratio()
    {
        var control = new TextInput();
        var row = new PropertyRow("Position", control);
        row.Measure(new Size(208, float.PositiveInfinity));
        row.Arrange(new Rect(0, 0, 208, row.DesiredSize.Height));

        // 208 - 8 (SpacingSm) = 200 usable -> 38% = 76, 62% = 124
        Assert.Equal(76f, row.Label.LayoutBounds.Width, 1);
        Assert.Equal(124f, control.LayoutBounds.Width, 1);
        Assert.Equal(84f, control.LayoutBounds.X, 1);
    }

    [Fact]
    public void PropertyRow_dragging_label_scrubs_number_field()
    {
        var field = new NumberField("", 10f).WithStep(1f);
        int completed = 0;
        field.EditCompleted += _ => completed++;
        var row = new PropertyRow("Opacity", field);
        var (_, platform) = TestPlatform.Show(new Column(row) { Width = 220f });
        platform.Render().Dispose();

        Rect lb = row.Label.LayoutBounds;
        platform.Press(lb.CenterX, lb.CenterY);
        platform.Move(lb.CenterX + 15f, lb.CenterY);
        platform.Release(lb.CenterX + 15f, lb.CenterY);

        Assert.Equal(25f, field.Value, 1);
        Assert.Equal(1, completed);
    }

    [Fact]
    public void PropertyRow_right_click_on_label_opens_control_reset_menu()
    {
        var field = new NumberField("", 25f);
        field.WithReset(() => field.Value == 10f, () => field.Value = 10f);
        var row = new PropertyRow("Radius", field);
        var (host, platform) = TestPlatform.Show(new Column(row) { Width = 220f });
        platform.Render().Dispose();

        Rect lb = row.Label.LayoutBounds;
        platform.Click(lb.CenterX, lb.CenterY, PointerButton.Right);
        Assert.Equal(1, host.OpenOverlayCount);
    }

    [Fact]
    public void PropertyStack_stacks_controls_vertically_without_overflow()
    {
        var x = new NumberField("X", 0f);
        var y = new NumberField("Y", 0f);
        var stack = new PropertyStack(x, y);
        var row = new PropertyRow("Position", stack);
        row.Measure(new Size(180, float.PositiveInfinity));
        row.Arrange(new Rect(0, 0, 180, row.DesiredSize.Height));

        Assert.True(y.LayoutBounds.Y > x.LayoutBounds.Y);
        Assert.True(stack.LayoutBounds.Right <= 180.5f);
        Assert.True(x.LayoutBounds.Right <= 180.5f);
        Assert.True(y.LayoutBounds.Right <= 180.5f);
    }

    [Fact]
    public void Label_with_ellipsis_clamps_to_available_width()
    {
        var label = new Label { Text = "Very long inspector property label name", Ellipsis = true, TextAlign = SKTextAlign.Right };
        label.Measure(new Size(60, float.PositiveInfinity));
        label.Arrange(new Rect(0, 0, 60, label.DesiredSize.Height));

        Assert.True(label.DesiredSize.Width <= 60.5f);
        var (_, platform) = TestPlatform.Show(new Column(label) { Width = 60f, HAlign = HAlign.Left });
        using var bmp = platform.Render();
        Assert.Equal(60f, label.LayoutBounds.Width, 1);
    }

    [Fact]
    public void SubSection_collapses_and_indents_content()
    {
        var content = new FixedBox(50, 80);
        var sub = new SubSection("Details", content);
        sub.Measure(new Size(200, float.PositiveInfinity));
        sub.Arrange(new Rect(0, 0, 200, sub.DesiredSize.Height));

        Assert.True(content.LayoutBounds.X > 0f);
        Assert.True(content.LayoutBounds.Right <= 200f);

        float expandedH = sub.DesiredSize.Height;
        sub.IsExpanded = false;
        sub.Measure(new Size(200, float.PositiveInfinity));
        Assert.False(content.IsVisible);
        Assert.True(sub.DesiredSize.Height < expandedH);
    }

    [Fact]
    public void SubSection_header_click_toggles()
    {
        var content = new FixedBox(50, 40);
        var sub = new SubSection("Details", content);
        var (_, platform) = TestPlatform.Show(new Column(sub) { Width = 200f });
        platform.Render().Dispose();

        Rect hb = sub.Header.LayoutBounds;
        platform.Click(hb.CenterX, hb.CenterY);
        Assert.False(sub.IsExpanded);

        platform.Click(hb.CenterX, hb.CenterY);
        Assert.True(sub.IsExpanded);
    }

    [Fact]
    public void IconTabRail_switches_tabs_and_tracks_dots()
    {
        var rail = new IconTabRail()
            .AddTab(new Icon("M4 4h16v16H4z", IconStyle.Stroke), "Scene")
            .AddTab(new Icon("M12 3l9 18H3z", IconStyle.Stroke), "Object")
            .AddTab(new Icon("M12 5a7 7 0 1 0 0 14a7 7 0 1 0 0-14z", IconStyle.Stroke), "Effects", hasDot: true);

        int reported = -1;
        rail.SelectionChanged += i => reported = i;

        var (_, platform) = TestPlatform.Show(new Row(rail) { Height = 200f });
        platform.Render().Dispose();

        Assert.Equal(0, rail.SelectedIndex);
        Assert.False(rail.HasDot(1));
        Assert.True(rail.HasDot(2));

        rail.SetDot(1, true);
        Assert.True(rail.HasDot(1));

        // Click second tab (y around 34 + 17 = 51)
        platform.Click(17f, 51f);
        Assert.Equal(1, rail.SelectedIndex);
        Assert.Equal(1, reported);
    }
}
