namespace GameTouchLayer.Native;

/// <summary>A key plus modifiers, stored in settings as text such as "Ctrl+Alt+F10".</summary>
readonly record struct Hotkey(Keys Key, HotkeyModifiers Modifiers)
{
    public override string ToString()
    {
        var parts = new List<string>();
        if (Modifiers.HasFlag(HotkeyModifiers.Control))
        {
            parts.Add("Ctrl");
        }

        if (Modifiers.HasFlag(HotkeyModifiers.Alt))
        {
            parts.Add("Alt");
        }

        if (Modifiers.HasFlag(HotkeyModifiers.Shift))
        {
            parts.Add("Shift");
        }

        if (Modifiers.HasFlag(HotkeyModifiers.Win))
        {
            parts.Add("Win");
        }

        parts.Add(KeyName(Key));
        return string.Join("+", parts);
    }

    static string KeyName(Keys key) =>
        key >= Keys.D0 && key <= Keys.D9 ? ((int)key - (int)Keys.D0).ToString() : key.ToString();

    /// <summary>True if <paramref name="key"/> survives being saved and reloaded (unnamed key codes would not).</summary>
    public static bool IsStorable(Keys key) =>
        TryParse(new Hotkey(key, HotkeyModifiers.None).ToString(), out var roundTrip) && roundTrip.Key == key;

    public static bool TryParse(string? text, out Hotkey hotkey)
    {
        hotkey = default;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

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
                    if (key != null || !TryParseKey(raw, out var parsed))
                    {
                        return false;
                    }

                    key = parsed;
                    break;
            }
        }

        if (key is not { } finalKey)
        {
            return false;
        }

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
        if (s.All(char.IsDigit) || s.Contains(','))
        {
            return false;
        }

        if (!Enum.TryParse<Keys>(s, ignoreCase: true, out var parsed))
        {
            return false;
        }

        if (parsed is Keys.None or Keys.ControlKey or Keys.ShiftKey or Keys.Menu or Keys.LWin or Keys.RWin)
        {
            return false;
        }

        if ((parsed & Keys.Modifiers) != 0)
        {
            return false;
        }

        key = parsed;
        return true;
    }
}
