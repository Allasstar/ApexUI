namespace ApexUI.Desktop;

public readonly record struct WindowPlacement(int X, int Y, int Width, int Height, bool IsMaximized = false)
{
    public bool IsValid => Width > 0 && Height > 0;

    internal static bool IsPositionVisible(
        int x,
        int y,
        int width,
        int height,
        ReadOnlySpan<ScreenRect> workAreas)
    {
        if (width <= 0 || height <= 0 || workAreas.Length == 0) return false;

        int minOverlapX = Math.Min(80, width);
        int minVisibleTop = Math.Min(40, height);
        int right = x + width;

        for (int i = 0; i < workAreas.Length; i++)
        {
            ScreenRect area = workAreas[i];
            if (area.Width <= 0 || area.Height <= 0) continue;

            // Keep the title bar reachable: not above the work area and with enough height inside it.
            if (y < area.Y - 8 || y > area.Bottom - minVisibleTop) continue;

            int overlapX = Math.Min(right, area.Right) - Math.Max(x, area.X);
            if (overlapX >= minOverlapX) return true;
        }

        return false;
    }
}

internal readonly record struct ScreenRect(int X, int Y, int Width, int Height)
{
    public int Right => X + Width;
    public int Bottom => Y + Height;
}
