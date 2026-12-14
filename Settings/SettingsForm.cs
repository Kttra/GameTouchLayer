using System.Diagnostics;
using GameTouchLayer.Native;

namespace GameTouchLayer.Settings;

/// <summary>Dialog for editing the GameTouchLayer settings.</summary>
sealed class SettingsForm : Form
{
    // ---- games ----
    readonly ListBox _list = new()
    {
        Dock = DockStyle.Fill,
        IntegralHeight = false,
        SelectionMode = SelectionMode.MultiExtended
    };
    readonly TextBox _input = new()
    {
        Dock = DockStyle.Fill,
        PlaceholderText = "Process name, e.g. P5X (no .exe)"
    };
    readonly ComboBox _running = new() { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
    bool _refreshing;

    // ---- defaults + per-game settings ----
    readonly ProfileEditor _defaults = new() { Dock = DockStyle.Fill };
    readonly ProfileEditor _gameEditor = new() { Dock = DockStyle.Fill, Enabled = false };
    readonly CheckBox _customize = new()
    {
        Text = "Use custom settings for this game",
        AutoSize = true,
        Enabled = false
    };
    readonly Label _gameHeader = Header("Game settings");
    readonly Dictionary<string, GameProfile> _overrides;
    string? _currentGame;          // the game whose settings are shown in _gameEditor
    bool _suspendSelection;        // true while the list is being changed in bulk
    bool _loading;                 // true while the per-game controls are being filled in

    // ---- general ----
    readonly CheckBox _startWithWindows = new() { Text = "Start with Windows", AutoSize = true };
    readonly CheckBox _runAsAdmin = new() { Text = "Always run as administrator", AutoSize = true };
    readonly CheckBox _startMinimized = new() { Text = "Start minimized to the tray", AutoSize = true };
    readonly CheckBox _alwaysOnTop = new() { Text = "Always on top", AutoSize = true };
    readonly HotkeyBox _hotkey = new() { Width = 220 };
    readonly NumericUpDown _opacity = new()
    {
        Minimum = 0,
        Maximum = 100,
        DecimalPlaces = 1,
        Increment = 1,
        Width = 70
    };
    readonly ComboBox _appNamePosition = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 160 };
    readonly NumericUpDown _labelOpacity = new()
    {
        Minimum = 0,
        Maximum = 100,
        Increment = 5,
        Width = 60
    };
    readonly ComboBox _toggleButtonPosition = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 160 };
    readonly NumericUpDown _toggleOpacity = new()
    {
        Minimum = AppSettings.MinToggleButtonOpacity,
        Maximum = 100,
        Increment = 5,
        Width = 60
    };

    /// <summary>Raised when Apply is clicked. The handler should call <see cref="ApplyTo"/> and save; the dialog stays open.</summary>
    public event Action<SettingsForm>? ApplyRequested;

    public SettingsForm(AppSettings current)
    {
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;

        Text = "GameTouchLayer - Settings";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        TopMost = current.MainWindowAlwaysOnTop; // follows the "Always on top" setting (also applies to the main window)
        ClientSize = new Size(860, 725);
        Padding = new Padding(12);

        _overrides = current.GameOverrides.ToDictionary(
            kv => kv.Key, kv => kv.Value.Clone(), StringComparer.OrdinalIgnoreCase);

        foreach (var name in AppSettings.Clean(current.Processes)) _list.Items.Add(name);
        _defaults.Value = current.DefaultProfile();
        _gameEditor.Value = current.DefaultProfile();
        _gameHeader.Text = NoGameText;

        _startWithWindows.Checked = current.StartWithWindows;
        _runAsAdmin.Checked = current.RunAsAdministrator;
        _startMinimized.Checked = current.StartMinimized;
        _alwaysOnTop.Checked = current.MainWindowAlwaysOnTop;
        _alwaysOnTop.CheckedChanged += (_, _) => TopMost = _alwaysOnTop.Checked; // this dialog follows it immediately
        _hotkey.Value = Hotkey.TryParse(current.ToggleHotkey, out var hk) ? hk : null;
        _opacity.Value = (decimal)AppSettings.ClampPercent(current.OverlayOpacityPercent);
        // Order must match the ScreenCorner enum values.
        _appNamePosition.Items.AddRange(CornerChoices);
        _appNamePosition.SelectedIndex = Math.Clamp((int)current.AppNamePosition, 0, _appNamePosition.Items.Count - 1);
        _labelOpacity.Value = AppSettings.ClampBoxOpacity(current.AppNameBoxOpacityPercent);
        _toggleButtonPosition.Items.AddRange(CornerChoices);
        _toggleButtonPosition.SelectedIndex = Math.Clamp((int)current.ToggleButtonPosition, 0, _toggleButtonPosition.Items.Count - 1);
        _toggleOpacity.Value = AppSettings.ClampToggleOpacity(current.ToggleButtonOpacityPercent);

        var add = new Button { Text = "Add", AutoSize = true };
        add.Click += (_, _) => AddName(_input.Text);

        var remove = new Button { Text = "Remove selected", AutoSize = true };
        remove.Click += (_, _) => RemoveSelected();

        var clearHotkey = new Button { Text = "Clear", AutoSize = true };
        clearHotkey.Click += (_, _) => _hotkey.Value = null;

        var save = new Button { Text = "Save", DialogResult = DialogResult.OK, AutoSize = true };
        var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, AutoSize = true };
        var apply = new Button { Text = "Apply", AutoSize = true };
        apply.Click += (_, _) => ApplyRequested?.Invoke(this);

        AcceptButton = add;   // Enter adds the typed name
        CancelButton = cancel;

        _list.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Delete)
            {
                RemoveSelected();
                e.Handled = true;
            }
        };
        _list.SelectedIndexChanged += (_, _) => OnSelectionChanged();
        _customize.CheckedChanged += (_, _) => OnCustomizeChanged();

        _running.DropDown += (_, _) => RefreshRunning();
        _running.SelectedIndexChanged += (_, _) =>
        {
            if (_refreshing || _running.SelectedIndex <= 0)
            {
                return;
            }
            AddName(_running.SelectedItem?.ToString());
            _refreshing = true;
            _running.SelectedIndex = 0;
            _refreshing = false;
        };
        RefreshRunning();

        // ---- left column: the list of games ----
        var addRow = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2 };
        addRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        addRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        addRow.Controls.Add(_input, 0, 0);
        addRow.Controls.Add(add, 1, 0);

        var removeRow = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
        removeRow.Controls.Add(remove);

        var gamesCol = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 7,
            Margin = new Padding(0, 0, 14, 0)
        };
        gamesCol.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        gamesCol.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        gamesCol.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        for (int i = 0; i < 5; i++) gamesCol.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        gamesCol.Controls.Add(Header("Games (the overlay is active while one is in front)"), 0, 0);
        gamesCol.Controls.Add(_list, 0, 1);
        gamesCol.Controls.Add(removeRow, 0, 2);
        gamesCol.Controls.Add(new Label { Text = "Add by name:", AutoSize = true, Margin = new Padding(0, 10, 0, 2) }, 0, 3);
        gamesCol.Controls.Add(addRow, 0, 4);
        gamesCol.Controls.Add(new Label { Text = "Or pick a running app:", AutoSize = true, Margin = new Padding(0, 10, 0, 2) }, 0, 5);
        gamesCol.Controls.Add(_running, 0, 6);

        // ---- right column: defaults and per-game settings ----
        var profilesCol = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 6 };
        profilesCol.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (int i = 0; i < 5; i++) profilesCol.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        profilesCol.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        profilesCol.Controls.Add(Header("Defaults (all games)"), 0, 0);
        profilesCol.Controls.Add(_defaults, 0, 1);
        profilesCol.Controls.Add(_gameHeader, 0, 2);
        profilesCol.Controls.Add(_customize, 0, 3);
        profilesCol.Controls.Add(_gameEditor, 0, 4);

        var main = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
        main.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 44));
        main.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 56));
        main.Controls.Add(gamesCol, 0, 0);
        main.Controls.Add(profilesCol, 1, 0);

        // ---- general section ----
        var hotkeyRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
        hotkeyRow.Controls.Add(_hotkey);
        hotkeyRow.Controls.Add(clearHotkey);
        hotkeyRow.Controls.Add(new Label
        {
            Text = "Plain keys or key combination",
            AutoSize = true,
            ForeColor = Color.Gray,
            Margin = new Padding(8, 6, 0, 0)
        });

        var opacityRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
        opacityRow.Controls.Add(_opacity);
        opacityRow.Controls.Add(new Label
        {
            Text = "0 = invisible (kept at a tiny minimum alpha so it can still receive touch)",
            AutoSize = true,
            ForeColor = Color.Gray,
            Margin = new Padding(8, 6, 0, 0)
        });

        var startupRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
        startupRow.Controls.Add(_startWithWindows);
        startupRow.Controls.Add(_runAsAdmin);
        _runAsAdmin.Margin = new Padding(24, 3, 3, 3);
        startupRow.Controls.Add(_startMinimized);
        _startMinimized.Margin = new Padding(24, 3, 3, 3);
        startupRow.Controls.Add(_alwaysOnTop);
        _alwaysOnTop.Margin = new Padding(24, 3, 3, 3);

        var toggleRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
        toggleRow.Controls.Add(_toggleButtonPosition);
        toggleRow.Controls.Add(new Label
        {
            Text = "Toggle Opacity (%):",
            AutoSize = true,
            Margin = new Padding(12, 6, 3, 0)
        });
        toggleRow.Controls.Add(_toggleOpacity);
        toggleRow.Controls.Add(new Label
        {
            Text = "Tap it in-game to turn touch on or off",
            AutoSize = true,
            ForeColor = Color.Gray,
            Margin = new Padding(8, 6, 0, 0)
        });

        var labelRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
        labelRow.Controls.Add(_appNamePosition);
        labelRow.Controls.Add(new Label
        {
            Text = "Box opacity (%):",
            AutoSize = true,
            Margin = new Padding(12, 6, 3, 0)
        });
        labelRow.Controls.Add(_labelOpacity);
        labelRow.Controls.Add(new Label
        {
            Text = "the black box behind the text",
            AutoSize = true,
            ForeColor = Color.Gray,
            Margin = new Padding(8, 6, 0, 0)
        });

        var general = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            ColumnCount = 2,
            Margin = new Padding(0, 12, 0, 0)
        };
        general.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        general.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        var generalHeader = Header("General");
        general.Controls.Add(generalHeader, 0, 0);
        general.SetColumnSpan(generalHeader, 2);
        general.Controls.Add(startupRow, 0, 1);
        general.SetColumnSpan(startupRow, 2);
        general.Controls.Add(RowLabel("Toggle Enabled hotkey:"), 0, 2);
        general.Controls.Add(hotkeyRow, 1, 2);
        general.Controls.Add(RowLabel("Overlay opacity (%):"), 0, 3);
        general.Controls.Add(opacityRow, 1, 3);
        general.Controls.Add(RowLabel("Enable toggle button:"), 0, 4);
        general.Controls.Add(toggleRow, 1, 4);
        general.Controls.Add(RowLabel("Show active app label:"), 0, 5);
        general.Controls.Add(labelRow, 1, 5);

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            FlowDirection = FlowDirection.RightToLeft,
            Margin = new Padding(0, 12, 0, 0)
        };
        buttons.Controls.Add(cancel);
        buttons.Controls.Add(save);
        buttons.Controls.Add(apply); // leftmost of the three (the panel fills from the right)

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.Controls.Add(main, 0, 0);
        root.Controls.Add(general, 0, 1);
        root.Controls.Add(buttons, 0, 2);

        Controls.Add(root);
    }

    const string NoGameText = "Select a game in the list to customize it";

    // Dropdown entries for the corner settings. Order must match the ScreenCorner enum (None is shown as "Hidden").
    static readonly object[] CornerChoices = ["Hidden", "Top left", "Top right", "Bottom left", "Bottom right"];

    static Label Header(string text) => new()
    {
        Text = text,
        AutoSize = true,
        Font = new Font(DefaultFont, FontStyle.Bold),
        Margin = new Padding(0, 10, 0, 4)
    };

    static Label RowLabel(string text) => new()
    {
        Text = text,
        AutoSize = true,
        Anchor = AnchorStyles.Left,
        Margin = new Padding(0, 0, 10, 0)
    };

    /// <summary>Shows <paramref name="hotkey"/> in the toggle hotkey box (used to put the previous one back when Windows rejects a new one).</summary>
    public void ShowToggleHotkey(Hotkey? hotkey) => _hotkey.Value = hotkey;

    /// <summary>Copies the dialog's values into <paramref name="settings"/> (call after Apply or Save).</summary>
    public void ApplyTo(AppSettings settings)
    {
        CommitCurrentGame();

        settings.Processes = AppSettings.Clean(_list.Items.Cast<string>());

        var defaults = _defaults.Value;
        settings.Monitor = defaults.Monitor;
        settings.DragThresholdPixels = defaults.DragThresholdPixels;
        settings.RightClickGesture = defaults.RightClickGesture;
        settings.RightClickHoldMs = defaults.RightClickHoldMs;
        settings.ScrollGesture = defaults.ScrollGesture;
        settings.HideCursor = defaults.HideCursor;

        settings.GameOverrides = _overrides
            .Where(kv => settings.Processes.Contains(kv.Key, StringComparer.OrdinalIgnoreCase))
            .ToDictionary(kv => kv.Key, kv => kv.Value.Clone(), StringComparer.OrdinalIgnoreCase);

        settings.StartWithWindows = _startWithWindows.Checked;
        settings.RunAsAdministrator = _runAsAdmin.Checked;
        settings.StartMinimized = _startMinimized.Checked;
        settings.MainWindowAlwaysOnTop = _alwaysOnTop.Checked;
        settings.ToggleHotkey = _hotkey.Value is { } hk ? hk.ToString() : "";
        settings.OverlayOpacityPercent = (double)_opacity.Value;
        settings.AppNamePosition = (ScreenCorner)Math.Max(0, _appNamePosition.SelectedIndex);
        settings.AppNameBoxOpacityPercent = (int)_labelOpacity.Value;
        settings.ToggleButtonPosition = (ScreenCorner)Math.Max(0, _toggleButtonPosition.SelectedIndex);
        settings.ToggleButtonOpacityPercent = (int)_toggleOpacity.Value;
    }

    // ---- per-game settings ----

    // Stores whatever is in the per-game editor for the game it was showing.
    void CommitCurrentGame()
    {
        if (_currentGame == null)
        {
            return;
        }
        if (_customize.Checked) _overrides[_currentGame] = _gameEditor.Value;
        else _overrides.Remove(_currentGame);
    }

    void OnSelectionChanged()
    {
        if (_suspendSelection)
        {
            return;
        }

        CommitCurrentGame();

        _loading = true;
        if (_list.SelectedIndices.Count == 1)
        {
            _currentGame = (string)_list.SelectedItem!;
            bool custom = _overrides.TryGetValue(_currentGame, out var profile);
            _customize.Checked = custom;
            _gameEditor.Value = custom ? profile!.Clone() : _defaults.Value;
            _gameHeader.Text = $"Settings for {_currentGame}";
            _customize.Enabled = true;
        }
        else
        {
            _currentGame = null;
            _customize.Checked = false;
            _gameHeader.Text = _list.SelectedIndices.Count > 1 ? "Select a single game to customize it" : NoGameText;
            _customize.Enabled = false;
        }
        _loading = false;

        _gameEditor.Enabled = _currentGame != null && _customize.Checked;
    }

    void OnCustomizeChanged()
    {
        if (_loading || _currentGame == null)
        {
            return;
        }

        // Start from the defaults the first time a game is customized; show the defaults again when it isn't.
        if (!_customize.Checked || !_overrides.ContainsKey(_currentGame))
            _gameEditor.Value = _defaults.Value;

        _gameEditor.Enabled = _customize.Checked;
    }

    // ---- games list ----

    void AddName(string? raw)
    {
        string name = AppSettings.Normalize(raw);
        if (name.Length == 0)
        {
            return;
        }

        if (AppSettings.IsOwnProcess(name))
        {
            MessageBox.Show(this,
                "GameTouchLayer can't be added as a game: its own windows would be treated as the game.",
                "GameTouchLayer", MessageBoxButtons.OK, MessageBoxIcon.Information);
            _input.Clear();
            _input.Focus();
            return;
        }

        int existing = _list.Items.Cast<string>()
            .ToList()
            .FindIndex(n => string.Equals(n, name, StringComparison.OrdinalIgnoreCase));
        if (existing >= 0)
        {
            _list.ClearSelected();
            _list.SelectedIndex = existing;
        }
        else
        {
            _list.Items.Add(name);
            _list.ClearSelected();
            _list.SelectedIndex = _list.Items.Count - 1;
        }
        _input.Clear();
        _input.Focus();
    }

    void RemoveSelected()
    {
        var indices = _list.SelectedIndices.Cast<int>().OrderByDescending(i => i).ToList();
        if (indices.Count == 0)
        {
            return;
        }

        // Drop the removed games' custom settings and don't write them back while the list changes.
        _suspendSelection = true;
        _currentGame = null;
        foreach (int i in indices)
        {
            _overrides.Remove((string)_list.Items[i]!);
            _list.Items.RemoveAt(i);
        }
        _suspendSelection = false;

        OnSelectionChanged();
    }

    void RefreshRunning()
    {
        _refreshing = true;
        _running.BeginUpdate();
        _running.Items.Clear();
        _running.Items.Add("(select to add)");

        var names = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in Process.GetProcesses())
        {
            try
            {
                if (p.MainWindowHandle != IntPtr.Zero && !AppSettings.IsOwnProcess(p.ProcessName)) names.Add(p.ProcessName);
            }
            catch { /* access denied / exited */ }
            finally { p.Dispose(); }
        }
        foreach (var n in names) _running.Items.Add(n);

        _running.SelectedIndex = 0;
        _running.EndUpdate();
        _refreshing = false;
    }
}
