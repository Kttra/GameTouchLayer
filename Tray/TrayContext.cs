using GameTouchLayer.Native;
using GameTouchLayer.Overlay;
using GameTouchLayer.Settings;
using System.Diagnostics;

namespace GameTouchLayer.Tray;

/// <summary>Tray icon + logic that shows the overlay only while the game is in the foreground.</summary>
sealed class TrayContext : ApplicationContext
{
    // Loaded in Program and saved back to %AppData%\GameTouchLayer\settings.json.
    readonly AppSettings _settings;
    bool _settingsOpen;
    string _activeProcess = ""; // last configured game seen in the foreground (for per-game settings and the app label)
    IntPtr _gameWindow;          // that game's window (for the "monitor the game is on" option)
    bool _gameInForeground;      // a configured game is in front right now (whether or not routing is enabled)

    const int StackGap = 6;      // space between the toggle button and the app label when they share a corner

    readonly NotifyIcon _tray;
    readonly ContextMenuStrip _menu;
    readonly ToolStripMenuItem _toggle;
    readonly HotkeyWindow _hotkey = new();
    readonly TouchOverlay _overlay = new();
    readonly AppLabel _appLabel = new();
    readonly ToggleButton _toggleButton = new();
    readonly NotificationTag _notification = new();
    readonly MainForm _main = new();
    readonly Timer _poll = new() { Interval = 300 };
    bool _enabled = true;
    bool _hotkeyNotifyPending; // set by the hotkey so only it gets a toast; manual toggles stay quiet
    Hotkey? _registeredHotkey; // the hotkey Windows actually accepted (null = none registered)
    Hotkey? _warnedHotkey;     // last hotkey we showed a "couldn't register" popup for, so Apply doesn't nag repeatedly

