using System.Runtime.InteropServices;

namespace GameTouchLayer.Native;

/// <summary>Injects mouse input (move, left/right button, wheel) via SendInput.</summary>
static class Inject
{
    const uint INPUT_MOUSE = 0;

    const uint MOUSEEVENTF_MOVE = 0x0001;
    const uint MOUSEEVENTF_LEFTDOWN = 0x0002;
    const uint MOUSEEVENTF_LEFTUP = 0x0004;
    const uint MOUSEEVENTF_RIGHTDOWN = 0x0008;
    const uint MOUSEEVENTF_RIGHTUP = 0x0010;
    const uint MOUSEEVENTF_WHEEL = 0x0800;
    const uint MOUSEEVENTF_HWHEEL = 0x1000;
    const uint MOUSEEVENTF_ABSOLUTE = 0x8000;
    const uint MOUSEEVENTF_VIRTUALDESK = 0x4000;

    public static void Move(Point p) => Send(p, 0);
    public static void LeftDown(Point p) => Send(p, MOUSEEVENTF_LEFTDOWN);
    public static void LeftUp(Point p) => Send(p, MOUSEEVENTF_LEFTUP);
    public static void RightDown(Point p) => Send(p, MOUSEEVENTF_RIGHTDOWN);
    public static void RightUp(Point p) => Send(p, MOUSEEVENTF_RIGHTUP);

    /// <summary>Vertical wheel: positive scrolls up (away from you), in multiples of 120 per notch.</summary>
    public static void Wheel(int delta) => SendWheel(MOUSEEVENTF_WHEEL, delta);

    /// <summary>Horizontal wheel: positive scrolls right.</summary>
    public static void HWheel(int delta) => SendWheel(MOUSEEVENTF_HWHEEL, delta);

    static void Send(Point p, uint buttonFlag)
    {
        // Map onto the whole virtual desktop so any monitor works, including negative coordinates.
        var desktop = SystemInformation.VirtualScreen;
        SendMouse(new MOUSEINPUT
        {
            dx = (int)Math.Round((p.X - desktop.X) * 65535.0 / Math.Max(1, desktop.Width - 1)),
            dy = (int)Math.Round((p.Y - desktop.Y) * 65535.0 / Math.Max(1, desktop.Height - 1)),
            dwFlags = MOUSEEVENTF_MOVE | MOUSEEVENTF_ABSOLUTE | MOUSEEVENTF_VIRTUALDESK | buttonFlag
        });
    }

    static void SendWheel(uint wheelFlag, int delta)
    {
        SendMouse(new MOUSEINPUT
        {
            mouseData = unchecked((uint)delta),
            dwFlags = wheelFlag
        });
    }

    static void SendMouse(MOUSEINPUT mouse)
    {
        var input = new INPUT { type = INPUT_MOUSE, mi = mouse };
        NativeMethods.SendInput(1, new[] { input }, Marshal.SizeOf<INPUT>());
    }
}
