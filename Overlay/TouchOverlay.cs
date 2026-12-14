using System.ComponentModel;
using GameTouchLayer.Native;
using GameTouchLayer.Settings;

namespace GameTouchLayer.Overlay;

/// <summary>
/// Near-invisible full-screen window that receives touch (WM_POINTER) and replays it as mouse input.
/// <see cref="GestureEngine"/> decides how touches become clicks, drags, right-clicks and scrolls.
/// </summary>
sealed class TouchOverlay : Form
{
    const int WM_DPICHANGED = 0x02E0;
    const int WM_SETCURSOR = 0x0020;
    const int WM_POINTERUPDATE = 0x0245;
    const int WM_POINTERDOWN = 0x0246;
    const int WM_POINTERUP = 0x0247;
    const int WM_POINTERCAPTURECHANGED = 0x024C;

    const uint PT_TOUCH = 2, PT_PEN = 3, PT_MOUSE = 4;

    readonly GestureEngine _engine = new();
    bool _passThrough;
    bool _mouseDownInjected;
    long _ignoreMouseUntil;
    readonly System.Windows.Forms.Timer _restore = new();

    // A layered window at alpha 0 gets no input, so opacity never goes below ~1/255.
    const double MinHitTestOpacity = 1.5 / 255;

    public bool TouchActive => _engine.Active;

    /// <summary>Hide the mouse arrow while it is over the overlay. Applies immediately.</summary>
    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool HideCursor { get; set; } = true;

    /// <summary>Gesture options for the game in front; applies from the next touch.</summary>
    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public GestureOptions Gestures
    {
        get => _engine.Options;
        set => _engine.Options = value;
    }

    public void ApplySettings(AppSettings s) =>
        Opacity = Math.Max(s.OverlayOpacityPercent / 100.0, MinHitTestOpacity);

    public TouchOverlay()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        TopMost = true;
        BackColor = Color.Black;
        Opacity = MinHitTestOpacity; // layered + hit-testable, effectively invisible

        _engine.Ended += BeginRestore;
        _restore.Tick += (_, _) =>
        {
            _restore.Stop();

            // The mouse-up usually goes to the game, not us, so poll until the button is released.
            if (_mouseDownInjected)
            {
                if (IsMouseButtonDown())
                {
                    _restore.Interval = 100;
                    _restore.Start();
                    return;
                }
                _mouseDownInjected = false;
            }

            if (!_engine.Active)
            {
                SetPassThrough(false);
                HideStaleCursor();
            }
        };
    }

    // After a touch the game still owns the cursor, and SetCursor alone is ignored. Re-apply the blank
    // cursors and wiggle the pointer 1px so Windows re-hit-tests and sends the overlay WM_SETCURSOR.
    // Mouse input is ignored briefly so the wiggle doesn't make the overlay step aside.
    void HideStaleCursor()
    {
        if (!HideCursor)
        {
            return;
        }

        _ignoreMouseUntil = Environment.TickCount64 + 250;
        CursorHider.Reapply();
        var p = Cursor.Position;
        int step = p.X < Bounds.Right - 1 ? 1 : -1;
        Inject.Move(new Point(p.X + step, p.Y));
        Inject.Move(p);
        NativeMethods.SetCursor(IntPtr.Zero);
    }

    static bool IsMouseButtonDown() =>
        ((NativeMethods.GetAsyncKeyState(NativeMethods.VK_LBUTTON) | NativeMethods.GetAsyncKeyState(NativeMethods.VK_RBUTTON)) & 0x8000) != 0;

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
        if (Visible)
        {
            _mouseDownInjected = false; // a press left over from before the overlay was hidden is over
            SetPassThrough(false);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _engine.Dispose();
            _restore.Dispose();
        }
        base.Dispose(disposing);
    }

    protected override void WndProc(ref Message m)
    {
        switch (m.Msg)
        {
            case WM_DPICHANGED:
                // Keep the exact pixel bounds we set; there is nothing to rescale.
                m.Result = IntPtr.Zero;
                return;

            case WM_SETCURSOR:
                if (HideCursor)
                {
                    // Hide the arrow while idle so we don't override the game's hidden cursor.
                    NativeMethods.SetCursor(IntPtr.Zero);
                    m.Result = (IntPtr)1;
                    return;
                }
                break; // otherwise leave it to Windows (normal arrow)

            case WM_POINTERDOWN:
            case WM_POINTERUPDATE:
            case WM_POINTERUP:
            case WM_POINTERCAPTURECHANGED:
                // Not passed to DefWindowProc, so Windows doesn't also turn the touch into a mouse event.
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
            _engine.Cancel(id);
            return;
        }

        if (!NativeMethods.GetPointerInfo((uint)id, out var pi))
        {
            return;
        }

        var pt = new Point(pi.ptPixelLocation.X, pi.ptPixelLocation.Y);

        if (pi.pointerType == PT_MOUSE)
        {
            OnMouse(msg, pt);
            return;
        }

        if (pi.pointerType != PT_TOUCH && pi.pointerType != PT_PEN)
        {
            return;
        }

        switch (msg)
        {
            case WM_POINTERDOWN:
                _restore.Stop();
                SetPassThrough(true); // let the injected click reach the game under us
                _engine.Down(id, pt);
                break;

            case WM_POINTERUPDATE:
                _engine.Update(id, pt);
                break;

            case WM_POINTERUP:
                _engine.Up(id, pt);
                break;
        }
    }

    // After a touch ends, briefly keep the overlay click-through, then make it opaque to input again.
    void BeginRestore()
    {
        _restore.Interval = 30;
        _restore.Start();
    }

    // A real mouse landed on the overlay: step aside so the mouse keeps working.
    void OnMouse(int msg, Point pt)
    {
        if (Environment.TickCount64 < _ignoreMouseUntil)
        {
            return; // our own cursor refresh, not a real mouse
        }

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
        if (!IsHandleCreated || _passThrough == on)
        {
            return;
        }

        int ex = NativeMethods.GetWindowLong(Handle, NativeMethods.GWL_EXSTYLE);
        ex = on ? ex | NativeMethods.WS_EX_TRANSPARENT : ex & ~NativeMethods.WS_EX_TRANSPARENT;
        NativeMethods.SetWindowLong(Handle, NativeMethods.GWL_EXSTYLE, ex);
        _passThrough = on;
    }
}
