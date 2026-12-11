using System.Diagnostics;
using System.Runtime.InteropServices;

namespace TouchBridge;

static class Program
{
    [STAThread]
    static void Main()
    {
        using var mutex = new Mutex(true, "Local\\TouchBridge", out bool first);
        if (!first) return;

        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2); // need physical pixels
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new TrayContext());
    }
}

/// <summary>Tray icon + logic that shows the overlay only while the game is in the foreground.</summary>
sealed class TrayContext : ApplicationContext
{
    // Process names (no .exe) that should get the touch bridge.
    static readonly string[] TargetProcesses = { "P5X" };

    readonly NotifyIcon _tray;
    readonly Overlay _overlay = new();
    readonly System.Windows.Forms.Timer _poll = new() { Interval = 300 };
    bool _enabled = true;

    public TrayContext()
    {
        var toggle = new ToolStripMenuItem("Enabled") { Checked = true, CheckOnClick = true };
        toggle.CheckedChanged += (_, _) => _enabled = toggle.Checked;
        var exit = new ToolStripMenuItem("Exit");
        exit.Click += (_, _) => ExitThread();

        var menu = new ContextMenuStrip();
        menu.Items.AddRange(new ToolStripItem[] { toggle, exit });

        _tray = new NotifyIcon
        {
            Icon = SystemIcons.Application,
            Text = "Touch Bridge",
            ContextMenuStrip = menu,
            Visible = true
        };

        _poll.Tick += (_, _) => UpdateOverlay();
        _poll.Start();
    }

    void UpdateOverlay()
    {
        bool want = _enabled && IsTargetForeground();
        if (want && !_overlay.Visible)
        {
            _overlay.Bounds = Screen.PrimaryScreen!.Bounds;
            _overlay.Show(); // WS_EX_NOACTIVATE: does not steal focus from the game
        }
        else if (!want && _overlay.Visible && !_overlay.TouchActive)
        {
            _overlay.Hide();
        }
    }

    static bool IsTargetForeground()
    {
        IntPtr h = NativeMethods.GetForegroundWindow();
        if (h == IntPtr.Zero) return false;
        NativeMethods.GetWindowThreadProcessId(h, out uint pid);
        try
        {
            using var p = Process.GetProcessById((int)pid);
            return TargetProcesses.Contains(p.ProcessName, StringComparer.OrdinalIgnoreCase);
        }
        catch { return false; }
    }

    protected override void ExitThreadCore()
    {
        _poll.Stop();
        _tray.Visible = false;
        _tray.Dispose();
        _overlay.Dispose();
        base.ExitThreadCore();
    }
}

/// <summary>
/// Near-invisible full-screen window that receives the native touch (WM_POINTER) so the game
/// never sees it, then replays it as real mouse input.
/// </summary>
sealed class Overlay : Form
{
    // Pixels the finger may wander before we treat the touch as a real drag.
    // Until then the injected cursor stays pinned at the touch-down point, so a slow/sloppy
    // tap still arrives as a clean click.
    const int DragThreshold = 24;

    const int WM_SETCURSOR = 0x0020;
    const int WM_POINTERUPDATE = 0x0245;
    const int WM_POINTERDOWN = 0x0246;
    const int WM_POINTERUP = 0x0247;
    const int WM_POINTERCAPTURECHANGED = 0x024C;

    const uint PT_TOUCH = 2, PT_PEN = 3, PT_MOUSE = 4;

    int _touchId = -1;
    Point _downPt, _lastPt;
    bool _dragging;
    bool _passThrough;
    bool _mouseDownInjected;
    readonly System.Windows.Forms.Timer _restore = new();

    public bool TouchActive => _touchId != -1;

    public Overlay()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        TopMost = true;
        BackColor = Color.Black;
        Opacity = 0.01; // layered + hit-testable, effectively invisible

