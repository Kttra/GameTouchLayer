using System.Drawing.Drawing2D;
using GameTouchLayer.Native;
using GameTouchLayer.Settings;

namespace GameTouchLayer.Overlay;

/// <summary>
/// Toast shown when the toggle hotkey switches touch routing, in the top-right of the cursor's monitor.
/// It replaces the tray balloon, which the shell delays or swallows. The window is reused, so toasts never
/// stack, and it is click-through so it can't steal touches or focus from the game.
/// </summary>
sealed class NotificationTag : Form
{
    // Fixed dark palette — the toast always looks like a dark-mode Windows notification.
    static readonly Color Bg = Color.FromArgb(43, 43, 43);
    static readonly Color BorderColor = Color.FromArgb(69, 69, 69);
    static readonly Color TextColor = Color.FromArgb(222, 222, 222);
    static readonly Color OnColor = Color.FromArgb(38, 176, 88);
    static readonly Color OffColor = Color.FromArgb(216, 86, 86);

    const int CornerRadius = 8; // Win11 toasts are rounded

    readonly Label _title = new()
    {
        AutoSize = true,
        Text = "GameTouchLayer",
        ForeColor = TextColor,
        Font = new Font(DefaultFont.FontFamily, 11f, FontStyle.Bold),
        Location = new Point(36, 10)
    };

    readonly Label _body = new()
    {
        AutoSize = true,
        ForeColor = TextColor,
        Font = new Font(DefaultFont.FontFamily, 11f),
        Location = new Point(36, 38)
    };

    readonly Panel _status = new()
    {
        Size = new Size(16, 16),
        Location = new Point(12, 12)
    };

    readonly System.Windows.Forms.Timer _hide = new() { Interval = 1500 };

    public NotificationTag()
    {
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        TopMost = true;
        // Roughly a Windows toast at 100% scaling; AutoScaleMode.Dpi scales it with the display.
        ClientSize = new Size(320, 96);
        BackColor = Bg;
        // WS_EX_TRANSPARENT only works on layered windows, and WinForms makes a window layered when
        // opacity < 1; 0.99 looks identical.
        Opacity = 0.99;
        _hide.Tick += (_, _) =>
        {
            _hide.Stop(); // a WinForms timer repeats until stopped
            Hide();
        };
        Controls.Add(_status);
        Controls.Add(_title);
        Controls.Add(_body);
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            // Tool window, never activated and click-through, so it can't interfere with touch or the game.
            cp.ExStyle |= NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_NOACTIVATE | NativeMethods.WS_EX_TRANSPARENT;
            return cp;
        }
    }

    /// <summary>Shows (or updates) the toast for the current routing state; it hides itself after a moment.</summary>
    public void ShowState(bool routingEnabled, Rectangle screen, ScreenCorner corner, int edgeOffset = 0)
    {
        _hide.Stop();
        _status.BackColor = routingEnabled ? OnColor : OffColor;
        _body.Text = routingEnabled ? "Touch routing enabled" : "Touch routing disabled";

        // Position before showing, so the toast never flashes at its old or default spot first.
        PlaceAt(screen, corner, edgeOffset);
        if (!Visible) Show();
        // A DPI change rescales the window; place again so it can't hang off the screen edge.
        PlaceAt(screen, corner, edgeOffset);

        Raise();
        _hide.Start();
    }

    void PlaceAt(Rectangle screen, ScreenCorner corner, int edgeOffset)
    {
        var target = CornerLayout.Place(screen, Size, corner, edgeOffset);
        if (Location != target) Location = target;
    }

    /// <summary>Puts the toast back above the touch overlay (both are topmost, and whichever was shown last wins).</summary>
    public void Raise()
    {
        if (!IsHandleCreated)
        {
            return;
        }
        NativeMethods.SetWindowPos(Handle, NativeMethods.HWND_TOPMOST, 0, 0, 0, 0,
            NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _hide.Stop();
            _hide.Dispose();
        }
        base.Dispose(disposing);
    }

    // Thin border around the rounded body, drawn on top of the background.
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using var path = RoundedPath(new Rectangle(0, 0, ClientRectangle.Width - 1, ClientRectangle.Height - 1));
        using var pen = new Pen(BorderColor);
        e.Graphics.DrawPath(pen, path);
    }

    // Rounded corners, like a Win11 toast; recomputed when DPI scaling changes the size.
    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        Region = new Region(RoundedPath(new Rectangle(0, 0, ClientRectangle.Width - 1, ClientRectangle.Height - 1)));
    }

    static GraphicsPath RoundedPath(Rectangle rect)
    {
        var path = new GraphicsPath();
        int d = CornerRadius * 2;
        path.AddArc(rect.X, rect.Y, d, d, 180, 90);
        path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
        path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
        path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}