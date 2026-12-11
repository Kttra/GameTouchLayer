using System.Diagnostics;

namespace GameTouchLayer;

/// <summary>Dialog for editing the touch bridge settings.</summary>
sealed class SettingsForm : Form
{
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
    readonly NumericUpDown _opacity = new()
    {
        Minimum = 0,
        Maximum = 100,
        DecimalPlaces = 1,
        Increment = 1,
        Width = 70
    };
    readonly ComboBox _appNamePosition = new() { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
    bool _refreshing;
    readonly ComboBox _monitor = new() { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };

    public SettingsForm(AppSettings current)
    {
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;

        Text = "GameTouchLayer - Settings";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        TopMost = true; // opened from the tray; make sure it isn't hidden behind the game
        ClientSize = new Size(400, 630);
        Padding = new Padding(12);

        foreach (var name in AppSettings.Clean(current.Processes)) _list.Items.Add(name);
        _opacity.Value = (decimal)AppSettings.ClampPercent(current.OverlayOpacityPercent);
        // Order must match the BadgePosition enum values.
        _appNamePosition.Items.AddRange(new object[] { "None", "Top left", "Top right", "Bottom left", "Bottom right" });
        _appNamePosition.SelectedIndex = Math.Clamp((int)current.AppNamePosition, 0, _appNamePosition.Items.Count - 1);
        PopulateMonitors(current.Monitor);

        var add = new Button { Text = "Add", AutoSize = true };
        add.Click += (_, _) => AddName(_input.Text);

        var remove = new Button { Text = "Remove selected", AutoSize = true };
        remove.Click += (_, _) => RemoveSelected();

        var save = new Button { Text = "Save", DialogResult = DialogResult.OK, AutoSize = true };
        var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, AutoSize = true };

        AcceptButton = add;   // Enter adds the typed name
        CancelButton = cancel;

        _list.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Delete) { RemoveSelected(); e.Handled = true; }
        };

        _running.DropDown += (_, _) => RefreshRunning();
        _running.SelectedIndexChanged += (_, _) =>
        {
            if (_refreshing || _running.SelectedIndex <= 0) return;
            AddName(_running.SelectedItem?.ToString());
            _refreshing = true;
            _running.SelectedIndex = 0;
            _refreshing = false;
        };
        RefreshRunning();

        var addRow = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2 };
        addRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        addRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        addRow.Controls.Add(_input, 0, 0);
        addRow.Controls.Add(add, 1, 0);

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            FlowDirection = FlowDirection.RightToLeft,
            Margin = new Padding(0, 12, 0, 0)
        };
        buttons.Controls.Add(cancel);
        buttons.Controls.Add(save);

        var removeRow = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
        removeRow.Controls.Add(remove);

        var opacityRow = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
        opacityRow.Controls.Add(new Label
        {
            Text = "Overlay opacity (%):",
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, 6, 6, 0)
        });
        opacityRow.Controls.Add(_opacity);

        var opacityNote = new Label
        {
            Text = "0 = invisible. The overlay is kept at a tiny minimum alpha so it can still receive touch.",
            AutoSize = true,
            MaximumSize = new Size(380, 0),
            ForeColor = Color.Gray,
            Margin = new Padding(0, 2, 0, 0)
        };

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 13 };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        for (int i = 0; i < 11; i++) root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        root.Controls.Add(new Label
        {
            Text = "The touch overlay is active while one of these is the foreground app:",
            AutoSize = true,
            MaximumSize = new Size(380, 0),
            Margin = new Padding(0, 0, 0, 6)
        }, 0, 0);
        root.Controls.Add(_list, 0, 1);
        root.Controls.Add(removeRow, 0, 2);
        root.Controls.Add(new Label { Text = "Add by name:", AutoSize = true, Margin = new Padding(0, 10, 0, 2) }, 0, 3);
        root.Controls.Add(addRow, 0, 4);
        root.Controls.Add(new Label { Text = "Or pick a running app:", AutoSize = true, Margin = new Padding(0, 10, 0, 2) }, 0, 5);
        root.Controls.Add(_running, 0, 6);
        root.Controls.Add(opacityRow, 0, 7);
        root.Controls.Add(opacityNote, 0, 8);
        root.Controls.Add(new Label { Text = "Overlay monitor:", AutoSize = true, Margin = new Padding(0, 10, 0, 2) }, 0, 9);
        root.Controls.Add(_monitor, 0, 10);
        root.Controls.Add(new Label
        {
            Text = "Show active app label:",
            AutoSize = true,
            Margin = new Padding(0, 10, 0, 2)
        }, 0, 11);
        root.Controls.Add(_appNamePosition, 0, 12);

        var outer = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
        outer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        outer.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        outer.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        outer.Controls.Add(root, 0, 0);
        outer.Controls.Add(buttons, 0, 1);

        Controls.Add(outer);
    }

    /// <summary>Copies the dialog's values into <paramref name="settings"/> (call after OK).</summary>
    public void ApplyTo(AppSettings settings)
    {
        settings.Processes = AppSettings.Clean(_list.Items.Cast<string>());
        settings.OverlayOpacityPercent = (double)_opacity.Value;
        settings.AppNamePosition = (BadgePosition)Math.Max(0, _appNamePosition.SelectedIndex);
        settings.Monitor = (_monitor.SelectedItem as MonitorChoice)?.Value ?? AppSettings.MonitorGame;
    }

    sealed record MonitorChoice(string Label, string Value)
    {
        public override string ToString() => Label;
    }

    void PopulateMonitors(string? saved)
    {
        saved = string.IsNullOrWhiteSpace(saved) ? AppSettings.MonitorGame : saved;

        var choices = new List<MonitorChoice>
        {
            new("Monitor the game is on (default)", AppSettings.MonitorGame),
            new("Primary monitor", AppSettings.MonitorPrimary)
        };
        foreach (var s in Screen.AllScreens)
        {
            string name = s.DeviceName.TrimStart('\\', '.');
            string label = $"{name}: {s.Bounds.Width}x{s.Bounds.Height}" + (s.Primary ? " (primary)" : "");
            choices.Add(new MonitorChoice(label, s.DeviceName));
        }
        if (!choices.Any(c => string.Equals(c.Value, saved, StringComparison.OrdinalIgnoreCase)))
            choices.Add(new MonitorChoice($"{saved.TrimStart('\\', '.')} (not connected)", saved));

        _monitor.Items.AddRange(choices.ToArray());
        _monitor.SelectedIndex = choices.FindIndex(
            c => string.Equals(c.Value, saved, StringComparison.OrdinalIgnoreCase));
    }

    void AddName(string? raw)
    {
        string name = AppSettings.Normalize(raw);
        if (name.Length == 0) return;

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
        foreach (int i in indices) _list.Items.RemoveAt(i);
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
                if (p.MainWindowHandle != IntPtr.Zero) names.Add(p.ProcessName);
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
