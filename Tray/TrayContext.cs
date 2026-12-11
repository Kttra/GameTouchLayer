using System.Diagnostics;

namespace GameTouchLayer;

/// <summary>Tray icon + logic that shows the overlay only while the game is in the foreground.</summary>
sealed class TrayContext : ApplicationContext
{
    // Process names (no .exe) that get the touch bridge. Loaded from / saved to
    // %AppData%\GameTouchLayer\settings.json and editable via the tray menu's Settings item.
    readonly AppSettings _settings = AppSettings.Load();
    bool _settingsOpen;
    string _activeProcess = ""; // last configured game seen in the foreground (for per-game settings and the debug badge)
    IntPtr _gameWindow;          // that game's window (for the "monitor the game is on" option)

    readonly NotifyIcon _tray;
    readonly ToolStripMenuItem _toggle;
    readonly HotkeyWindow _hotkey = new();
    readonly Overlay _overlay = new();
    readonly DebugBadge _badge = new();
    readonly System.Windows.Forms.Timer _poll = new() { Interval = 300 };
    bool _enabled = true;

    public TrayContext()
    {
        _toggle = new ToolStripMenuItem("Enabled") { Checked = true, CheckOnClick = true };
        _toggle.CheckedChanged += (_, _) => _enabled = _toggle.Checked;
        var settingsItem = new ToolStripMenuItem("Settings");
        settingsItem.Click += (_, _) => OpenSettings();
        var exit = new ToolStripMenuItem("Exit");
        exit.Click += (_, _) => ExitThread();

        var menu = new ContextMenuStrip
        {
            Renderer = new DarkMenuRenderer(),
            BackColor = Color.FromArgb(32, 32, 32),
            ForeColor = Color.White
        };
        menu.Items.AddRange([_toggle, settingsItem, exit]);

        _tray = new NotifyIcon
        {
            Icon = SystemIcons.Application,
            Text = "GameTouchLayer",
            ContextMenuStrip = menu,
            Visible = true
        };

        _hotkey.Pressed += OnHotkeyPressed;
        ApplyHotkey();
        if (_settings.StartWithWindows) StartupRegistration.Apply(true); // keeps the registered path current if the exe moved

        _poll.Tick += (_, _) => UpdateOverlay();
        _overlay.ApplySettings(_settings);
        _poll.Start();
    }

    void OpenSettings()
    {
        if (_settingsOpen) return;
        _settingsOpen = true;
        try
        {
            using var dlg = new SettingsForm(_settings);
            if (dlg.ShowDialog() != DialogResult.OK) return;
            dlg.ApplyTo(_settings);
            _settings.Save();
            _overlay.ApplySettings(_settings);
            ApplyHotkey();
            ApplyStartWithWindows();
        }
        finally { _settingsOpen = false; }
    }

    // ---- global hotkey ----

    void OnHotkeyPressed()
    {
        _toggle.Checked = !_toggle.Checked; // CheckedChanged updates _enabled
        _tray.ShowBalloonTip(1000, "GameTouchLayer", _toggle.Checked ? "Enabled" : "Disabled", ToolTipIcon.Info);
    }

    void ApplyHotkey()
    {
        Hotkey? hotkey = Hotkey.TryParse(_settings.ToggleHotkey, out var parsed) ? parsed : null;
        if (!_hotkey.Register(hotkey) && hotkey is { } failed)
        {
            _tray.ShowBalloonTip(4000, "GameTouchLayer",
                $"Couldn't register the hotkey {failed}. Another app may already be using it.",
                ToolTipIcon.Warning);
        }
    }

    // ---- start with Windows ----

    void ApplyStartWithWindows()
    {
        if (!StartupRegistration.Apply(_settings.StartWithWindows) && _settings.StartWithWindows)
        {
            _tray.ShowBalloonTip(5000, "GameTouchLayer",
                "Couldn't set \"Start with Windows\". This only works when running the built GameTouchLayer.exe.",
                ToolTipIcon.Warning);
        }
    }

    // ---- overlay ----

    void UpdateOverlay()
    {
        UpdateOverlayCore();
        UpdateBadge();
    }

    // Debug badge: only while the overlay is up and the setting is on.
    // Shows the app name plus the configured game currently being bridged.
    void UpdateBadge()
    {
        bool want = _overlay.Visible && _settings.AppNamePosition != BadgePosition.None;
        if (want)
        {
            string text = _activeProcess.Length > 0 ? $"GameTouchLayer: {_activeProcess}" : "GameTouchLayer";
            var screen = ResolveScreen(_settings.ResolveProfile(_activeProcess).Monitor);
            _badge.ShowAtCorner(text, screen.Bounds, _settings.AppNamePosition);
        }
        else if (_badge.Visible) _badge.Hide();
    }

    // Which monitor the overlay should cover, per a monitor setting. Falls back to the primary.
    Screen ResolveScreen(string monitor)
    {
        if (string.Equals(monitor, AppSettings.MonitorGame, StringComparison.OrdinalIgnoreCase))
        {
            if (_gameWindow != IntPtr.Zero) return Screen.FromHandle(_gameWindow);
        }
        else if (!string.IsNullOrWhiteSpace(monitor)
                 && !string.Equals(monitor, AppSettings.MonitorPrimary, StringComparison.OrdinalIgnoreCase))
        {
            var match = Screen.AllScreens.FirstOrDefault(
                s => string.Equals(s.DeviceName, monitor, StringComparison.OrdinalIgnoreCase));
            if (match != null) return match;
        }
        return Screen.PrimaryScreen ?? Screen.AllScreens[0];
    }

    void UpdateOverlayCore()
    {
        bool want = _enabled && IsTargetForeground();
        var profile = _settings.ResolveProfile(want ? _activeProcess : null); // the game's own settings, or the defaults
        _overlay.HideCursor = profile.HideCursor;

        if (want && !_overlay.Visible)
        {
            _overlay.Gestures = profile.ToGestureOptions();
            _overlay.Bounds = ResolveScreen(profile.Monitor).Bounds;
            _overlay.Show(); // WS_EX_NOACTIVATE: does not steal focus from the game
        }
        else if (want && _overlay.Visible && !_overlay.TouchActive)
        {
            // Follow the game window / settings if the target monitor or gesture options change while the overlay is up.
            _overlay.Gestures = profile.ToGestureOptions();
            var b = ResolveScreen(profile.Monitor).Bounds;
            if (_overlay.Bounds != b) _overlay.Bounds = b;
        }
        else if (!want && _overlay.Visible && !_overlay.TouchActive)
        {
            _overlay.Hide();
        }
    }

    bool IsTargetForeground()
    {
        IntPtr h = NativeMethods.GetForegroundWindow();
        if (h == IntPtr.Zero) return false;
        NativeMethods.GetWindowThreadProcessId(h, out uint pid);
        try
        {
            using var p = Process.GetProcessById((int)pid);
            string name = p.ProcessName;
            bool match = _settings.Processes.Contains(name, StringComparer.OrdinalIgnoreCase);
            if (match) { _activeProcess = name; _gameWindow = h; }
            return match;
        }
        catch { return false; }
    }

    protected override void ExitThreadCore()
    {
        _poll.Stop();
        _hotkey.Dispose();
        _tray.Visible = false;
        _tray.Dispose();
        _badge.Dispose();
        _overlay.Dispose();
        base.ExitThreadCore();
    }
}
