using GameTouchLayer.Native;
using GameTouchLayer.Settings;
using GameTouchLayer.Tray;

namespace GameTouchLayer;

static class Program
{
    const string MutexName = "Local\\GameTouchLayer";

    [STAThread]
    static void Main(string[] args)
    {
        // A copy relaunched as administrator starts while the old copy is still shutting down, so it waits for it.
        bool restarted = args.Contains(Elevation.RestartArg);

        Mutex mutex;
        try
        {
            mutex = new Mutex(false, MutexName);
        }
        catch (UnauthorizedAccessException)
        {
            return; // another instance (running as administrator) already owns it
        }

        using (mutex)
        {
            bool owned;
            try
            {
                owned = mutex.WaitOne(restarted ? 8000 : 0);
            }
            catch (AbandonedMutexException)
            {
                owned = true; // the previous instance died without releasing it; we own it now
            }
            if (!owned)
            {
                return; // already running
            }

            try
            {
                // "Always run as administrator": restart elevated (UAC prompt). If the prompt is declined, carry on normally.
                var settings = AppSettings.Load();
                if (settings.RunAsAdministrator && !Elevation.IsElevated() && Elevation.RelaunchElevated())
                {
                    return;
                }

                Application.SetHighDpiMode(HighDpiMode.PerMonitorV2); // need physical pixels
                Application.SetColorMode(SystemColorMode.Dark);
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);

                // Restore the cursors if an earlier copy was killed while hiding them, and again on exit.
                CursorHider.ForceRestore();
                AppDomain.CurrentDomain.ProcessExit += (_, _) => CursorHider.Restore();

                Application.Run(new TrayContext(settings));
            }
            finally
            {
                mutex.ReleaseMutex();
            }
        }
    }
}
