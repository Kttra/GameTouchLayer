using System.Runtime.InteropServices;

namespace GameTouchLayer.Native;

/// <summary>
/// Low-level keyboard hook. While <see cref="Active"/> is on, every key event is swallowed before
/// Windows can act on it — so system shortcuts (Win+L, Win+E, …) never fire while the app is busy
/// listening for keys. Key-downs are reported through <see cref="KeyDown"/>.
/// (Ctrl+Alt+Del is the one exception: Windows handles it before any hook sees it.)
/// </summary>
sealed class KeyboardHook : IDisposable
{
    const int WM_KEYDOWN = 0x0100;
    const int WM_KEYUP = 0x0101;
    const int WM_SYSKEYDOWN = 0x0104;
    const int WM_SYSKEYUP = 0x0105;

    readonly NativeMethods.LowLevelKeyboardProc _proc; // kept alive so the callback isn't garbage-collected
    readonly IntPtr _hook;
    bool _active;

    // Modifier state tracked by the hook itself. GetAsyncKeyState can't be trusted here: keys this
    // hook swallows never reach Windows, so the system may report a held Ctrl/Alt as released.
    HotkeyModifiers _heldMods;

    // Modifiers that were already held when listening began. Windows saw their key-downs, so their
    // key-ups must reach Windows too, otherwise the modifier would stay stuck down.
    HotkeyModifiers _seededMods;

    // The key that ended the last capture. Its auto-repeats and key-up are still swallowed, so the
    // focused window never sees half a keypress (Esc closing the dialog, Space restarting recording).
    uint _capturedKey;

    public KeyboardHook()
    {
        _proc = Callback;
        _hook = NativeMethods.SetWindowsHookEx(NativeMethods.WH_KEYBOARD_LL, _proc, IntPtr.Zero, 0);
    }

    /// <summary>True when the hook was successfully installed; without it, nothing is blocked or reported.</summary>
    public bool Installed => _hook != IntPtr.Zero;

    /// <summary>Fires for each non-modifier key-down while <see cref="Active"/> is on. The key has already been swallowed.</summary>
    public event Action<Keys, HotkeyModifiers>? KeyDown;

    /// <summary>When on, keyboard input is blocked system-wide until it is turned off again.</summary>
    public bool Active
    {
        get => _active;
        set
        {
            _active = value;
            if (value) _capturedKey = 0;
            _heldMods = _seededMods = value ? SeedHeldModifiers() : HotkeyModifiers.None;
        }
    }

    // Both the generic codes and the left/right variants are listed: the hook reports the latter for
    // physical presses, while injected input (and GetAsyncKeyState) may use the former.
    static bool IsModifier(uint vk) =>
        vk is NativeMethods.VK_SHIFT or NativeMethods.VK_LSHIFT or NativeMethods.VK_RSHIFT
           or NativeMethods.VK_CONTROL or NativeMethods.VK_LCONTROL or NativeMethods.VK_RCONTROL
           or NativeMethods.VK_MENU or NativeMethods.VK_LMENU or NativeMethods.VK_RMENU
           or NativeMethods.VK_LWIN or NativeMethods.VK_RWIN;

    static bool IsDown(int vk) => (NativeMethods.GetAsyncKeyState(vk) & 0x8000) != 0;

    // While the hook is off, keys reach Windows normally, so the async state is accurate here —
    // useful for modifiers the user is already holding when recording starts.
    static HotkeyModifiers SeedHeldModifiers()
    {
        var mods = HotkeyModifiers.None;
        if (IsDown(NativeMethods.VK_CONTROL)) mods |= HotkeyModifiers.Control;
        if (IsDown(NativeMethods.VK_MENU)) mods |= HotkeyModifiers.Alt;
        if (IsDown(NativeMethods.VK_SHIFT)) mods |= HotkeyModifiers.Shift;
        if (IsDown(NativeMethods.VK_LWIN) || IsDown(NativeMethods.VK_RWIN)) mods |= HotkeyModifiers.Win;
        return mods;
    }

    static HotkeyModifiers FlagOf(uint vk) => vk switch
    {
        NativeMethods.VK_SHIFT or NativeMethods.VK_LSHIFT or NativeMethods.VK_RSHIFT => HotkeyModifiers.Shift,
        NativeMethods.VK_CONTROL or NativeMethods.VK_LCONTROL or NativeMethods.VK_RCONTROL => HotkeyModifiers.Control,
        NativeMethods.VK_MENU or NativeMethods.VK_LMENU or NativeMethods.VK_RMENU => HotkeyModifiers.Alt,
        NativeMethods.VK_LWIN or NativeMethods.VK_RWIN => HotkeyModifiers.Win,
        _ => HotkeyModifiers.None,
    };

    IntPtr Callback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode < 0) return NativeMethods.CallNextHookEx(_hook, nCode, wParam, lParam);

        var info = Marshal.PtrToStructure<NativeMethods.KBDLLHOOKSTRUCT>(lParam);
        int msg = wParam.ToInt32();
        bool down = msg is WM_KEYDOWN or WM_SYSKEYDOWN;

        // Recording just ended on this key: keep swallowing its auto-repeats and its key-up.
        if (_capturedKey != 0 && info.vkCode == _capturedKey)
        {
            if (!down) _capturedKey = 0;
            return new IntPtr(1);
        }

        if (!_active) return NativeMethods.CallNextHookEx(_hook, nCode, wParam, lParam);

        if (IsModifier(info.vkCode))
        {
            var flag = FlagOf(info.vkCode);
            if (down)
            {
                _heldMods |= flag;
            }
            else
            {
                _heldMods &= ~flag;
                if ((_seededMods & flag) != 0)
                {
                    // Held before listening began, so Windows saw it go down: let it see it go up.
                    _seededMods &= ~flag;
                    return NativeMethods.CallNextHookEx(_hook, nCode, wParam, lParam);
                }
            }
        }
        else if (down)
        {
            _capturedKey = info.vkCode; // set before the event: the handler turns Active off
            try
            {
                KeyDown?.Invoke((Keys)(int)info.vkCode, _heldMods);
            }
            catch
            {
                // An exception must never escape into the native hook chain (it would take the process down).
            }
        }
        return new IntPtr(1);
    }

    public void Dispose()
    {
        if (_hook != IntPtr.Zero)
            NativeMethods.UnhookWindowsHookEx(_hook);
    }
}
