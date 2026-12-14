using GameTouchLayer.Native;
using GameTouchLayer.Settings;

namespace GameTouchLayer.Overlay;

/// <summary>Per-game touch behavior (see <see cref="GameProfile"/>). LongPressMs is how long a finger must be held still for a right click.</summary>
readonly record struct GestureOptions(int DragThreshold, bool RightClick, bool Scroll, int LongPressMs)
{
    public static GestureOptions Default =>
        new(AppSettings.DefaultDragThreshold, false, false, AppSettings.DefaultRightClickHoldMs);

    /// <summary>Builds the touch options for a game's profile, clamping its values to the allowed ranges.</summary>
    public static GestureOptions From(GameProfile profile) =>
        new(AppSettings.ClampThreshold(profile.DragThresholdPixels), profile.RightClickGesture, profile.ScrollGesture,
            AppSettings.ClampHoldMs(profile.RightClickHoldMs));
}

/// <summary>
/// Turns touch events into mouse input.
///
/// With both gestures off, a touch is a plain left-button press.
///
/// With a gesture on, the press is held back until we know what the touch is:
///  - lift before anything else  -> a tap (left click)
///  - move past the drag distance -> a left-button drag
///  - hold still (right-click on) -> a right click (after the configured hold time)
///  - second finger (scroll on)  -> two-finger scrolling with the mouse wheel
/// Only one finger drives a click or drag; any other finger is ignored.
/// </summary>
sealed class GestureEngine : IDisposable
{
    const int ScrollGraceMs = 120;   // scroll on, right-click off: wait this long for a second finger before pressing
    const int ReleaseDelayMs = 40;   // gap between an injected press and its release, so games see a real click
    const double ScrollPixelsPerNotch = 36;
    const int WheelDelta = 120;

    enum Mode { Idle, Undecided, Left, RightDone, Scrolling, Ignoring }
    enum PendingUp { None, Left, Right }

    readonly System.Windows.Forms.Timer _hold = new();
    readonly System.Windows.Forms.Timer _release = new() { Interval = ReleaseDelayMs };

    Mode _mode = Mode.Idle;
    GestureOptions _opts = GestureOptions.Default; // snapshot taken when the touch starts
    int _id1 = -1, _id2 = -1;
    Point _down1, _last1, _last2, _scrollLast;
    bool _dragging;
    double _remX, _remY;
    PendingUp _pendingUp = PendingUp.None;
    Point _pendingPt;

    /// <summary>Options for the next touch (a touch already in progress keeps the options it started with).</summary>
    public GestureOptions Options { get; set; } = GestureOptions.Default;

    /// <summary>True while a touch is in progress or a click's release is still pending.</summary>
    public bool Active => _mode != Mode.Idle || _pendingUp != PendingUp.None;

    /// <summary>Raised when everything has finished and the engine is idle again.</summary>
    public event Action? Ended;

    public GestureEngine()
    {
        _hold.Tick += (_, _) => OnHold();
        _release.Tick += (_, _) =>
        {
            _release.Stop();
            FlushPendingUp();
            if (_mode == Mode.Idle)
            {
                Ended?.Invoke();
            }
        };
    }

    public void Down(int id, Point pt)
    {
        FlushPendingUp(); // finish the previous tap's release before anything new happens

        switch (_mode)
        {
            case Mode.Idle:
                _opts = Options;
                _id1 = id;
                _id2 = -1;
                _down1 = _last1 = pt;
                _dragging = false;
                Inject.Move(pt);
                if (!_opts.RightClick && !_opts.Scroll)
                {
                    PressLeft(); // no gestures: behave like a plain mouse button
                }
                else
                {
                    _mode = Mode.Undecided;
                    _hold.Interval = _opts.RightClick ? _opts.LongPressMs : ScrollGraceMs;
                    _hold.Start();
                }
                break;

            case Mode.Undecided:
                if (_opts.Scroll && id != _id1)
                {
                    _id2 = id;
                    _last2 = pt;
                    BeginScroll();
                }
                break;

            // Any other state: extra fingers are ignored (single touch).
        }
    }

    public void Update(int id, Point pt)
    {
        switch (_mode)
        {
            case Mode.Left:
                if (id != _id1)
                {
                    return;
                }

                _last1 = pt;
                if (!_dragging && Distance(pt, _down1) > _opts.DragThreshold)
                {
                    _dragging = true;
                }

                if (_dragging)
                {
                    Inject.Move(pt);
                }

                break;

            case Mode.Undecided:
                if (id != _id1)
                {
                    return;
                }

                _last1 = pt;
                if (Distance(pt, _down1) > _opts.DragThreshold)
                {
                    _hold.Stop();
                    PressLeft();       // press where the finger first landed...
                    _dragging = true;
                    Inject.Move(pt);   // ...then follow it
                }
                break;

            case Mode.Scrolling:
                if (id == _id1)
                {
                    _last1 = pt;
                }
                else if (id == _id2)
                {
                    _last2 = pt;
                }
                else
                {
                    return;
                }

                ScrollToCentroid();
                break;
        }
    }

