using System.ComponentModel;
using GameTouchLayer.Native;
using GameTouchLayer.Settings;

namespace GameTouchLayer.Overlay;

/// <summary>
/// Near-invisible full-screen window that receives the native touch (WM_POINTER) so the game
/// never sees it, then replays it as real mouse input. How touches become clicks, drags,
/// right-clicks and scrolls is handled by <see cref="GestureEngine"/>.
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

    // A layered window at alpha 0 stops receiving input, so the overlay never goes below ~1/255
    // (still invisible in practice). Settings opacity 0 maps to this floor.
    const double MinHitTestOpacity = 1.5 / 255;

    public bool TouchActive => _engine.Active;

    /// <summary>Hide the mouse arrow while it is over the overlay. Applies immediately.</summary>
    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool HideCursor { get; set; } = true;

    /// <summary>Touch behavior for the game currently in front (drag distance, gestures). Applies from the next touch.</summary>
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

            // Once the overlay is click-through, the mouse-up that ends an injected press usually goes to the
            // game, not to us, so the flag can't wait for it. If a button is still held, look again shortly;
            // if not, the press is over.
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

    // While the overlay was click-through the game owned the pointer and picked its own cursor image. Once
    // the overlay is opaque again Windows keeps showing that cursor until the mouse next moves, and a plain
    // SetCursor from here is ignored because the cursor still belongs to the game's input queue. So: put the
    // blank system cursors back in case they were reloaded, then wiggle the pointer one pixel and back. The
    // moves make Windows hit-test again, hand the cursor to the overlay and send it WM_SETCURSOR, which
    // blanks it (a move to the exact same spot can be dropped, hence the wiggle). Mouse input right after is
    // ignored so these moves can't make the overlay step aside again.
    void HideStaleCursor()
    {
        if (!HideCursor) return;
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
                // The overlay has no content to rescale; keep the exact pixel bounds we set when
                // it is moved onto a monitor with a different DPI.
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
            _engine.Cancel(id);
            return;
        }

        if (!NativeMethods.GetPointerInfo((uint)id, out var pi)) return;
        var pt = new Point(pi.ptPixelLocation.X, pi.ptPixelLocation.Y);

        if (pi.pointerType == PT_MOUSE) { OnMouse(msg, pt); return; }
        if (pi.pointerType != PT_TOUCH && pi.pointerType != PT_PEN) return;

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
        if (Environment.TickCount64 < _ignoreMouseUntil) return; // our own cursor refresh, not a real mouse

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
}
