using Microsoft.Win32;

namespace GameTouchLayer.Settings;

/// <summary>Adds / removes GameTouchLayer from the current user's "run at sign-in" list (HKCU, no admin needed).</summary>
static class StartupRegistration
{
    const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string ValueName = "GameTouchLayer";

    /// <summary>
    /// Turns "start with Windows" on or off. Returns false if it couldn't be applied, for example when
    /// the app is being run through <c>dotnet run</c> (there is no GameTouchLayer.exe to register).
    /// </summary>
    public static bool Apply(bool enabled)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKeyPath);

            if (!enabled)
            {
                key.DeleteValue(ValueName, throwOnMissingValue: false);
                return true;
            }

            string? exe = Environment.ProcessPath;
            if (string.IsNullOrEmpty(exe)
                || string.Equals(Path.GetFileNameWithoutExtension(exe), "dotnet", StringComparison.OrdinalIgnoreCase))
                return false;

            key.SetValue(ValueName, $"\"{exe}\"");
            return true;
        }
        catch
        {
            return false;
        }
    }
}
