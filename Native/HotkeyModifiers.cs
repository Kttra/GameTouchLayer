namespace GameTouchLayer.Native;

/// <summary>Modifier flags; the values match the MOD_* constants of RegisterHotKey.</summary>
[Flags]
enum HotkeyModifiers
{
    None = 0,
    Alt = 1,
    Control = 2,
    Shift = 4,
    Win = 8
}
