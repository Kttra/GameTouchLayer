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

/// <summary>A key plus modifiers, stored in settings as text such as "Ctrl+Alt+F10".</summary>
readonly record struct Hotkey(Keys Key, HotkeyModifiers Modifiers)
{
    public override string ToString()
    {
        var parts = new List<string>();
        if (Modifiers.HasFlag(HotkeyModifiers.Control)) parts.Add("Ctrl");
        if (Modifiers.HasFlag(HotkeyModifiers.Alt)) parts.Add("Alt");
        if (Modifiers.HasFlag(HotkeyModifiers.Shift)) parts.Add("Shift");
        if (Modifiers.HasFlag(HotkeyModifiers.Win)) parts.Add("Win");
        parts.Add(KeyName(Key));
        return string.Join("+", parts);
    }

    static string KeyName(Keys key) =>
        key >= Keys.D0 && key <= Keys.D9 ? ((int)key - (int)Keys.D0).ToString() : key.ToString();

    public static bool TryParse(string? text, out Hotkey hotkey)
    {
        hotkey = default;
        if (string.IsNullOrWhiteSpace(text)) return false;

        var mods = HotkeyModifiers.None;
        Keys? key = null;
        foreach (string raw in text.Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            switch (raw.ToLowerInvariant())
            {
                case "ctrl":
                case "control": mods |= HotkeyModifiers.Control; break;
                case "alt": mods |= HotkeyModifiers.Alt; break;
                case "shift": mods |= HotkeyModifiers.Shift; break;
                case "win": mods |= HotkeyModifiers.Win; break;
                default:
                    if (key != null || !TryParseKey(raw, out var parsed)) return false;
                    key = parsed;
                    break;
            }
        }

        if (key is not { } finalKey) return false;
        hotkey = new Hotkey(finalKey, mods);
        return true;
    }

    static bool TryParseKey(string s, out Keys key)
    {
        key = Keys.None;

        if (s.Length == 1 && char.IsAsciiDigit(s[0]))
        {
            key = Keys.D0 + (s[0] - '0');
            return true;
        }

        // Bare numbers and comma lists would otherwise parse as raw key codes / combined flags.
        if (s.All(char.IsDigit) || s.Contains(',')) return false;
        if (!Enum.TryParse<Keys>(s, ignoreCase: true, out var parsed)) return false;
        if (parsed is Keys.None or Keys.ControlKey or Keys.ShiftKey or Keys.Menu or Keys.LWin or Keys.RWin) return false;
        if ((parsed & Keys.Modifiers) != 0) return false;

        key = parsed;
        return true;
    }
}

/// <summary>
/// Invisible message-only window that owns the global hotkey registration and raises
/// <see cref="Pressed"/> when it is used (works while a game has focus).
/// </summary>
sealed class HotkeyWindow : NativeWindow, IDisposable
{
    const int WM_HOTKEY = 0x0312;
    const int HotkeyId = 0x4754;
    const uint MOD_NOREPEAT = 0x4000;
    const int HWND_MESSAGE = -3;

    bool _registered;

    public event Action? Pressed;

    public HotkeyWindow()
    {
        CreateHandle(new CreateParams { Parent = new IntPtr(HWND_MESSAGE) });
    }

    /// <summary>
    /// Registers <paramref name="hotkey"/> (replacing any previous one); null just unregisters.
    /// Returns false if Windows refused it, usually because another app already uses that combination.
    /// </summary>
    public bool Register(Hotkey? hotkey)
    {
        Unregister();
        if (hotkey is not { } hk) return true;

        _registered = NativeMethods.RegisterHotKey(Handle, HotkeyId, (uint)hk.Modifiers | MOD_NOREPEAT, (uint)hk.Key);
        return _registered;
    }

    public void Unregister()
    {
        if (!_registered) return;
        NativeMethods.UnregisterHotKey(Handle, HotkeyId);
        _registered = false;
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WM_HOTKEY && m.WParam.ToInt64() == HotkeyId)
        {
            Pressed?.Invoke();
            return;
        }
        base.WndProc(ref m);
    }

    public void Dispose()
    {
        Unregister();
        DestroyHandle();
    }
}
