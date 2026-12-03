namespace ApexUI.Layout;

/// Children positioned at explicit X/Y coordinates or via anchored RectSlot rules
/// (parent anchor, child pivot/origin, and per-axis Custom / Fill / Wrap sizing).
public class Canvas : Widget
{
    private sealed class Placement(RectSlot slot)
    {
        public RectSlot Slot = slot;
    }

    /// Add a child at (x, y); child sizes itself naturally.
    public Canvas Add(Widget child, float x, float y)
        => Add(child, new RectSlot { X = x, Y = y, WidthMode = SizeMode.Wrap, HeightMode = SizeMode.Wrap });

    /// Add a child at (x, y) with an explicit size.
    public Canvas Add(Widget child, float x, float y, float width, float height)
        => Add(child, new RectSlot
        {
            X = x,
            Y = y,
            Width = width,
            Height = height,
            WidthMode = float.IsNaN(width) ? SizeMode.Wrap : SizeMode.Custom,
            HeightMode = float.IsNaN(height) ? SizeMode.Wrap : SizeMode.Custom,
        });

    /// Add a child with full anchored rect placement (anchor, pivot, offset, per-axis sizing and insets).
    public Canvas Add(Widget child, RectSlot slot)
    {
        AddChild(child);
        SetParentData(child, new Placement(slot));
        return this;
    }

    /// Move an already-added child to a new offset position, keeping its anchor, pivot and sizing.
    public Canvas Move(Widget child, float x, float y)
    {
        if (child.Parent == this && GetParentData(child) is Placement p)
        {
            p.Slot = p.Slot with { X = x, Y = y };
            InvalidateLayout();
        }
        return this;
    }

    /// Update the full RectSlot of an already-added child.
    public Canvas SetSlot(Widget child, RectSlot slot)
    {
        if (child.Parent == this && GetParentData(child) is Placement p)
        {
            p.Slot = slot;
            InvalidateLayout();
        }
        return this;
    }

    /// Remove a child from the canvas.
    public new Canvas RemoveChild(Widget child)
    {
        base.RemoveChild(child);
        return this;
    }

    protected override Size MeasureCore(Size available)
    {
        float maxX = 0f, maxY = 0f;
        foreach (var child in Children)
        {
            if (!child.IsVisible || GetParentData(child) is not Placement p) continue;
            RectSlot s = p.Slot;

            float availW = s.WidthMode switch
            {
                SizeMode.Custom when !float.IsNaN(s.Width) => MathF.Max(0f, s.Width),
                SizeMode.Fill when float.IsFinite(available.Width) => MathF.Max(0f, available.Width - s.Insets.Horizontal),
                _ => float.PositiveInfinity,
            };
            float availH = s.HeightMode switch
            {
                SizeMode.Custom when !float.IsNaN(s.Height) => MathF.Max(0f, s.Height),
                SizeMode.Fill when float.IsFinite(available.Height) => MathF.Max(0f, available.Height - s.Insets.Vertical),
                _ => float.PositiveInfinity,
            };

            child.Measure(new Size(availW, availH));

            float w = s.WidthMode switch
            {
                SizeMode.Custom when !float.IsNaN(s.Width) => MathF.Max(0f, s.Width),
                SizeMode.Fill => child.DesiredSize.Width + s.Insets.Horizontal,
                _ => child.DesiredSize.Width,
            };
            float h = s.HeightMode switch
            {
                SizeMode.Custom when !float.IsNaN(s.Height) => MathF.Max(0f, s.Height),
                SizeMode.Fill => child.DesiredSize.Height + s.Insets.Vertical,
                _ => child.DesiredSize.Height,
            };

            float extentX = s.WidthMode == SizeMode.Fill
                ? w
                : s.Anchor.X == 0f && s.Pivot.X == 0f ? s.X + w : MathF.Max(w, s.X + w * (1f - s.Pivot.X));
            float extentY = s.HeightMode == SizeMode.Fill
                ? h
                : s.Anchor.Y == 0f && s.Pivot.Y == 0f ? s.Y + h : MathF.Max(h, s.Y + h * (1f - s.Pivot.Y));

            maxX = MathF.Max(maxX, extentX);
            maxY = MathF.Max(maxY, extentY);
        }
        return new Size(maxX, maxY);
    }

    protected override void ArrangeCore(Rect finalRect)
    {
        foreach (var child in Children)
        {
            if (!child.IsVisible || GetParentData(child) is not Placement p) continue;
            RectSlot s = p.Slot;

            float w = s.WidthMode switch
            {
                SizeMode.Fill => MathF.Max(0f, finalRect.Width - s.Insets.Horizontal),
                SizeMode.Custom when !float.IsNaN(s.Width) => MathF.Max(0f, s.Width),
                _ => child.DesiredSize.Width,
            };
            float h = s.HeightMode switch
            {
                SizeMode.Fill => MathF.Max(0f, finalRect.Height - s.Insets.Vertical),
                SizeMode.Custom when !float.IsNaN(s.Height) => MathF.Max(0f, s.Height),
                _ => child.DesiredSize.Height,
            };

            float x = s.WidthMode == SizeMode.Fill
                ? finalRect.X + s.Insets.Left
                : finalRect.X + finalRect.Width * s.Anchor.X + s.X - w * s.Pivot.X;
            float y = s.HeightMode == SizeMode.Fill
                ? finalRect.Y + s.Insets.Top
                : finalRect.Y + finalRect.Height * s.Anchor.Y + s.Y - h * s.Pivot.Y;

            child.Arrange(new Rect(x, y, w, h));
        }
    }
}
