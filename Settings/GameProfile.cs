namespace GameTouchLayer.Settings;

/// <summary>
/// The options that can differ per game: which monitor the overlay covers, how far a finger may
/// wander before a tap becomes a drag, and the optional gestures. <see cref="AppSettings.Defaults"/>
/// holds the profile every game uses, and <see cref="AppSettings.GameOverrides"/> an optional
/// full override of it per game.
/// </summary>
sealed class GameProfile
{
    /// <summary>"primary", "game" (the monitor the game is on) or a display device name such as "\\.\DISPLAY1".</summary>
    public string Monitor { get; set; } = AppSettings.MonitorGame;

    /// <summary>Pixels the finger may move before a tap turns into a drag.</summary>
    public int DragThresholdPixels { get; set; } = AppSettings.DefaultDragThreshold;

    /// <summary>Press and hold without moving to send a right click.</summary>
    public bool RightClickGesture { get; set; } = false;

    /// <summary>How long (ms) a finger must be held still for the right-click gesture.</summary>
    public int RightClickHoldMs { get; set; } = AppSettings.DefaultRightClickHoldMs;

    /// <summary>Drag with two fingers to scroll (mouse wheel).</summary>
    public bool ScrollGesture { get; set; } = false;

    /// <summary>Hide the mouse cursor while it is over the overlay (the default).</summary>
    public bool HideCursor { get; set; } = true;

    public GameProfile Clone() => (GameProfile)MemberwiseClone();

    /// <summary>Puts values read from settings.json back into their allowed ranges.</summary>
    public void Sanitize()
    {
        DragThresholdPixels = AppSettings.ClampThreshold(DragThresholdPixels);
        RightClickHoldMs = AppSettings.ClampHoldMs(RightClickHoldMs);
        if (string.IsNullOrWhiteSpace(Monitor))
        {
            Monitor = AppSettings.MonitorGame;
        }
    }
}
