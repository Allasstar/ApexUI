namespace ApexUI.Tests;

public class ImageTests
{
    [Fact]
    public void SetBitmap_replaces_the_image_and_its_natural_size()
    {
        using var small = new SKBitmap(4, 4);
        using var wide = new SKBitmap(8, 2);
        var image = Image.FromBitmap(small);
        image.Measure(new Size(100, 100));
        Assert.Equal(new Size(4, 4), image.DesiredSize);

        image.SetBitmap(wide);
        image.Measure(new Size(100, 100));

        Assert.Equal(new Size(8, 2), image.DesiredSize);
    }

    [Fact]
    public void Without_smoothing_a_scaled_image_keeps_sharp_pixels()
    {
        using var source = new SKBitmap(2, 1);
        source.SetPixel(0, 0, SKColors.Black);
        source.SetPixel(1, 0, SKColors.White);

        using SKBitmap sharp = TestCanvas.Render(Image.FromBitmap(source).WithStretch(ImageStretch.Fill).WithSmoothing(false), 20, 10);
        using SKBitmap smooth = TestCanvas.Render(Image.FromBitmap(source).WithStretch(ImageStretch.Fill), 20, 10);

        Assert.Equal(SKColors.Black, sharp.GetPixel(9, 5));
        Assert.Equal(SKColors.White, sharp.GetPixel(10, 5));
        SKColor blended = smooth.GetPixel(9, 5);
        Assert.True(blended.Red is > 0 and < 255, $"expected a blend, got {blended}");
    }

    [Fact]
    public void NineSlice_stretch_preserves_corners_and_stretches_center()
    {
        // 12x12 image: 4px red corners, 4px blue edges, 4px green center.
        using var bmp = CreateNineSliceBitmap(12, 4);
        var image = Image.FromBitmap(bmp)
            .WithSmoothing(false)
            .WithNineSlice(4f);

        using SKBitmap rendered = TestCanvas.Render(image, 40, 24);

        // Corners stay 4x4 red.
        Assert.Equal(SKColors.Red, rendered.GetPixel(1, 1));
        Assert.Equal(SKColors.Red, rendered.GetPixel(38, 1));
        Assert.Equal(SKColors.Red, rendered.GetPixel(1, 22));
        Assert.Equal(SKColors.Red, rendered.GetPixel(38, 22));
        // Edges stretch blue.
        Assert.Equal(SKColors.Blue, rendered.GetPixel(20, 1));
        Assert.Equal(SKColors.Blue, rendered.GetPixel(1, 12));
        // Center stretches green.
        Assert.Equal(SKColors.Green, rendered.GetPixel(20, 12));
    }

    [Fact]
    public void NineSlice_tile_repeats_center_pattern()
    {
        // 12x12 image with a 4x4 center split vertically: left half green, right half yellow.
        using var bmp = CreateNineSliceBitmap(12, 4);
        for (int y = 4; y < 8; y++)
        {
            bmp.SetPixel(6, y, SKColors.Yellow);
            bmp.SetPixel(7, y, SKColors.Yellow);
        }

        var image = Image.FromBitmap(bmp)
            .WithSmoothing(false)
            .WithNineSlice(4f, NineSliceFill.Tile);

        using SKBitmap rendered = TestCanvas.Render(image, 24, 16);

        // Center starts at x=4, tile width is 4: [4..5]=green, [6..7]=yellow, [8..9]=green, [10..11]=yellow.
        Assert.Equal(SKColors.Green, rendered.GetPixel(4, 6));
        Assert.Equal(SKColors.Yellow, rendered.GetPixel(6, 6));
        Assert.Equal(SKColors.Green, rendered.GetPixel(8, 6));
        Assert.Equal(SKColors.Yellow, rendered.GetPixel(10, 6));
    }

    [Fact]
    public void NineSlice_scales_corners_down_when_destination_is_smaller_than_slices()
    {
        using var bmp = CreateNineSliceBitmap(12, 4);
        var image = Image.FromBitmap(bmp)
            .WithSmoothing(false)
            .WithNineSlice(4f);

        // 6x6 destination < 4+4: corners shrink to 3x3 each, no center visible.
        using SKBitmap rendered = TestCanvas.Render(image, 6, 6);

        Assert.Equal(SKColors.Red, rendered.GetPixel(0, 0));
        Assert.Equal(SKColors.Red, rendered.GetPixel(5, 5));
        Assert.Equal(SKColors.Red, rendered.GetPixel(2, 2));
    }

    private static SKBitmap CreateNineSliceBitmap(int size, int inset)
    {
        var bmp = new SKBitmap(size, size);
        for (int y = 0; y < size; y++)
        {
            bool edgeY = y < inset || y >= size - inset;
            for (int x = 0; x < size; x++)
            {
                bool edgeX = x < inset || x >= size - inset;
                SKColor color = edgeX && edgeY ? SKColors.Red
                    : edgeX || edgeY ? SKColors.Blue
                    : SKColors.Green;
                bmp.SetPixel(x, y, color);
            }
        }
        return bmp;
    }
}
