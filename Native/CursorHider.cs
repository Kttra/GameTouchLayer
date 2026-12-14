namespace GameTouchLayer.Native;

/// <summary>
/// Hides the Windows mouse pointer everywhere by swapping the system cursor images for a blank one,
/// and puts the user's real cursors back afterwards.
///
/// Why this is needed: while a touch is being replayed the overlay steps aside so the click reaches the
/// game, which means the game (not the overlay) decides what the pointer looks like, and it shows the
/// normal arrow. Replacing the system cursors hides it no matter which window is underneath.
/// Cursors that a game draws itself (its own custom cursor image) are not affected.
///
/// The swap only lasts for the Windows session, and <see cref="ForceRestore"/> is called at every launch
/// so a copy that was killed while the pointer was hidden can't leave it invisible.
/// </summary>
static class CursorHider
{
    const uint SPI_SETCURSORS = 0x0057;

    // OCR_* ids of the standard system cursors: normal, I-beam, wait, cross, up arrow, the four sizing
    // arrows, size-all, "no", hand and app-starting.
    static readonly uint[] SystemCursorIds =
    {
        32512, 32513, 32514, 32515, 32516,
        32642, 32643, 32644, 32645, 32646,
        32648, 32649, 32650
    };

    static bool _hidden;

    /// <summary>Hides (true) or restores (false) the pointer. Safe to call repeatedly.</summary>
    public static void Set(bool hidden)
    {
        if (hidden) Hide();
        else Restore();
    }

    public static void Hide()
    {
        if (_hidden) return;
        Apply();
        _hidden = true;
    }

    /// <summary>
    /// Swaps the blank cursors in again if they are currently hidden. Something outside this app (a game, a
    /// touch/mouse input-mode switch, a settings broadcast) can reload the user's cursor scheme and bring the
    /// white arrow back while <see cref="_hidden"/> still says hidden, so this is called after every touch.
    /// </summary>
    public static void Reapply()
    {
        if (_hidden) Apply();
    }

    static void Apply()
    {
        foreach (uint id in SystemCursorIds)
        {
            IntPtr blank = CreateBlankCursor();
            if (blank == IntPtr.Zero)
            {
                System.Diagnostics.Debug.WriteLine($"CursorHider: CreateCursor failed for {id}");
                continue;
            }
            if (!NativeMethods.SetSystemCursor(blank, id)) // the system takes ownership of the handle when it succeeds
                System.Diagnostics.Debug.WriteLine($"CursorHider: SetSystemCursor failed for {id}");
        }
    }

    /// <summary>Puts the user's normal cursors back if we had hidden them.</summary>
    public static void Restore()
    {
        if (!_hidden) return;
        ForceRestore();
    }

    /// <summary>Reloads the user's cursor scheme whether or not this copy hid it (also repairs a previous copy that was killed).</summary>
    public static void ForceRestore()
    {
        NativeMethods.SystemParametersInfo(SPI_SETCURSORS, 0, IntPtr.Zero, 0);
        _hidden = false;
    }

    // A fully transparent 32x32 monochrome cursor: AND plane all 1s (keep the screen), XOR plane all 0s (add nothing).
    static IntPtr CreateBlankCursor()
    {
        var andPlane = new byte[32 * 32 / 8];
        Array.Fill(andPlane, (byte)0xFF);
        var xorPlane = new byte[32 * 32 / 8];
        return NativeMethods.CreateCursor(IntPtr.Zero, 0, 0, 32, 32, andPlane, xorPlane);
    }
}
