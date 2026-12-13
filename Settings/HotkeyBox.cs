using System.ComponentModel;
using GameTouchLayer.Native;

namespace GameTouchLayer.Settings;

/// <summary>
/// Read-only text box for choosing a hotkey. Click it (or focus it and press Space), then press any
/// key or combination: a plain letter, F-keys, Tab/Enter/Esc, or anything with Ctrl/Alt/Shift/Win.
/// Clicking elsewhere cancels without changing it.
/// </summary>
sealed class HotkeyBox : TextBox
{
    const string RecordingText = "Press any key...";

    Hotkey? _value;
    bool _recording;

    // While recording, this hook swallows every key before Windows can act on it, so system
    // shortcuts (Win+L, Win+E, …) don't fire and the combo below is the only thing that sees the keys.
    // Created on first use rather than in the constructor, so the Visual Studio designer never installs one.
    KeyboardHook? _hook;

    // Safety net: recording blocks the whole keyboard, so it never lasts longer than this.
    readonly System.Windows.Forms.Timer _timeout = new() { Interval = 8000 };

    public HotkeyBox()
    {
        ReadOnly = true;
        ShortcutsEnabled = false;
        PlaceholderText = "None (click to set)";
        _timeout.Tick += (_, _) => StopRecording();
    }

    void OnHookKeyDown(Keys key, HotkeyModifiers mods)
    {
        if (!Hotkey.IsStorable(key)) return; // already swallowed, but it couldn't be saved: keep listening
        _value = new Hotkey(key, mods);
        StopRecording();
    }

    /// <summary>The captured hotkey, or null for none.</summary>
    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Hotkey? Value
    {
        get => _value;
        set
        {
            _value = value;
            ShowText();
        }
    }

    // The Win key isn't part of WinForms' keyData, so ask Windows whether it is held.
    static bool IsDown(int virtualKey) => (NativeMethods.GetAsyncKeyState(virtualKey) & 0x8000) != 0;

    void ShowText() => Text = _recording ? RecordingText : _value?.ToString() ?? "";

    void StartRecording()
    {
        _recording = true;
        if (_hook == null)
        {
            _hook = new KeyboardHook();
            _hook.KeyDown += OnHookKeyDown;
        }
        _hook.Active = true; // block system shortcuts while we listen
        _timeout.Stop();
        _timeout.Start();
        ShowText();
    }

    void StopRecording()
    {
        _timeout.Stop();
        _recording = false;
        if (_hook != null) _hook.Active = false;
        ShowText();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Left) StartRecording();
    }

    protected override void OnLeave(EventArgs e)
    {
        base.OnLeave(e);
        StopRecording(); // clicked or tabbed away: cancel
    }

    // Leave is not raised when the whole window is deactivated (clicking another app, the taskbar,
    // Alt+Tab), but the focus loss is. Without this the hook would keep blocking the keyboard system-wide.
    protected override void OnLostFocus(EventArgs e)
    {
        base.OnLostFocus(e);
        StopRecording();
    }

    protected override void OnHandleDestroyed(EventArgs e)
    {
        if (_recording) StopRecording();
        base.OnHandleDestroyed(e);
    }

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        if (!Visible && _recording) StopRecording();
    }

    // Keyboard-only way to start recording (Tab moves on as usual).
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (!_recording && e.KeyCode == Keys.Space && e.Modifiers == Keys.None)
        {
            StartRecording();
            e.Handled = true;
            e.SuppressKeyPress = true;
            return;
        }
        base.OnKeyDown(e);
    }

    // Fallback capture for when the keyboard hook couldn't be installed: while recording, take every
    // key before the dialog can use it, so Tab, Enter, Esc and plain letters can all be chosen.
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (!_recording) return base.ProcessCmdKey(ref msg, keyData);

        Keys key = keyData & Keys.KeyCode;

        // A modifier on its own: keep waiting for the actual key.
        if (key is Keys.ControlKey or Keys.ShiftKey or Keys.Menu or Keys.LWin or Keys.RWin or Keys.None)
            return true;
        if (!Hotkey.IsStorable(key)) return true; // can't be saved: keep listening

        var mods = HotkeyModifiers.None;
        if ((keyData & Keys.Control) != 0) mods |= HotkeyModifiers.Control;
        if ((keyData & Keys.Alt) != 0) mods |= HotkeyModifiers.Alt;
        if ((keyData & Keys.Shift) != 0) mods |= HotkeyModifiers.Shift;
        if (IsDown(NativeMethods.VK_LWIN) || IsDown(NativeMethods.VK_RWIN)) mods |= HotkeyModifiers.Win;

        _value = new Hotkey(key, mods);
        StopRecording();
        return true;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _timeout.Dispose();
            _hook?.Dispose();
        }
        base.Dispose(disposing);
    }
}
