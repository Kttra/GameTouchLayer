using GameTouchLayer.Native;
using GameTouchLayer.Settings;

namespace GameTouchLayer.Overlay;

/// <summary>
/// Small always-on-top button, shown in a corner while a configured game is in front, that you can
/// click or tap to turn touch routing on or off. It never takes focus away from the game, and it
/// stays visible while routing is off so you can turn it back on.
/// </summary>
sealed class ToggleButton : Form
{
    static readonly Color OnColor = Color.FromArgb(0, 128, 64);
    static readonly Color OffColor = Color.FromArgb(125, 45, 45);

    readonly Label _label = new()
    {
        Dock = DockStyle.Fill,
        TextAlign = ContentAlignment.MiddleCenter,
        ForeColor = Color.White,
        Font = new Font(DefaultFont.FontFamily, 11f, FontStyle.Bold),
        Cursor = Cursors.Hand
    };

    bool? _state;

    /// <summary>Raised when the button is clicked or tapped.</summary>
    public event Action? Clicked;

    public ToggleButton()
    {
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;

        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        TopMost = true;
        Opacity = 0.9;
        ClientSize = new Size(150, 44); // big enough to hit with a finger

        _label.Click += (_, _) => Clicked?.Invoke();
        Click += (_, _) => Clicked?.Invoke();
        Controls.Add(_label);

        SetState(true);
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            // Never activated, so tapping it doesn't pull focus out of the game.
            cp.ExStyle |= NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_NOACTIVATE;
            return cp;
        }
    }

    /// <summary>Sets how opaque the button is (percent; never fully transparent, so it stays easy to hit).</summary>
    public void SetOpacityPercent(int percent) =>
        Opacity = AppSettings.ClampToggleOpacity(percent) / 100.0;

    /// <summary>Updates the look to match whether touch routing is currently on.</summary>
    public void SetState(bool routingEnabled)
    {
        if (_state == routingEnabled) return;
        _state = routingEnabled;
        _label.Text = routingEnabled ? "Touch: ON" : "Touch: OFF";
        BackColor = routingEnabled ? OnColor : OffColor;
    }

    /// <summary>Shows the button in the chosen corner of <paramref name="screen"/> (<paramref name="edgeOffset"/> stacks it with another window).</summary>
    public void ShowAtCorner(Rectangle screen, ScreenCorner corner, int edgeOffset = 0)
    {
        // Position before showing, so the button never flashes at the default spot on another monitor first.
        PlaceInCorner(screen, corner, edgeOffset);
        if (!Visible) Show();
        // Landing on a monitor with a different DPI rescales the button, so place again with the final size.
        PlaceInCorner(screen, corner, edgeOffset);
    }

    void PlaceInCorner(Rectangle screen, ScreenCorner corner, int edgeOffset)
    {
        var target = CornerLayout.Place(screen, Size, corner, edgeOffset);
        if (Location != target) Location = target;
    }

    /// <summary>Puts the button back above the overlay (both are topmost, and whichever was shown last wins).</summary>
    public void Raise()
    {
        if (!IsHandleCreated) return;
        NativeMethods.SetWindowPos(Handle, NativeMethods.HWND_TOPMOST, 0, 0, 0, 0,
            NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE);
    }
}
