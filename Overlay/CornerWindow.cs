using GameTouchLayer.Settings;

namespace GameTouchLayer.Overlay;

/// <summary>A small always-on-top window that sits in a corner of a monitor (see <see cref="CornerLayout"/>).</summary>
abstract class CornerWindow : NoActivateWindow
{
    protected void PlaceInCorner(Rectangle screen, ScreenCorner corner, int edgeOffset)
    {
        var target = CornerLayout.Place(screen, Size, corner, edgeOffset);
        if (Location != target)
        {
            Location = target;
        }
    }
}
