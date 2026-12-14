using System.Text.Json;

namespace GameTouchLayer.Settings;

/// <summary>User settings, stored as JSON in %AppData%\GameTouchLayer\settings.json.</summary>
sealed class AppSettings
{
    static readonly string FilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "GameTouchLayer", "settings.json");

    static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public const int DefaultDragThreshold = 24;
    public const int MinDragThreshold = 4;
    public const int MaxDragThreshold = 200;

    public const int DefaultRightClickHoldMs = 500;
    public const int MinRightClickHoldMs = 200;
    public const int MaxRightClickHoldMs = 2000;

    public const int DefaultToggleButtonOpacity = 60;
    public const int DefaultAppNameBoxOpacity = 10;
    public const int MinToggleButtonOpacity = 10; // below this the button is hard to see (and a fully transparent window can't be clicked)

    public const string MonitorPrimary = "primary";
    public const string MonitorGame = "game";

    // ---- games ----

    /// <summary>Process names (no .exe) that should get the touch bridge.</summary>
    public List<string> Processes { get; set; } = new() { "P5X" };

    /// <summary>
    /// Games that use their own monitor / drag distance / gestures instead of the defaults below.
    /// Keyed by process name (case-insensitive). Games not listed here use the defaults.
    /// </summary>
    public Dictionary<string, GameProfile> GameOverrides { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    // ---- defaults for every game (can be overridden per game) ----

    /// <summary>
    /// Which monitor the overlay covers: "primary", "game" (whichever monitor the game window is on),
    /// or a display device name such as "\\.\DISPLAY1".
    /// </summary>
    public string Monitor { get; set; } = MonitorGame;

    /// <summary>Pixels the finger may move before a tap turns into a drag.</summary>
    public int DragThresholdPixels { get; set; } = DefaultDragThreshold;

    /// <summary>Press and hold without moving to send a right click. Off by default.</summary>
    public bool RightClickGesture { get; set; } = false;

    /// <summary>How long (ms) a finger must be held still for the right-click gesture.</summary>
    public int RightClickHoldMs { get; set; } = DefaultRightClickHoldMs;

    /// <summary>Drag with two fingers to scroll. Off by default.</summary>
    public bool ScrollGesture { get; set; } = false;

    /// <summary>Hide the mouse cursor while it is over the overlay. On by default.</summary>
    public bool HideCursor { get; set; } = true;

    // ---- general ----

    /// <summary>Restart elevated (UAC prompt) so input can be sent to games that run as administrator.</summary>
    public bool RunAsAdministrator { get; set; } = false;

    /// <summary>
    /// Off (default): open a normal window at launch, which some launchers (for example Winhanced)
    /// need in order to notice that the app started. On: start hidden in the tray.
    /// </summary>
    public bool StartMinimized { get; set; } = false;

    /// <summary>Keep the GameTouchLayer window and the Settings window above other windows. On by default.</summary>
    public bool MainWindowAlwaysOnTop { get; set; } = false;

    /// <summary>Launch GameTouchLayer when you sign in to Windows.</summary>
    public bool StartWithWindows { get; set; } = false;

    /// <summary>Global hotkey that toggles Enabled, e.g. "Ctrl+Alt+F10". Empty = none.</summary>
    public string ToggleHotkey { get; set; } = "";

    /// <summary>Overlay opacity, 0-100 (%). 0 = invisible (the overlay still receives touch).</summary>
    public double OverlayOpacityPercent { get; set; } = 0;

    /// <summary>Where to show the app name (and active game) label while a configured game is in front. None = hidden.</summary>
    public ScreenCorner AppNamePosition { get; set; } = ScreenCorner.TopRight;

    /// <summary>How opaque the black box behind the app label is, in percent (0-100). The text stays solid.</summary>
    public int AppNameBoxOpacityPercent { get; set; } = DefaultAppNameBoxOpacity;

    /// <summary>
    /// Where to show a small on-screen button that turns touch routing on/off (click or tap it in-game).
    /// None = hidden (shown as "Hidden" in the settings dialog); when it shares a corner with the app label, the label sits above the button.
    /// </summary>
    public ScreenCorner ToggleButtonPosition { get; set; } = ScreenCorner.TopRight;

    /// <summary>How opaque the on-screen toggle button is, in percent (10-100).</summary>
    public int ToggleButtonOpacityPercent { get; set; } = DefaultToggleButtonOpacity;

    public static double ClampPercent(double v) => double.IsNaN(v) ? 0 : Math.Clamp(v, 0, 100);

    public static int ClampThreshold(int v) => Math.Clamp(v, MinDragThreshold, MaxDragThreshold);

    public static int ClampHoldMs(int v) => Math.Clamp(v, MinRightClickHoldMs, MaxRightClickHoldMs);

    public static int ClampToggleOpacity(int v) => Math.Clamp(v, MinToggleButtonOpacity, 100);

    public static int ClampBoxOpacity(int v) => Math.Clamp(v, 0, 100);

    /// <summary>Trims whitespace and a trailing ".exe" so "P5X.exe" and "p5x" are the same entry.</summary>
    public static string Normalize(string? name)
    {
        name = (name ?? "").Trim();
        if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            name = name[..^4].TrimEnd();
        return name;
    }

    public static List<string> Clean(IEnumerable<string?>? names) =>
        (names ?? Enumerable.Empty<string?>())
            .Select(Normalize)
            .Where(n => n.Length > 0 && !IsOwnProcess(n))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

    // This app's own process name(s): the overlay and its windows would otherwise count as "the game" and cover themselves.
    static readonly string[] OwnProcessNames = BuildOwnProcessNames();

    static string[] BuildOwnProcessNames()
    {
        var names = new List<string> { "GameTouchLayer" };
        // Also covers a renamed exe; skipped under `dotnet GameTouchLayer.dll`, where the process is just "dotnet".
        string current = Path.GetFileNameWithoutExtension(Environment.ProcessPath ?? "");
        if (current.Length > 0 && !current.Equals("dotnet", StringComparison.OrdinalIgnoreCase)
            && !names.Contains(current, StringComparer.OrdinalIgnoreCase))
            names.Add(current);
        return names.ToArray();
    }

    /// <summary>True if <paramref name="name"/> is GameTouchLayer itself, which can't be added as a game.</summary>
    public static bool IsOwnProcess(string? name) =>
        OwnProcessNames.Contains(Normalize(name), StringComparer.OrdinalIgnoreCase);

    /// <summary>The default options (what a game uses unless it has an override).</summary>
    public GameProfile DefaultProfile() => new()
    {
        Monitor = Monitor,
        DragThresholdPixels = DragThresholdPixels,
        RightClickGesture = RightClickGesture,
        RightClickHoldMs = RightClickHoldMs,
        ScrollGesture = ScrollGesture,
        HideCursor = HideCursor
    };

    /// <summary>The options that apply to <paramref name="process"/>: its override if it has one, otherwise the defaults.</summary>
    public GameProfile ResolveProfile(string? process)
    {
        if (!string.IsNullOrEmpty(process) && GameOverrides.TryGetValue(process, out var custom))
            return custom;
        return DefaultProfile();
    }

    // Normalizes values after loading or before saving (names, ranges, overrides for games no longer listed).
    void Sanitize()
    {
        Processes = Clean(Processes);
        OverlayOpacityPercent = ClampPercent(OverlayOpacityPercent);
        DragThresholdPixels = ClampThreshold(DragThresholdPixels);
        RightClickHoldMs = ClampHoldMs(RightClickHoldMs);
        ToggleButtonOpacityPercent = ClampToggleOpacity(ToggleButtonOpacityPercent);
        AppNameBoxOpacityPercent = ClampBoxOpacity(AppNameBoxOpacityPercent);
        if (string.IsNullOrWhiteSpace(Monitor)) Monitor = MonitorGame;
        ToggleHotkey ??= "";

        var cleaned = new Dictionary<string, GameProfile>(StringComparer.OrdinalIgnoreCase);
        var existing = GameOverrides ?? new Dictionary<string, GameProfile>();
        foreach (var pair in existing)
        {
            string name = Normalize(pair.Key);
            var profile = pair.Value;
            if (name.Length == 0 || profile == null) continue;
            if (!Processes.Contains(name, StringComparer.OrdinalIgnoreCase)) continue;

            profile.DragThresholdPixels = ClampThreshold(profile.DragThresholdPixels);
            profile.RightClickHoldMs = ClampHoldMs(profile.RightClickHoldMs);
            if (string.IsNullOrWhiteSpace(profile.Monitor)) profile.Monitor = MonitorGame;
            cleaned[name] = profile;
        }
        GameOverrides = cleaned;
    }

    /// <summary>
    /// Set when settings.json existed but couldn't be read. The file is moved aside (so the next save can't
    /// overwrite it) and the defaults are used; the tray shows this text once at startup.
    /// </summary>
    public static string? LoadProblem { get; private set; }

    public static AppSettings Load()
    {
        if (!File.Exists(FilePath)) return new AppSettings();

        try
        {
            var loaded = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath));
            if (loaded?.Processes != null)
            {
                loaded.Sanitize();
                return loaded;
            }
        }
        catch { /* unreadable: handled below */ }

        SetAsideUnreadableFile();
        return new AppSettings();
    }

    static void SetAsideUnreadableFile()
    {
        try
        {
            string backup = Path.Combine(
                Path.GetDirectoryName(FilePath)!,
                $"settings.unreadable-{DateTime.Now:yyyyMMdd-HHmmss}.json");
            File.Move(FilePath, backup);
            LoadProblem = "Your settings file couldn't be read, so the defaults are being used.\n\n" +
                          $"The old file was kept as:\n{backup}";
        }
        catch
        {
            LoadProblem = "Your settings file couldn't be read, so the defaults are being used. " +
                          "Saving will replace it.";
        }
    }

    public void Save()
    {
        try
        {
            Sanitize();
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);

            // Write beside the real file and swap it in, so a crash or power loss mid-write can't leave a half-written settings.json.
            string temp = FilePath + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(this, JsonOptions));
            File.Move(temp, FilePath, overwrite: true);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Could not save settings:\n{ex.Message}", "GameTouchLayer",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
}
