using System.Text.Json;

namespace GameTouchLayer;

/// <summary>User settings, stored as JSON in %AppData%\GameTouchLayer\settings.json.</summary>
sealed class AppSettings
{
    static readonly string FilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "GameTouchLayer", "settings.json");

    static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    /// <summary>Process names (no .exe) that should get the touch bridge.</summary>
    public List<string> Processes { get; set; } = new() { "P5X" };

    /// <summary>Overlay opacity, 0-100 (%). 0 = invisible (the overlay still receives touch).</summary>
    public double OverlayOpacityPercent { get; set; } = 0;

    /// <summary>Debug aid: where to show the app name (and active game) label while the overlay is active.</summary>
    public BadgePosition AppNamePosition { get; set; } = BadgePosition.None;

    public const string MonitorPrimary = "primary";
    public const string MonitorGame = "game";

    /// <summary>
    /// Which monitor the overlay covers: "primary", "game" (whichever monitor the game window is on),
    /// or a display device name such as "\\.\DISPLAY1".
    /// </summary>
    public string Monitor { get; set; } = MonitorGame;

    public static double ClampPercent(double v) => double.IsNaN(v) ? 0 : Math.Clamp(v, 0, 100);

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
            .Where(n => n.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

    public static AppSettings Load()
    {
        try
        {
            string? path = File.Exists(FilePath) ? FilePath : null;
            if (path != null)
            {
                var loaded = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path));
                if (loaded?.Processes != null)
                {
                    loaded.Processes = Clean(loaded.Processes);
                    loaded.OverlayOpacityPercent = ClampPercent(loaded.OverlayOpacityPercent);
                    return loaded;
                }
            }
        }
        catch { /* corrupt or unreadable file: fall back to defaults */ }

        return new AppSettings();
    }

    public void Save()
    {
        try
        {
            Processes = Clean(Processes);
            OverlayOpacityPercent = ClampPercent(OverlayOpacityPercent);
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, JsonOptions));
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Could not save settings:\n{ex.Message}", "GameTouchLayer",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
}
