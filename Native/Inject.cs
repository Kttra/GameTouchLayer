using System.Runtime.InteropServices;

namespace GameTouchLayer;

/// <summary>Injects absolute mouse input (move / left button) via SendInput.</summary>
static class Inject
{
    const uint MOUSEEVENTF_MOVE = 0x0001;
    const uint MOUSEEVENTF_LEFTDOWN = 0x0002;
    const uint MOUSEEVENTF_LEFTUP = 0x0004;
    const uint MOUSEEVENTF_ABSOLUTE = 0x8000;
    const uint MOUSEEVENTF_VIRTUALDESK = 0x4000;

    public static void Move(Point p) => Send(p, 0);
    public static void LeftDown(Point p) => Send(p, MOUSEEVENTF_LEFTDOWN);
    public static void LeftUp(Point p) => Send(p, MOUSEEVENTF_LEFTUP);

    static void Send(Point p, uint buttonFlag)
    {
        // Map onto the whole virtual desktop (not just the primary monitor) so injected input
        // lands correctly on any monitor, including ones left of / above the primary (negative coords).
        int vx = NativeMethods.GetSystemMetrics(76), vy = NativeMethods.GetSystemMetrics(77); // SM_X/YVIRTUALSCREEN
        int vw = NativeMethods.GetSystemMetrics(78), vh = NativeMethods.GetSystemMetrics(79); // SM_CX/CYVIRTUALSCREEN
        var input = new INPUT
        {
            type = 0, // INPUT_MOUSE
            mi = new MOUSEINPUT
            {
                dx = (int)Math.Round((p.X - vx) * 65535.0 / Math.Max(1, vw - 1)),
                dy = (int)Math.Round((p.Y - vy) * 65535.0 / Math.Max(1, vh - 1)),
                dwFlags = MOUSEEVENTF_MOVE | MOUSEEVENTF_ABSOLUTE | MOUSEEVENTF_VIRTUALDESK | buttonFlag
            }
        };
        NativeMethods.SendInput(1, new[] { input }, Marshal.SizeOf<INPUT>());
    }
}
