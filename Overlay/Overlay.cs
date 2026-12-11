namespace GameTouchLayer;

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

    const int WM_DPICHANGED = 0x02E0;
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

    // A layered window at alpha 0 stops receiving input, so the overlay never goes below ~1/255
    // (still invisible in practice). Settings opacity 0 maps to this floor.
    const double MinHitTestOpacity = 1.5 / 255;

    public bool TouchActive => _touchId != -1;

    public void ApplySettings(AppSettings s) =>
        Opacity = Math.Max(s.OverlayOpacityPercent / 100.0, MinHitTestOpacity);

    public Overlay()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        TopMost = true;
        BackColor = Color.Black;
        Opacity = MinHitTestOpacity; // layered + hit-testable, effectively invisible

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
            case WM_DPICHANGED:
                // The overlay has no content to rescale; keep the exact pixel bounds we set when
                // it is moved onto a monitor with a different DPI.
                m.Result = IntPtr.Zero;
                return;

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
