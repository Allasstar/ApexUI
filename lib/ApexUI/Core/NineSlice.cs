namespace ApexUI.Core;

public enum NineSliceFill { Stretch, Tile }

/// 9-slice border insets in source image pixels. Corners keep their size (scaled by Scale),
/// edges stretch or tile along one axis, and the center stretches or tiles along both.
public readonly record struct NineSlice(
    float Left,
    float Top,
    float Right,
    float Bottom,
    NineSliceFill Fill = NineSliceFill.Stretch,
    float Scale = 1f)
{
    public NineSlice(float all, NineSliceFill fill = NineSliceFill.Stretch, float scale = 1f)
        : this(all, all, all, all, fill, scale) { }

    public NineSlice(float horizontal, float vertical, NineSliceFill fill = NineSliceFill.Stretch, float scale = 1f)
        : this(horizontal, vertical, horizontal, vertical, fill, scale) { }

    public bool IsEmpty => Left <= 0f && Top <= 0f && Right <= 0f && Bottom <= 0f;

    internal float EffectiveScale => float.IsFinite(Scale) && Scale > 0f ? Scale : 1f;
}
