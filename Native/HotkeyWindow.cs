namespace GameTouchLayer.Native;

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
