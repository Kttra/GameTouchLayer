using GameTouchLayer.Settings;

namespace GameTouchLayer.Overlay;

/// <summary>
/// Small always-on-top button in a corner while a configured game is in front; click or tap it to toggle
/// touch routing. It never takes focus from the game and stays visible while routing is off.
/// </summary>
sealed class ToggleButton : CornerWindow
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

        Opacity = 0.9;
        ClientSize = new Size(150, 44); // big enough to hit with a finger

        _label.Click += (_, _) => Clicked?.Invoke();
        Click += (_, _) => Clicked?.Invoke();
        Controls.Add(_label);

        SetState(true);
    }

    /// <summary>Sets how opaque the button is (percent; never fully transparent, so it stays easy to hit).</summary>
    public void SetOpacityPercent(int percent) =>
        Opacity = AppSettings.ClampToggleOpacity(percent) / 100.0;

    /// <summary>Updates the look to match whether touch routing is currently on.</summary>
    public void SetState(bool routingEnabled)
    {
        if (_state == routingEnabled)
        {
            return;
        }
        _state = routingEnabled;
        _label.Text = routingEnabled ? "Touch: ON" : "Touch: OFF";
        BackColor = routingEnabled ? OnColor : OffColor;
    }

    /// <summary>Shows the button in the chosen corner of <paramref name="screen"/> (<paramref name="edgeOffset"/> stacks it with another window).</summary>
    public void ShowAtCorner(Rectangle screen, ScreenCorner corner, int edgeOffset = 0)
    {
        // Position before showing, so the button never flashes at the default spot on another monitor first.
        PlaceInCorner(screen, corner, edgeOffset);
        if (!Visible)
        {
            Show();
        }

        // Landing on a monitor with a different DPI rescales the button, so place again with the final size.
        PlaceInCorner(screen, corner, edgeOffset);
    }
}
