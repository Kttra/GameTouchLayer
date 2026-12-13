using System.Text.Json.Serialization;

namespace GameTouchLayer.Settings;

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
