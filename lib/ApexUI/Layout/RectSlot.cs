namespace ApexUI.Layout;

public enum SizeMode
{
    /// Uses the explicit Width/Height on the slot (or the child's DesiredSize if NaN).
    Custom,
    /// Fills the parent along this axis, inset by Insets.
    Fill,
    /// Sizes to the child's natural DesiredSize along this axis.
    Wrap,
}

/// Normalized (0..1) point on a box, used for parent anchors and child pivots (origins).
public readonly record struct Anchor(float X, float Y)
{
    public static readonly Anchor TopLeft      = new(0f,   0f);
    public static readonly Anchor TopCenter    = new(0.5f, 0f);
    public static readonly Anchor TopRight     = new(1f,   0f);
    public static readonly Anchor MiddleLeft   = new(0f,   0.5f);
    public static readonly Anchor Center       = new(0.5f, 0.5f);
    public static readonly Anchor MiddleRight  = new(1f,   0.5f);
    public static readonly Anchor BottomLeft   = new(0f,   1f);
    public static readonly Anchor BottomCenter = new(0.5f, 1f);
    public static readonly Anchor BottomRight  = new(1f,   1f);
}

/// Anchored rect placement for a Canvas child: normalized parent Anchor, normalized child Pivot (origin),
/// offset Position (X, Y), per-axis sizing (Custom / Fill / Wrap), and Fill insets.
public readonly record struct RectSlot
{
    public Anchor    Anchor     { get; init; } = Anchor.TopLeft;
    public Anchor    Pivot      { get; init; } = Anchor.TopLeft;
    public float     X          { get; init; }
    public float     Y          { get; init; }
    public float     Width      { get; init; } = float.NaN;
    public float     Height     { get; init; } = float.NaN;
    public SizeMode  WidthMode  { get; init; } = SizeMode.Wrap;
    public SizeMode  HeightMode { get; init; } = SizeMode.Wrap;
    public Thickness Insets     { get; init; } = Thickness.Zero;

    public RectSlot() { }

    public RectSlot WithAnchor(Anchor anchor) => this with { Anchor = anchor };
    public RectSlot WithAnchor(float x, float y) => this with { Anchor = new Anchor(x, y) };

    public RectSlot WithPivot(Anchor pivot) => this with { Pivot = pivot };
    public RectSlot WithPivot(float x, float y) => this with { Pivot = new Anchor(x, y) };

    public RectSlot WithAnchorAndPivot(Anchor point) => this with { Anchor = point, Pivot = point };

    public RectSlot WithPosition(float x, float y) => this with { X = x, Y = y };

    public RectSlot WithSize(float width, float height) => this with
    {
        Width      = width,
        Height     = height,
        WidthMode  = SizeMode.Custom,
        HeightMode = SizeMode.Custom,
    };

    public RectSlot WithWidth(float width) => this with { Width = width, WidthMode = SizeMode.Custom };
    public RectSlot WithHeight(float height) => this with { Height = height, HeightMode = SizeMode.Custom };

    public RectSlot WithSizing(SizeMode mode) => this with { WidthMode = mode, HeightMode = mode };
    public RectSlot WithSizing(SizeMode widthMode, SizeMode heightMode) => this with { WidthMode = widthMode, HeightMode = heightMode };

    public RectSlot WithInsets(Thickness insets) => this with { Insets = insets };
    public RectSlot WithInsets(float all) => this with { Insets = new Thickness(all) };

    public RectSlot WithFill(Thickness? insets = null) => this with
    {
        WidthMode  = SizeMode.Fill,
        HeightMode = SizeMode.Fill,
        Insets     = insets ?? Insets,
    };

    public RectSlot WithFillWidth(float left = 0f, float right = 0f) => this with
    {
        WidthMode = SizeMode.Fill,
        Insets    = new Thickness(left, Insets.Top, right, Insets.Bottom),
    };

    public RectSlot WithFillHeight(float top = 0f, float bottom = 0f) => this with
    {
        HeightMode = SizeMode.Fill,
        Insets     = new Thickness(Insets.Left, top, Insets.Right, bottom),
    };
}
