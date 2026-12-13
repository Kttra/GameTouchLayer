using GameTouchLayer.Native;

namespace GameTouchLayer.Tray;

/// <summary>
/// A small normal window for GameTouchLayer. By default the app only lives in the tray, but some
/// launchers (for example Winhanced) need to see a window to know the app has started, so the
/// "Start minimized to the tray" setting can turn this window on at launch.
/// Closing it just hides it to the tray; use Exit to quit.
/// </summary>
sealed class MainForm : Form
{
    readonly Label _status = new() { AutoSize = true, Margin = new Padding(0, 6, 0, 2) };
    readonly Button _toggle = new() { AutoSize = true };

    public event Action? ToggleRequested;
    public event Action? SettingsRequested;
    public event Action? ExitRequested;

    public MainForm()
    {
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;

        Text = "Game Touch Layer";
        Icon = SystemIcons.Application;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(440, 150);
        Padding = new Padding(16);

        var title = new Label
        {
            Text = "GameTouchLayer",
            AutoSize = true,
            Font = new Font(DefaultFont.FontFamily, 14f, FontStyle.Bold)
        };

        var hint = new Label
        {
            Text = Elevation.IsElevated()
                ? "Running as administrator. Close this window to keep it running in the tray."
                : "Running in the background. Close this window to keep it running in the tray.",
            AutoSize = true,
            MaximumSize = new Size(400, 0),
            ForeColor = Color.Gray,
            Margin = new Padding(0, 0, 0, 12)
        };

        _toggle.Click += (_, _) => ToggleRequested?.Invoke();

        var settings = new Button { Text = "Settings...", AutoSize = true };
        settings.Click += (_, _) => SettingsRequested?.Invoke();

        var hide = new Button { Text = "Hide to tray", AutoSize = true };
        hide.Click += (_, _) => Hide();

        var exit = new Button { Text = "Exit", AutoSize = true };
        exit.Click += (_, _) => ExitRequested?.Invoke();

        var buttons = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0) };
        buttons.Controls.Add(_toggle);
        buttons.Controls.Add(settings);
        buttons.Controls.Add(hide);
        buttons.Controls.Add(exit);

        var layout = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false
        };
        layout.Controls.Add(title);
        layout.Controls.Add(_status);
        layout.Controls.Add(hint);
        layout.Controls.Add(buttons);
        Controls.Add(layout);

        SetRoutingState(true);
    }

    /// <summary>Keeps the window above other windows (or not).</summary>
    public void SetAlwaysOnTop(bool onTop) => TopMost = onTop;

    /// <summary>Shows whether touch routing is currently on (the same state as Enabled in the tray menu).</summary>
    public void SetRoutingState(bool enabled)
    {
        _status.Text = enabled ? "Touch routing is ON" : "Touch routing is OFF";
        _toggle.Text = enabled ? "Turn touch routing off" : "Turn touch routing on";
    }

    // The X button hides the window instead of quitting, so the app keeps running in the tray.
    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            Hide();
        }
        base.OnFormClosing(e);
    }
}
