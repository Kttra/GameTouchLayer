namespace GameTouchLayer;

/// <summary>
/// Small click-through label shown in a corner of the screen while the overlay is active.
/// It is a separate window because the overlay itself is (nearly) transparent, which would
/// make anything drawn inside it invisible. Debug aid only.
/// </summary>
sealed class DebugBadge : Form
{
    const int EdgeMargin = 8;

    readonly Label _label = new()
    {
        ForeColor = Color.Lime,
        AutoSize = true,
        Padding = new Padding(6, 3, 6, 3)
    };

    public DebugBadge()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        TopMost = true;
        BackColor = Color.Black;
        Opacity = 0.75;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;

        Controls.Add(_label);
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            // Click-through and never activated, so it can't interfere with touch or the game.
            cp.ExStyle |= NativeMethods.WS_EX_TOOLWINDOW
                        | NativeMethods.WS_EX_NOACTIVATE
                        | NativeMethods.WS_EX_TRANSPARENT;
            return cp;
        }
    }

    /// <summary>Shows (or updates) the badge with <paramref name="text"/> in the chosen corner of <paramref name="screen"/>.</summary>
    public void ShowAtCorner(string text, Rectangle screen, BadgePosition position)
    {
        if (_label.Text != text) _label.Text = text;
        if (!Visible) Show();

        bool right = position is BadgePosition.TopRight or BadgePosition.BottomRight;
        bool bottom = position is BadgePosition.BottomLeft or BadgePosition.BottomRight;
        var target = new Point(
            right ? screen.Right - Width - EdgeMargin : screen.Left + EdgeMargin,
            bottom ? screen.Bottom - Height - EdgeMargin : screen.Top + EdgeMargin);
        if (Location != target) Location = target;
    }
}
