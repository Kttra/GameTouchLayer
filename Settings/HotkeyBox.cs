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

    public HotkeyBox()
    {
        ReadOnly = true;
        ShortcutsEnabled = false;
        PlaceholderText = "None (click to set)";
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
        ShowText();
    }

    void StopRecording()
    {
        _recording = false;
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

    // While recording, take every key before the dialog can use it, so Tab, Enter, Esc and
    // plain letters can all be chosen like any other key.
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (!_recording) return base.ProcessCmdKey(ref msg, keyData);

        Keys key = keyData & Keys.KeyCode;

        // A modifier on its own: keep waiting for the actual key.
        if (key is Keys.ControlKey or Keys.ShiftKey or Keys.Menu or Keys.LWin or Keys.RWin or Keys.None)
            return true;

        var mods = HotkeyModifiers.None;
        if ((keyData & Keys.Control) != 0) mods |= HotkeyModifiers.Control;
        if ((keyData & Keys.Alt) != 0) mods |= HotkeyModifiers.Alt;
        if ((keyData & Keys.Shift) != 0) mods |= HotkeyModifiers.Shift;
        if (IsDown(NativeMethods.VK_LWIN) || IsDown(NativeMethods.VK_RWIN)) mods |= HotkeyModifiers.Win;

        _value = new Hotkey(key, mods);
        StopRecording();
        return true;
    }
}
