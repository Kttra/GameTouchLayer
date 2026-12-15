using GameTouchLayer.Settings;

namespace GameTouchLayer.Overlay;

/// <summary>Places small windows (the app label, the toggle button) in a corner of a monitor.</summary>
static class CornerLayout
{
    public const int EdgeMargin = 8;

    public static bool IsTop(ScreenCorner c) => c is ScreenCorner.TopLeft or ScreenCorner.TopRight;
    public static bool IsBottom(ScreenCorner c) => c is ScreenCorner.BottomLeft or ScreenCorner.BottomRight;
    public static bool IsRight(ScreenCorner c) => c is ScreenCorner.TopRight or ScreenCorner.BottomRight;

    /// <summary>Top-left point for a window of <paramref name="size"/> in the chosen corner of <paramref name="screen"/>.</summary>
    /// <param name="edgeOffset">Extra distance from the top or bottom edge, used to stack two windows in one corner.</param>
    public static Point Place(Rectangle screen, Size size, ScreenCorner corner, int edgeOffset = 0)
    {
        int x = IsRight(corner) ? screen.Right - size.Width - EdgeMargin : screen.Left + EdgeMargin;
        int y = IsBottom(corner)
            ? screen.Bottom - size.Height - EdgeMargin - edgeOffset
            : screen.Top + EdgeMargin + edgeOffset;
        return new Point(x, y);
    }
}