        _restore.Tick += (_, _) =>
        {
            _restore.Stop();
            if (_touchId == -1 && !_mouseDownInjected) SetPassThrough(false);
        };
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_NOACTIVATE;
            return cp;
        }
    }

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        if (Visible) SetPassThrough(false);
    }

    protected override void WndProc(ref Message m)
    {
        switch (m.Msg)
        {
            case WM_SETCURSOR:
                // Hide the arrow while idle so we don't override the game's hidden cursor.
                NativeMethods.SetCursor(IntPtr.Zero);
                m.Result = (IntPtr)1;
                return;

            case WM_POINTERDOWN:
            case WM_POINTERUPDATE:
            case WM_POINTERUP:
            case WM_POINTERCAPTURECHANGED:
                // Handled here and NOT passed to DefWindowProc, so Windows does not
                // promote the touch to a mouse event on top of what we inject.
                HandlePointer(m.Msg, (int)(m.WParam.ToInt64() & 0xFFFF));
                m.Result = IntPtr.Zero;
                return;
        }
        base.WndProc(ref m);
    }

    void HandlePointer(int msg, int id)
    {
        if (msg == WM_POINTERCAPTURECHANGED)
        {
            if (id == _touchId) EndTouch(_dragging ? _lastPt : _downPt);
            return;
        }

        if (!NativeMethods.GetPointerInfo((uint)id, out var pi)) return;
        var pt = new Point(pi.ptPixelLocation.X, pi.ptPixelLocation.Y);

        if (pi.pointerType == PT_MOUSE) { OnMouse(msg, pt); return; }
        if (pi.pointerType != PT_TOUCH && pi.pointerType != PT_PEN) return;

        switch (msg)
        {
            case WM_POINTERDOWN:
                if (_touchId != -1) return; // single-touch only; extra fingers are swallowed
                _touchId = id;
                _downPt = _lastPt = pt;
                _dragging = false;
                _restore.Stop();
                SetPassThrough(true); // let the injected click reach the game under us
                Inject.Move(pt);
                Inject.LeftDown(pt);
                break;

            case WM_POINTERUPDATE:
                if (id != _touchId) return;
                _lastPt = pt;
                if (!_dragging && Distance(pt, _downPt) > DragThreshold) _dragging = true;
                if (_dragging) Inject.Move(pt);
                break;

            case WM_POINTERUP:
                if (id != _touchId) return;
                _lastPt = pt;
                EndTouch(_dragging ? pt : _downPt);
                break;
        }
    }

    void EndTouch(Point at)
    {
        Inject.LeftUp(at);
        _touchId = -1;
        _dragging = false;
        _restore.Interval = 30;
        _restore.Start();
    }

    // A real mouse landed on the overlay: step aside so the mouse keeps working.
    void OnMouse(int msg, Point pt)
    {
        bool wasOpaque = !_passThrough;
        SetPassThrough(true);
        _restore.Interval = 1000;
        _restore.Stop();
        _restore.Start();

        if (msg == WM_POINTERDOWN && wasOpaque)
        {
            Inject.Move(pt);
            Inject.LeftDown(pt);
            _mouseDownInjected = true;
        }
        else if (msg == WM_POINTERUP && _mouseDownInjected)
        {
            Inject.LeftUp(pt);
            _mouseDownInjected = false;
        }
    }

    void SetPassThrough(bool on)
    {
        if (!IsHandleCreated || _passThrough == on) return;
        int ex = NativeMethods.GetWindowLong(Handle, NativeMethods.GWL_EXSTYLE);
        ex = on ? ex | NativeMethods.WS_EX_TRANSPARENT : ex & ~NativeMethods.WS_EX_TRANSPARENT;
        NativeMethods.SetWindowLong(Handle, NativeMethods.GWL_EXSTYLE, ex);
        _passThrough = on;
    }

    static double Distance(Point a, Point b)
    {
        double dx = a.X - b.X, dy = a.Y - b.Y;
        return Math.Sqrt(dx * dx + dy * dy);
    }
}

static class Inject
{
    const uint MOUSEEVENTF_MOVE = 0x0001;
    const uint MOUSEEVENTF_LEFTDOWN = 0x0002;
    const uint MOUSEEVENTF_LEFTUP = 0x0004;
    const uint MOUSEEVENTF_ABSOLUTE = 0x8000;

    public static void Move(Point p) => Send(p, 0);
    public static void LeftDown(Point p) => Send(p, MOUSEEVENTF_LEFTDOWN);
    public static void LeftUp(Point p) => Send(p, MOUSEEVENTF_LEFTUP);

    static void Send(Point p, uint buttonFlag)
    {
        int w = NativeMethods.GetSystemMetrics(0); // SM_CXSCREEN (physical, DPI-aware)
        int h = NativeMethods.GetSystemMetrics(1); // SM_CYSCREEN
        var input = new INPUT
        {
            type = 0, // INPUT_MOUSE
            mi = new MOUSEINPUT
            {
                dx = (int)Math.Round(p.X * 65535.0 / Math.Max(1, w - 1)),
                dy = (int)Math.Round(p.Y * 65535.0 / Math.Max(1, h - 1)),
                dwFlags = MOUSEEVENTF_MOVE | MOUSEEVENTF_ABSOLUTE | buttonFlag
            }
        };
        NativeMethods.SendInput(1, new[] { input }, Marshal.SizeOf<INPUT>());
    }
}

[StructLayout(LayoutKind.Sequential)]
struct POINT { public int X, Y; }

[StructLayout(LayoutKind.Sequential)]
struct POINTER_INFO
{
    public uint pointerType;
    public uint pointerId;
    public uint frameId;
    public uint pointerFlags;
    public IntPtr sourceDevice;
    public IntPtr hwndTarget;
    public POINT ptPixelLocation;
    public POINT ptHimetricLocation;
    public POINT ptPixelLocationRaw;
    public POINT ptHimetricLocationRaw;
    public uint dwTime;
    public uint historyCount;
    public int InputData;
    public uint dwKeyStates;
    public ulong PerformanceCount;
    public int ButtonChangeType;
}

[StructLayout(LayoutKind.Sequential)]
struct MOUSEINPUT
{
    public int dx, dy;
    public uint mouseData, dwFlags, time;
    public IntPtr dwExtraInfo;
}

[StructLayout(LayoutKind.Explicit)]
struct INPUT
{
    [FieldOffset(0)] public uint type;
    [FieldOffset(8)] public MOUSEINPUT mi;
}

static class NativeMethods
{
    public const int GWL_EXSTYLE = -20;
    public const int WS_EX_TRANSPARENT = 0x00000020;
    public const int WS_EX_TOOLWINDOW = 0x00000080;
    public const int WS_EX_NOACTIVATE = 0x08000000;

    [DllImport("user32.dll")] public static extern bool GetPointerInfo(uint pointerId, out POINTER_INFO info);
    [DllImport("user32.dll")] public static extern uint SendInput(uint n, INPUT[] inputs, int size);
    [DllImport("user32.dll")] public static extern IntPtr SetCursor(IntPtr hCursor);
    [DllImport("user32.dll")] public static extern int GetSystemMetrics(int index);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] public static extern int GetWindowLong(IntPtr hWnd, int index);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongW")] public static extern int SetWindowLong(IntPtr hWnd, int index, int value);
}
