using System.Text.Json.Serialization;

namespace GameTouchLayer;

/// <summary>Where the debug app-name label appears on the overlay's monitor. Order matches the settings dropdown.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
enum BadgePosition
{
    None = 0,
    TopLeft = 1,
    TopRight = 2,
    BottomLeft = 3,
    BottomRight = 4
}
