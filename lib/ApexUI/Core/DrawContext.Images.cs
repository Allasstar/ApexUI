namespace ApexUI.Core;

public sealed partial class DrawContext
{
    // ── Raster images ─────────────────────────────────────────────────────────

    public void DrawImage(SKImage image, Rect dest)
    {
        var src = new SKRect(0, 0, image.Width, image.Height);
        Canvas.DrawImage(image, src, dest.ToSKRect(), SKSamplingOptions.Default);
    }

    public void DrawImage(SKImage image, SKRect src, Rect dest)
        => Canvas.DrawImage(image, src, dest.ToSKRect(), SKSamplingOptions.Default);

    /// Linear filtering: smooth when an image is scaled.
    public static readonly SKSamplingOptions LinearSampling = new(SKFilterMode.Linear, SKMipmapMode.None);

    /// Linear filtering with mipmaps: smooth and alias-free when downscaling large images.
    public static readonly SKSamplingOptions LinearMipmapSampling = new(SKFilterMode.Linear, SKMipmapMode.Linear);

    /// Nearest neighbour: each source pixel stays a sharp rectangle when scaled.
    public static readonly SKSamplingOptions NearestSampling = new(SKFilterMode.Nearest, SKMipmapMode.None);

    public void DrawImage(SKImage image, Rect dest, SKSamplingOptions sampling)
    {
        var src = new SKRect(0, 0, image.Width, image.Height);
        Canvas.DrawImage(image, src, dest.ToSKRect(), sampling);
    }

    private const int MaxNineSliceTilesPerRegion = 2048;

    /// Draws an image using 9-slice scaling or tiling, culling regions and tiles outside the clip bounds.
    public void DrawNineSlice(SKImage image, Rect dest, NineSlice slice, SKSamplingOptions sampling, SKPaint? paint = null)
    {
        if (dest.Width <= 0f || dest.Height <= 0f || image.Width <= 0 || image.Height <= 0) return;

        SKRect dstBox = dest.ToSKRect();
        if (Canvas.QuickReject(dstBox)) return;

        float sw = image.Width;
        float sh = image.Height;
        float sl = Math.Clamp(slice.Left, 0f, sw);
        float sr = Math.Clamp(slice.Right, 0f, sw - sl);
        float st = Math.Clamp(slice.Top, 0f, sh);
        float sb = Math.Clamp(slice.Bottom, 0f, sh - st);

        float scale = slice.EffectiveScale;
        float dl = sl * scale;
        float dr = sr * scale;
        float dt = st * scale;
        float db = sb * scale;

        if (dl + dr > dest.Width && dl + dr > 0f)
        {
            float k = dest.Width / (dl + dr);
            dl *= k;
            dr *= k;
        }

        if (dt + db > dest.Height && dt + db > 0f)
        {
            float k = dest.Height / (dt + db);
            dt *= k;
            db *= k;
        }

        ReadOnlySpan<float> sx = [0f, sl, sw - sr, sw];
        ReadOnlySpan<float> sy = [0f, st, sh - sb, sh];
        ReadOnlySpan<float> dx = [dest.X, dest.X + dl, dest.Right - dr, dest.Right];
        ReadOnlySpan<float> dy = [dest.Y, dest.Y + dt, dest.Bottom - db, dest.Bottom];

        SKRect clipBounds = Canvas.LocalClipBounds;
        bool hasClip = !clipBounds.IsEmpty;
        bool tile = slice.Fill == NineSliceFill.Tile;

        for (int row = 0; row < 3; row++)
        {
            float sTop = sy[row], sBot = sy[row + 1];
            float dTop = dy[row], dBot = dy[row + 1];
            if (sBot <= sTop || dBot <= dTop) continue;

            for (int col = 0; col < 3; col++)
            {
                float sLeft = sx[col], sRight = sx[col + 1];
                float dLeft = dx[col], dRight = dx[col + 1];
                if (sRight <= sLeft || dRight <= dLeft) continue;

                var dst = new SKRect(dLeft, dTop, dRight, dBot);
                if (hasClip && !clipBounds.IntersectsWith(dst)) continue;

                var src = new SKRect(sLeft, sTop, sRight, sBot);
                bool tileX = col == 1;
                bool tileY = row == 1;
                if (!tile || (!tileX && !tileY))
                {
                    Canvas.DrawImage(image, src, dst, sampling, paint);
                    continue;
                }

                float tileW = tileX ? MathF.Max(1f, (sRight - sLeft) * scale) : dst.Width;
                float tileH = tileY ? MathF.Max(1f, (sBot - sTop) * scale) : dst.Height;
                int cols = tileX ? (int)MathF.Ceiling(dst.Width / tileW) : 1;
                int rows = tileY ? (int)MathF.Ceiling(dst.Height / tileH) : 1;

                if ((long)cols * rows > MaxNineSliceTilesPerRegion)
                {
                    Canvas.DrawImage(image, src, dst, sampling, paint);
                    continue;
                }

                int r0 = 0, r1 = rows;
                int c0 = 0, c1 = cols;
                if (hasClip)
                {
                    if (tileY)
                    {
                        r0 = Math.Clamp((int)MathF.Floor((clipBounds.Top - dst.Top) / tileH), 0, rows);
                        r1 = Math.Clamp((int)MathF.Ceiling((clipBounds.Bottom - dst.Top) / tileH), 0, rows);
                    }

                    if (tileX)
                    {
                        c0 = Math.Clamp((int)MathF.Floor((clipBounds.Left - dst.Left) / tileW), 0, cols);
                        c1 = Math.Clamp((int)MathF.Ceiling((clipBounds.Right - dst.Left) / tileW), 0, cols);
                    }
                }

                Canvas.Save();
                Canvas.ClipRect(dst);
                for (int r = r0; r < r1; r++)
                {
                    float y = dst.Top + r * tileH;
                    for (int c = c0; c < c1; c++)
                    {
                        float x = dst.Left + c * tileW;
                        Canvas.DrawImage(image, src, new SKRect(x, y, x + tileW, y + tileH), sampling, paint);
                    }
                }

                Canvas.Restore();
            }
        }
    }

    // ── Vector pictures (SVG) ─────────────────────────────────────────────────

    /// Draw an SKPicture scaled to fit dest, given its natural (cull-rect) dimensions.
    public void DrawPicture(SKPicture picture, Rect dest, float naturalW, float naturalH)
    {
        Canvas.Save();
        Canvas.Translate(dest.X, dest.Y);
        Canvas.Scale(dest.Width / naturalW, dest.Height / naturalH);
        Canvas.DrawPicture(picture);
        Canvas.Restore();
    }
}
