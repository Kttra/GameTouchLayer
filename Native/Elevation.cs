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
    /// Relaunches this app with administrator rights (UAC prompt). Returns false if declined or running
    /// through <c>dotnet run</c>; the caller should exit when it returns true.
    /// </summary>
    public static bool RelaunchElevated()
    {
        string? exe = Environment.ProcessPath;
        if (string.IsNullOrEmpty(exe)
            || string.Equals(Path.GetFileNameWithoutExtension(exe), "dotnet", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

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