    public void Up(int id, Point pt)
    {
        switch (_mode)
        {
            case Mode.Left:
                if (id != _id1)
                {
                    return;
                }

                _last1 = pt;
                ReleaseLeft(_dragging ? pt : _down1);
                break;

            case Mode.Undecided:
                if (id != _id1)
                {
                    return;
                }

                _hold.Stop();
                Inject.LeftDown(_down1); // a tap: press now, release a moment later
                SchedulePendingUp(PendingUp.Left, _down1);
                Finish();
                break;

            case Mode.RightDone:
                if (id == _id1)
                {
                    Finish();
                }

                break;

            case Mode.Scrolling:
                EndScrollFinger(id);
                break;

            case Mode.Ignoring:
                if (id == _id1)
                {
                    Finish();
                }

                break;
        }
    }

    /// <summary>The touch was cancelled (for example pointer capture was lost). Never produces a click on its own.</summary>
    public void Cancel(int id)
    {
        switch (_mode)
        {
            case Mode.Left:
                if (id == _id1)
                {
                    ReleaseLeft(_dragging ? _last1 : _down1);
                }

                break;

            case Mode.Undecided:
            case Mode.RightDone:
            case Mode.Ignoring:
                if (id == _id1)
                {
                    _hold.Stop();
                    Finish();
                }
                break;

            case Mode.Scrolling:
                EndScrollFinger(id);
                break;
        }
    }

    // ---- state changes ----

    void PressLeft()
    {
        Inject.LeftDown(_down1);
        _mode = Mode.Left;
    }

    void ReleaseLeft(Point at)
    {
        Inject.LeftUp(at);
        Finish();
    }

    void Finish()
    {
        _mode = Mode.Idle;
        _id1 = _id2 = -1;
        _dragging = false;
        if (_pendingUp == PendingUp.None)
        {
            Ended?.Invoke();
        }
    }

    void OnHold()
    {
        _hold.Stop();
        if (_mode != Mode.Undecided)
        {
            return;
        }

        if (_opts.RightClick)
        {
            Inject.RightDown(_down1);
            SchedulePendingUp(PendingUp.Right, _down1);
            _mode = Mode.RightDone; // the finger is still down; its lift (and any wobble) is ignored
        }
        else
        {
            PressLeft(); // scroll only: no second finger showed up, so this is an ordinary press
        }
    }

    // ---- delayed button release (so a tap is a real press, not a zero-length blip) ----

    void SchedulePendingUp(PendingUp kind, Point at)
    {
        FlushPendingUp();
        _pendingUp = kind;
        _pendingPt = at;
        _release.Stop();
        _release.Start();
    }

    void FlushPendingUp()
    {
        if (_pendingUp == PendingUp.None)
        {
            return;
        }

        _release.Stop();
        if (_pendingUp == PendingUp.Left)
        {
            Inject.LeftUp(_pendingPt);
        }
        else
        {
            Inject.RightUp(_pendingPt);
        }

        _pendingUp = PendingUp.None;
    }

    // ---- two-finger scrolling ----

    void BeginScroll()
    {
        _hold.Stop();
        _mode = Mode.Scrolling;
        _scrollLast = Centroid();
        _remX = _remY = 0;
        Inject.Move(_scrollLast); // wheel events go to whatever is under the cursor
    }

    void ScrollToCentroid()
    {
        var c = Centroid();
        _remX += c.X - _scrollLast.X;
        _remY += c.Y - _scrollLast.Y;
        _scrollLast = c;

        // Natural (touch-style) direction: fingers moving down scroll up, fingers moving left scroll right.
        int v = (int)(_remY / ScrollPixelsPerNotch);
        if (v != 0)
        {
            Inject.Wheel(v * WheelDelta);
            _remY -= v * ScrollPixelsPerNotch;
        }

        int h = (int)(-_remX / ScrollPixelsPerNotch);
        if (h != 0)
        {
            Inject.HWheel(h * WheelDelta);
            _remX += h * ScrollPixelsPerNotch;
        }
    }

    // When either scrolling finger lifts, scrolling ends; the other finger is ignored until it lifts too.
    void EndScrollFinger(int id)
    {
        if (id != _id1 && id != _id2)
        {
            return;
        }

        _id1 = id == _id1 ? _id2 : _id1;
        _id2 = -1;
        _mode = Mode.Ignoring;
    }

    Point Centroid() => new((_last1.X + _last2.X) / 2, (_last1.Y + _last2.Y) / 2);

    static double Distance(Point a, Point b)
    {
        double dx = a.X - b.X, dy = a.Y - b.Y;
        return Math.Sqrt(dx * dx + dy * dy);
    }

    public void Dispose()
    {
        _hold.Dispose();
        _release.Dispose();
    }
}
