using System.Diagnostics;
using System.Security.Principal;

namespace GameTouchLayer.Native;

/// <summary>Checks for / requests administrator rights. A non-elevated app can't send input to a game running as administrator.</summary>
static class Elevation
{
    /// <summary>Command-line flag passed to the relaunched copy so it waits for the old copy to exit.</summary>
    public const string RestartArg = "--restart";

    public static bool IsElevated()
    {
        using var identity = WindowsIdentity.GetCurrent();
        return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
    }

    /// <summary>
    /// Starts another copy of this app with administrator rights (shows the UAC prompt).
    /// Returns false if that wasn't possible: the prompt was declined, or the app is running
    /// through <c>dotnet run</c> so there is no GameTouchLayer.exe to relaunch.
    /// The caller should exit when this returns true.
    /// </summary>
    public static bool RelaunchElevated()
    {
        string? exe = Environment.ProcessPath;
        if (string.IsNullOrEmpty(exe)
            || string.Equals(Path.GetFileNameWithoutExtension(exe), "dotnet", StringComparison.OrdinalIgnoreCase))
            return false;

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = exe,
                Arguments = RestartArg,
                UseShellExecute = true,
                Verb = "runas"
            })?.Dispose();
            return true;
        }
        catch
        {
            return false; // UAC prompt declined (or the process could not be started)
        }
    }
}
