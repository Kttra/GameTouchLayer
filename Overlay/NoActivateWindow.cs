using GameTouchLayer.Native;

namespace GameTouchLayer.Overlay;

/// <summary>
/// Borderless always-on-top window that never takes focus, so showing or tapping it can't pull focus out of the game.
/// </summary>
abstract class NoActivateWindow : Form
{
    protected NoActivateWindow()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        TopMost = true;
    }

    protected override bool ShowWithoutActivation => true;

    /// <summary>Extra WS_EX_* styles for the window, such as layered or click-through.</summary>
    protected virtual int ExtraExStyle => 0;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_NOACTIVATE | ExtraExStyle;
            return cp;
        }
    }

    /// <summary>Puts the window back above the other topmost windows (whichever was shown last wins).</summary>
    public void Raise()
    {
        if (!IsHandleCreated)
        {
            return;
        }

        NativeMethods.SetWindowPos(Handle, NativeMethods.HWND_TOPMOST, 0, 0, 0, 0,
            NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE);
    }
}
