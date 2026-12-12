using System.Text.Json.Serialization;

namespace GameTouchLayer;

/// <summary>Which corner of the overlay's monitor a small on-screen element appears in. Order matches the settings dropdowns.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
enum BadgePosition
{
    None = 0,
    TopLeft = 1,
    TopRight = 2,
    BottomLeft = 3,
    BottomRight = 4
}

/// <summary>Places small windows (the app label, the toggle button) in a corner of a monitor.</summary>
static class CornerLayout
{
    public const int EdgeMargin = 8;

    public static bool IsTop(BadgePosition p) => p is BadgePosition.TopLeft or BadgePosition.TopRight;
    public static bool IsBottom(BadgePosition p) => p is BadgePosition.BottomLeft or BadgePosition.BottomRight;
    public static bool IsRight(BadgePosition p) => p is BadgePosition.TopRight or BadgePosition.BottomRight;

    /// <summary>Top-left point for a window of <paramref name="size"/> in the chosen corner of <paramref name="screen"/>.</summary>
    /// <param name="edgeOffset">Extra distance from the top or bottom edge, used to stack two windows in one corner.</param>
    public static Point Place(Rectangle screen, Size size, BadgePosition position, int edgeOffset = 0)
    {
        int x = IsRight(position) ? screen.Right - size.Width - EdgeMargin : screen.Left + EdgeMargin;
        int y = IsBottom(position)
            ? screen.Bottom - size.Height - EdgeMargin - edgeOffset
            : screen.Top + EdgeMargin + edgeOffset;
        return new Point(x, y);
    }
}
