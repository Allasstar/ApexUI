namespace ApexUI.Core;

// Shape-drawing helpers on DrawContext.
// Add your own shapes from another assembly with C# 14 extension members:
//
//   public static class MyDrawing
//   {
//       extension(DrawContext ctx)
//       {
//           public void DrawStar(float cx, float cy, float size, SKColor color) { ... }
//       }
//   }

public sealed partial class DrawContext
{
    // ── Rectangles ────────────────────────────────────────────────────────────

    public void FillRect(Rect r, SKColor color)
        => Canvas.DrawRect(r.ToSKRect(), FillPaint(color));

    public void FillRoundRect(Rect r, float radius, SKColor color)
        => Canvas.DrawRoundRect(r.ToSKRect(), radius, radius, FillPaint(color));

    /// Two-tone squares of side cell, the usual backdrop that shows a color's transparency.
    public void FillCheckerboard(Rect r, float cell, SKColor light, SKColor dark)
    {
        FillRect(r, light);
        var paint = FillPaint(dark);
        int row = 0;
        for (float y = r.Y; y < r.Bottom; y += cell, row++)
        {
            float h = Math.Min(cell, r.Bottom - y);
            for (float x = r.X + (row % 2) * cell; x < r.Right; x += 2f * cell)
                Canvas.DrawRect(SKRect.Create(x, y, Math.Min(cell, r.Right - x), h), paint);
        }
    }

    public void StrokeRoundRect(Rect r, float radius, SKColor color, float thickness = 1f)
    {
        // Inset by half stroke width so the outer edge of the stroke aligns with the
        // fill boundary — prevents double-AA fringing at corners.
        float h = thickness * 0.5f;
        Canvas.DrawRoundRect(
            new SKRect(r.X + h, r.Y + h, r.Right - h, r.Bottom - h),
            Math.Max(0f, radius - h), Math.Max(0f, radius - h), StrokePaint(color, thickness));
    }

    // ── Circles & ovals ───────────────────────────────────────────────────────

    public void FillCircle(float cx, float cy, float radius, SKColor color)
        => Canvas.DrawCircle(cx, cy, radius, FillPaint(color));

    public void StrokeCircle(float cx, float cy, float radius, SKColor color, float thickness = 1f)
        => Canvas.DrawCircle(cx, cy, radius - thickness * 0.5f, StrokePaint(color, thickness));

    public void FillOval(Rect r, SKColor color)
        => Canvas.DrawOval(r.ToSKRect(), FillPaint(color));

    // ── Lines ─────────────────────────────────────────────────────────────────

    public void DrawLine(float x0, float y0, float x1, float y1, SKColor color,
        float thickness = 1f, SKStrokeCap cap = SKStrokeCap.Round)
        => Canvas.DrawLine(x0, y0, x1, y1, StrokePaint(color, thickness, cap));

    // ── Triangles ─────────────────────────────────────────────────────────────

    public void FillTriangle(float x0, float y0, float x1, float y1, float x2, float y2, SKColor color)
    {
        var m = new SKMatrix(
            x1 - x0, x2 - x0, x0,
            y1 - y0, y2 - y0, y0,
            0f,      0f,      1f);
        Canvas.Save();
        Canvas.Concat(in m);
        Canvas.DrawPath(_unitTriangle, FillPaint(color));
        Canvas.Restore();
    }

    public void StrokeTriangle(float x0, float y0, float x1, float y1, float x2, float y2,
        SKColor color, float thickness = 1f, SKStrokeJoin join = SKStrokeJoin.Round)
    {
        var b = EmptyPathBuilder();
        b.MoveTo(x0, y0); b.LineTo(x1, y1); b.LineTo(x2, y2); b.Close();
        using var path = b.Detach();
        Canvas.DrawPath(path, StrokePaint(color, thickness, join: join));
    }

    // ── Shadow ────────────────────────────────────────────────────────────────

    /// Soft blurred drop-shadow behind r. Typically offset r by (0, 4) before calling.
    public void DrawShadow(Rect r, float cornerRadius, float blur, SKColor color)
        => Canvas.DrawRoundRect(r.ToSKRect(), cornerRadius, cornerRadius, ShadowPaint(color, blur));

    // ── Common indicators ─────────────────────────────────────────────────────

    /// Open V or ^ shape — chevron pointing down (pointUp=false) or up (pointUp=true).
    public void DrawChevron(float cx, float cy, float size, bool pointUp, SKColor color, float thickness = 1.5f)
    {
        float sign = pointUp ? -1f : 1f;
        float topY = cy - sign * size * 0.5f;
        float midY = cy + sign * size * 0.5f;
        var p = StrokePaint(color, thickness, SKStrokeCap.Round, SKStrokeJoin.Round);
        Canvas.DrawLine(cx - size, topY, cx, midY, p);
        Canvas.DrawLine(cx, midY, cx + size, topY, p);
    }

    /// ✓ checkmark centered at (cx, cy), scaled by size.
    public void DrawCheckmark(float cx, float cy, float size, SKColor color, float thickness = 2f)
    {
        float mx = cx - size * 0.05f;
        float my = cy + size * 0.4f;
        var p = StrokePaint(color, thickness, SKStrokeCap.Round, SKStrokeJoin.Round);
        Canvas.DrawLine(cx - size * 0.45f, cy, mx, my, p);
        Canvas.DrawLine(mx, my, cx + size * 0.5f, cy - size * 0.35f, p);
    }

    /// × cross centered at (cx, cy), scaled by size.
    public void DrawCross(float cx, float cy, float size, SKColor color, float thickness = 2f)
    {
        var p = StrokePaint(color, thickness, SKStrokeCap.Round);
        Canvas.DrawLine(cx - size, cy - size, cx + size, cy + size, p);
        Canvas.DrawLine(cx + size, cy - size, cx - size, cy + size, p);
    }
}