    public TrayContext(AppSettings settings)
    {
        _settings = settings;

        _toggle = new ToolStripMenuItem("Enabled") { Checked = true, CheckOnClick = true };
        _toggle.CheckedChanged += (_, _) =>
        {
            _enabled = _toggle.Checked;
            bool notify = _hotkeyNotifyPending; // only the hotkey gets a toast
            _hotkeyNotifyPending = false;       // clear first so it can't stick for the next manual toggle
            _main.SetRoutingState(_enabled);
            _toggleButton.SetState(_enabled); // update the on-screen button now, not on the next 300 ms poll
            if (notify)
            {
                ShowToggleNotification(_enabled);
            }
        };
        var showItem = new ToolStripMenuItem("Show");
        showItem.Click += (_, _) => ShowMainWindow();
        var settingsItem = new ToolStripMenuItem("Settings");
        settingsItem.Click += (_, _) => OpenSettings();
        var exit = new ToolStripMenuItem("Exit");
        exit.Click += (_, _) => ExitThread();

        _menu = new ContextMenuStrip
        {
            Renderer = new DarkMenuRenderer(),
            BackColor = Color.FromArgb(32, 32, 32),
            ForeColor = Color.White
        };
        _menu.Items.AddRange([showItem, _toggle, settingsItem, exit]);

        _tray = new NotifyIcon
        {
            Icon = SystemIcons.Application,
            Text = Elevation.IsElevated() ? "GameTouchLayer (administrator)" : "GameTouchLayer",
            ContextMenuStrip = _menu,
            Visible = true
        };

        _tray.DoubleClick += (_, _) => ShowMainWindow();
        _main.ToggleRequested += () => _toggle.Checked = !_toggle.Checked; // CheckedChanged updates _enabled
        _main.SettingsRequested += OpenSettings;
        _main.ExitRequested += ExitThread;

        _toggleButton.Clicked += () =>
        {
            _toggle.Checked = !_toggle.Checked; // CheckedChanged updates _enabled and the button; no toast for manual toggles
        };

        _hotkey.Pressed += OnHotkeyPressed;
        ApplyHotkey();
        if (_settings.StartWithWindows)
        {
            StartupRegistration.Apply(true); // keeps the registered path current if the exe moved
        }

        _toggleButton.SetOpacityPercent(_settings.ToggleButtonOpacityPercent);
        _appLabel.SetBoxOpacityPercent(_settings.AppNameBoxOpacityPercent);
        _poll.Tick += (_, _) => UpdateOverlay();
        _overlay.ApplySettings(_settings);
        _poll.Start();

        // Some launchers (Winhanced) only notice the app if it has a window, so this can be turned on in Settings.
        _main.SetAlwaysOnTop(_settings.MainWindowAlwaysOnTop);
        if (!_settings.StartMinimized)
        {
            ShowMainWindow();
        }

        // The settings file existed but couldn't be read (it was set aside and defaults are in use).
        if (AppSettings.LoadProblem is { } problem)
        {
            MessageBox.Show(problem, "GameTouchLayer", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    // Brings up the small main window (created hidden; shown at launch only if "Start minimized" is off).
    void ShowMainWindow()
    {
        if (!_main.Visible)
        {
            _main.Show();
        }

        if (_main.WindowState == FormWindowState.Minimized)
        {
            _main.WindowState = FormWindowState.Normal;
        }

        _main.Activate();
    }

    // ---- settings dialog ----

    void OpenSettings()
    {
        if (_settingsOpen)
        {
            return;
        }

        _settingsOpen = true;
        try
        {
            using var dlg = new SettingsForm(_settings);
            dlg.ApplyRequested += ApplyFrom; // Apply: keep the dialog open
            if (dlg.ShowDialog() != DialogResult.OK)
            {
                return;
            }

            ApplyFrom(dlg);                  // Save
        }
        finally
        {
            _settingsOpen = false;
        }
    }

    // Takes the dialog's values, saves them and puts them into effect. Used by both Apply and Save.
    void ApplyFrom(SettingsForm dlg)
    {
        bool wasRunAsAdministrator = _settings.RunAsAdministrator;

        dlg.ApplyTo(_settings);
        _settings.Save();
        _overlay.ApplySettings(_settings);
        ApplyHotkey(dlg.Visible ? dlg : null); // anchor the popup to the dialog when it's still open
        ApplyStartWithWindows();
        _toggleButton.SetOpacityPercent(_settings.ToggleButtonOpacityPercent);
        _appLabel.SetBoxOpacityPercent(_settings.AppNameBoxOpacityPercent);

        _main.SetAlwaysOnTop(_settings.MainWindowAlwaysOnTop);

        // Only ask about restarting when the option was just switched on.
        if (_settings.RunAsAdministrator && !wasRunAsAdministrator)
        {
            ApplyRunAsAdministrator(dlg.Visible ? dlg : null);
        }
    }

    // ---- run as administrator ----

    // The setting takes effect by restarting elevated. Turning it off just stops asking on the next launch.
    void ApplyRunAsAdministrator(IWin32Window? owner)
    {
        if (!_settings.RunAsAdministrator || Elevation.IsElevated())
        {
            return;
        }

        var answer = MessageBox.Show(
            owner,
            "GameTouchLayer needs to restart to run as administrator. Restart now?",
            "GameTouchLayer", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (answer != DialogResult.Yes)
        {
            return;
        }

        if (Elevation.RelaunchElevated())
        {
            ExitThread(); // the new copy waits for this one to finish
        }
        else
        {
            _tray.ShowBalloonTip(5000, "GameTouchLayer",
                "Couldn't restart as administrator. The prompt may have been declined, or you're running through dotnet run instead of the built GameTouchLayer.exe.",
                ToolTipIcon.Warning);
        }
    }

    // ---- global hotkey ----

    void OnHotkeyPressed()
    {
        _hotkeyNotifyPending = true; // CheckedChanged shows the toast only for this path
        try
        {
            _toggle.Checked = !_toggle.Checked; // CheckedChanged updates _enabled and the button
        }
        finally
        {
            _hotkeyNotifyPending = false;
        }
    }

    // Toast in the top-right of the cursor's monitor. Shown only for the hotkey, and only when the
    // toggle button isn't already showing the state.
    void ShowToggleNotification(bool enabled)
    {
        if (_toggleButton.Visible)
        {
            return; // the toggle button is already showing the state on screen
        }

        var screen = Screen.FromPoint(Cursor.Position).Bounds; // the monitor the cursor is on
        _notification.ShowState(enabled, screen, ScreenCorner.TopRight);
    }

    void ApplyHotkey(SettingsForm? dlg = null)
    {
        Hotkey? wanted = Hotkey.TryParse(_settings.ToggleHotkey, out var parsed) ? parsed : null;
        if (wanted == _registeredHotkey)
        {
            return; // already in place: nothing to redo (and nothing to warn about again)
        }

        if (_hotkey.Register(wanted))
        {
            _registeredHotkey = wanted;
            _warnedHotkey = null;
            return;
        }

        // Windows refused it. Register() dropped the old one first, so put it back rather than leave no hotkey at all.
        _hotkey.Register(_registeredHotkey);

        // Keep the saved setting and the dialog's box in step with what is really active.
        if (_registeredHotkey is { } previous)
        {
            _settings.ToggleHotkey = previous.ToString();
            _settings.Save();
            dlg?.ShowToggleHotkey(previous);
        }

        if (wanted == _warnedHotkey)
        {
            return; // already told the user about this one
        }

        _warnedHotkey = wanted;

        // A failed registration is easy to miss otherwise (e.g. a balloon tip), so use a popup.
        string outcome = _registeredHotkey is { } kept
            ? $"Your previous hotkey ({kept}) is still active."
            : "No hotkey is active.";
        MessageBox.Show(dlg,
            $"Couldn't register the hotkey {wanted}.\n\n" +
            "Windows rejected it. Another app may already be using that combination, " +
            "or Windows reserves it (many Win+key combinations are reserved by the system).\n\n" +
            outcome,
            "GameTouchLayer", MessageBoxButtons.OK, MessageBoxIcon.Warning);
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

    // ---- overlay and on-screen helpers ----

    void UpdateOverlay()
    {
        _gameInForeground = IsTargetForeground();
        UpdateOverlayCore();
        // Hide the system pointer while the overlay is up (it steps aside during touches).
        CursorHider.Set(_overlay.Visible && _overlay.HideCursor);
        UpdateAppLabel();
        UpdateToggleButton();
        if (_notification.Visible)
        {
            _notification.Raise(); // the overlay may have just been shown above it
        }
    }

    // The app label shows whenever a configured game is in front (even while routing is off) unless its setting is Hidden.
    bool AppLabelWanted => _gameInForeground && _settings.AppNamePosition != ScreenCorner.None;

    // Shown whenever a configured game is in front, even while routing is off, unless Hidden.
    bool ToggleWanted => _gameInForeground && _settings.ToggleButtonPosition != ScreenCorner.None;

    // Both in the same corner: the label goes above the button.
    bool Stacked => AppLabelWanted && ToggleWanted && _settings.AppNamePosition == _settings.ToggleButtonPosition;

    // App label: shows the app name plus the configured game currently being bridged.
    void UpdateAppLabel()
    {
        if (AppLabelWanted)
        {
            var position = _settings.AppNamePosition;
            string text = _activeProcess.Length > 0 ? $"GameTouchLayer: {_activeProcess}" : "GameTouchLayer";
            var screen = ResolveScreen(_settings.ResolveProfile(_activeProcess).Monitor);

            // When stacked at the bottom the label goes above the button; at the top the button moves below it.
            int offset = Stacked && CornerLayout.IsBottom(position) ? _toggleButton.Height + StackGap : 0;
            _appLabel.ShowAtCorner(text, screen.Bounds, position, offset);
            _appLabel.Raise(); // keep it above the overlay, which may have been shown after it
        }
        else if (_appLabel.Visible)
        {
            _appLabel.Hide();
        }
    }

    void UpdateToggleButton()
    {
        if (!ToggleWanted)
        {
            if (_toggleButton.Visible)
            {
                _toggleButton.Hide();
            }

            return;
        }

        var position = _settings.ToggleButtonPosition;
        var screen = ResolveScreen(_settings.ResolveProfile(_activeProcess).Monitor);
        int offset = Stacked && CornerLayout.IsTop(position) ? _appLabel.Height + StackGap : 0;

        _toggleButton.SetState(_enabled);
        _toggleButton.ShowAtCorner(screen.Bounds, position, offset);
        _toggleButton.Raise(); // keep it above the overlay, which may have been shown after it
    }

    // Which monitor the overlay should cover, per a monitor setting. Falls back to the primary.
    Screen ResolveScreen(string monitor)
    {
        if (string.Equals(monitor, AppSettings.MonitorGame, StringComparison.OrdinalIgnoreCase))
        {
            if (_gameWindow != IntPtr.Zero)
            {
                return Screen.FromHandle(_gameWindow);
            }
        }
        else if (!string.IsNullOrWhiteSpace(monitor)
                 && !string.Equals(monitor, AppSettings.MonitorPrimary, StringComparison.OrdinalIgnoreCase))
        {
            var match = Screen.AllScreens.FirstOrDefault(
                s => string.Equals(s.DeviceName, monitor, StringComparison.OrdinalIgnoreCase));
            if (match != null)
            {
                return match;
            }
        }

        return Screen.PrimaryScreen ?? Screen.AllScreens[0];
    }

    void UpdateOverlayCore()
    {
        bool want = _enabled && _gameInForeground;
        var profile = _settings.ResolveProfile(want ? _activeProcess : null); // the game's own settings, or the defaults
        _overlay.HideCursor = profile.HideCursor;

        if (want && !_overlay.Visible)
        {
            _overlay.Gestures = GestureOptions.From(profile);
            _overlay.Bounds = ResolveScreen(profile.Monitor).Bounds;
            _overlay.Show(); // WS_EX_NOACTIVATE: does not steal focus from the game
        }
        else if (want && _overlay.Visible && !_overlay.TouchActive)
        {
            // Follow the game window / settings if the target monitor or gesture options change while the overlay is up.
            _overlay.Gestures = GestureOptions.From(profile);
            var b = ResolveScreen(profile.Monitor).Bounds;
            if (_overlay.Bounds != b)
            {
                _overlay.Bounds = b;
            }
        }
        else if (!want && _overlay.Visible && !_overlay.TouchActive)
        {
            _overlay.Hide();
        }
    }

    // Cache the process lookup; the foreground window rarely changes between polls.
    IntPtr _lastForegroundWindow;
    uint _lastForegroundPid;
    string _lastForegroundName = "";

    bool IsTargetForeground()
    {
        IntPtr h = NativeMethods.GetForegroundWindow();
        if (h == IntPtr.Zero)
        {
            return false;
        }

        NativeMethods.GetWindowThreadProcessId(h, out uint pid);

        // A new process gets a new window handle, so the (handle, pid) pair also guards against a reused pid.
        string name;
        if (h == _lastForegroundWindow && pid == _lastForegroundPid)
        {
            name = _lastForegroundName;
        }
        else
        {
            try
            {
                using var p = Process.GetProcessById((int)pid);
                name = p.ProcessName;
            }
            catch
            {
                return false; // the process exited or can't be queried
            }

            _lastForegroundWindow = h;
            _lastForegroundPid = pid;
            _lastForegroundName = name;
        }

        bool match = _settings.Processes.Contains(name, StringComparer.OrdinalIgnoreCase);
        if (match)
        {
            _activeProcess = name;
            _gameWindow = h;
        }

        return match;
    }

    protected override void ExitThreadCore()
    {
        _poll.Stop();
        CursorHider.Restore();
        _hotkey.Dispose();
        _tray.Visible = false;
        _tray.Dispose();
        _menu.Dispose();
        _toggleButton.Dispose();
        _notification.Dispose();
        _main.Dispose();
        _appLabel.Dispose();
        _overlay.Dispose();
        base.ExitThreadCore();
    }
}
