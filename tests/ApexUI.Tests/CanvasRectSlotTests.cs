namespace ApexUI.Tests;

public class CanvasRectSlotTests
{
    [Fact]
    public void Anchor_and_pivot_position_child_relative_to_parent()
    {
        var center = new FixedBox(40, 20);
        var bottomRight = new FixedBox(30, 10);
        var canvas = new Canvas()
            .Add(center, new RectSlot().WithAnchorAndPivot(Anchor.Center).WithPosition(5, -3))
            .Add(bottomRight, new RectSlot().WithAnchorAndPivot(Anchor.BottomRight).WithPosition(-8, -6));

        canvas.Measure(new Size(200, 100));
        canvas.Arrange(new Rect(10, 20, 200, 100));

        // Center: (10 + 100 + 5 - 20, 20 + 50 - 3 - 10) = (95, 57)
        Assert.Equal(new Rect(95, 57, 40, 20), center.LayoutBounds);
        // BottomRight: (10 + 200 - 8 - 30, 20 + 100 - 6 - 10) = (172, 104)
        Assert.Equal(new Rect(172, 104, 30, 10), bottomRight.LayoutBounds);
    }

    [Fact]
    public void Fill_mode_stretches_each_axis_independently_with_insets()
    {
        var header = new FixedBox(20, 32);
        var sidebar = new FixedBox(48, 20);
        var overlay = new FixedBox(10, 10);

        var canvas = new Canvas()
            .Add(header, new RectSlot().WithFillWidth(left: 10, right: 14).WithHeight(32).WithAnchor(Anchor.TopLeft).WithPosition(0, 6))
            .Add(sidebar, new RectSlot().WithWidth(48).WithFillHeight(top: 40, bottom: 10).WithAnchorAndPivot(Anchor.MiddleRight).WithPosition(-4, 0))
            .Add(overlay, new RectSlot().WithFill(new Thickness(12, 8, 16, 4)));

        canvas.Measure(new Size(300, 200));
        canvas.Arrange(new Rect(0, 0, 300, 200));

        Assert.Equal(new Rect(10, 6, 276, 32), header.LayoutBounds);
        Assert.Equal(new Rect(248, 40, 48, 150), sidebar.LayoutBounds);
        Assert.Equal(new Rect(12, 8, 272, 188), overlay.LayoutBounds);
    }

    [Fact]
    public void Wrap_and_custom_can_be_combined_per_axis()
    {
        var child = new FixedBox(60, 25);
        var canvas = new Canvas()
            .Add(child, new RectSlot()
                .WithWidth(120)
                .WithSizing(SizeMode.Custom, SizeMode.Wrap)
                .WithAnchorAndPivot(Anchor.TopCenter)
                .WithPosition(0, 10));

        canvas.Measure(new Size(200, 100));
        canvas.Arrange(new Rect(0, 0, 200, 100));

        // Width is Custom (120), Height is Wrap (25), centered horizontally at y=10.
        Assert.Equal(new Rect(40, 10, 120, 25), child.LayoutBounds);
    }

    [Fact]
    public void SetSlot_and_Move_update_child_placement_and_invalidate_layout()
    {
        var child = new FixedBox(20, 20);
        var canvas = new Canvas()
            .Add(child, new RectSlot().WithAnchorAndPivot(Anchor.Center));

        canvas.Measure(new Size(100, 100));
        canvas.Arrange(new Rect(0, 0, 100, 100));
        Assert.Equal(new Rect(40, 40, 20, 20), child.LayoutBounds);

        canvas.Move(child, 10, -5);
        canvas.Measure(new Size(100, 100));
        canvas.Arrange(new Rect(0, 0, 100, 100));
        Assert.Equal(new Rect(50, 35, 20, 20), child.LayoutBounds);

        canvas.SetSlot(child, new RectSlot().WithFill(new Thickness(5)));
        canvas.Measure(new Size(100, 100));
        canvas.Arrange(new Rect(0, 0, 100, 100));
        Assert.Equal(new Rect(5, 5, 90, 90), child.LayoutBounds);
    }
}
