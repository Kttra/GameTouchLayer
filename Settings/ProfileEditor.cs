using System.ComponentModel;

namespace GameTouchLayer.Settings;

/// <summary>
/// Editor for one <see cref="GameProfile"/> (monitor, drag distance, gestures, cursor). Used both for the
/// defaults that apply to every game and for a single game's override.
/// </summary>
sealed class ProfileEditor : UserControl
{
    readonly ComboBox _monitor = new() { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
    readonly NumericUpDown _threshold = new()
    {
        Minimum = AppSettings.MinDragThreshold,
        Maximum = AppSettings.MaxDragThreshold,
        Increment = 2,
        Width = 70
    };
    readonly CheckBox _rightClick = new()
    {
        Text = "Right-click: hold still for",
        AutoSize = true,
        Anchor = AnchorStyles.Left
    };
    readonly NumericUpDown _holdMs = new()
    {
        Minimum = AppSettings.MinRightClickHoldMs,
        Maximum = AppSettings.MaxRightClickHoldMs,
        Increment = 50,
        Width = 70,
        Enabled = false
    };
    readonly CheckBox _scroll = new()
    {
        Text = "Scroll: drag with two fingers",
        AutoSize = true,
        MaximumSize = new Size(380, 0)
    };
    readonly CheckBox _hideCursor = new()
    {
        Text = "Hide the mouse cursor over the overlay",
        AutoSize = true,
        MaximumSize = new Size(380, 0),
        Checked = true
    };

    public ProfileEditor()
    {
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;

        // The hold time only matters while right-click is on.
        _rightClick.CheckedChanged += (_, _) => _holdMs.Enabled = _rightClick.Checked;

        var thresholdRow = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = false, Margin = new Padding(0, 4, 0, 0) };
        thresholdRow.Controls.Add(new Label
        {
            Text = "Tap vs. drag distance (px):",
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, 6, 6, 0)
        });
        thresholdRow.Controls.Add(_threshold);

        var rightClickRow = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = false, Margin = new Padding(0) };
        rightClickRow.Controls.Add(_rightClick);
        rightClickRow.Controls.Add(_holdMs);
        rightClickRow.Controls.Add(new Label
        {
            Text = "ms",
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(3, 6, 0, 0)
        });

        var layout = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 1 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.Controls.Add(new Label { Text = "Monitor:", AutoSize = true, Margin = new Padding(0, 0, 0, 2) }, 0, 0);
        layout.Controls.Add(_monitor, 0, 1);
        layout.Controls.Add(thresholdRow, 0, 2);
        layout.Controls.Add(rightClickRow, 0, 3);
        layout.Controls.Add(_scroll, 0, 4);
        layout.Controls.Add(_hideCursor, 0, 5);
        Controls.Add(layout);
    }

    // Deliberately returns a new snapshot of the controls on every read (callers store or clone it), so the
    // WinForms analyzer's "cache it" advice (WFO2000) doesn't apply. Hidden from the designer, so it is never serialized.
#pragma warning disable WFO2000
    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public GameProfile Value
    {
        get => new()
        {
            Monitor = (_monitor.SelectedItem as MonitorChoice)?.Value ?? AppSettings.MonitorGame,
            DragThresholdPixels = (int)_threshold.Value,
            RightClickGesture = _rightClick.Checked,
            RightClickHoldMs = (int)_holdMs.Value,
            ScrollGesture = _scroll.Checked,
            HideCursor = _hideCursor.Checked
        };
        set
        {
            SetMonitor(value.Monitor);
            _threshold.Value = Math.Clamp(value.DragThresholdPixels, AppSettings.MinDragThreshold, AppSettings.MaxDragThreshold);
            _rightClick.Checked = value.RightClickGesture;
            _holdMs.Value = AppSettings.ClampHoldMs(value.RightClickHoldMs);
            _holdMs.Enabled = value.RightClickGesture;
            _scroll.Checked = value.ScrollGesture;
            _hideCursor.Checked = value.HideCursor;
        }
    }

#pragma warning restore WFO2000

    sealed record MonitorChoice(string Label, string Value)
    {
        public override string ToString() => Label;
    }

    void SetMonitor(string? saved)
    {
        saved = string.IsNullOrWhiteSpace(saved) ? AppSettings.MonitorGame : saved;

        var choices = new List<MonitorChoice>
        {
            new("Monitor the game is on", AppSettings.MonitorGame),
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

        _monitor.Items.Clear();
        _monitor.Items.AddRange([.. choices]);
        _monitor.SelectedIndex = choices.FindIndex(
            c => string.Equals(c.Value, saved, StringComparison.OrdinalIgnoreCase));
    }
}
