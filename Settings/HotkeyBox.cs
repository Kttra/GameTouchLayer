namespace GameTouchLayer;

/// <summary>Read-only text box that records the key combination you press, for choosing a hotkey.</summary>
sealed class HotkeyBox : TextBox
{
    Hotkey? _value;

    public HotkeyBox()
    {
        ReadOnly = true;
        ShortcutsEnabled = false;
        PlaceholderText = "None (click to set)";
    }

    /// <summary>The captured hotkey, or null for none.</summary>
    public Hotkey? Value
    {
        get => _value;
        set
        {
            _value = value;
            Text = value?.ToString() ?? "";
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        Keys key = e.KeyCode;

        // Just a modifier being held: wait for the actual key.
        if (key is Keys.ControlKey or Keys.ShiftKey or Keys.Menu or Keys.LWin or Keys.RWin or Keys.None)
        {
            Swallow(e);
            return;
        }

        var mods = HotkeyModifiers.None;
        if (e.Control) mods |= HotkeyModifiers.Control;
        if (e.Alt) mods |= HotkeyModifiers.Alt;
        if (e.Shift) mods |= HotkeyModifiers.Shift;

        if (mods == HotkeyModifiers.None)
        {
            if (key == Keys.Tab)
            {
                base.OnKeyDown(e); // let Tab move focus as usual
                return;
            }
            if (key is Keys.Back or Keys.Delete)
            {
                Value = null;
                Swallow(e);
                return;
            }
            // Without a modifier only F-keys are allowed, otherwise ordinary typing would trigger it everywhere.
            if (key < Keys.F1 || key > Keys.F24)
            {
                Swallow(e);
                return;
            }
        }

        Value = new Hotkey(key, mods);
        Swallow(e);
    }

    static void Swallow(KeyEventArgs e)
    {
        e.Handled = true;
        e.SuppressKeyPress = true;
    }
}
