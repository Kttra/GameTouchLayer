namespace GameTouchLayer.Native;

/// <summary>
/// Hides the Windows pointer by swapping the system cursors for a blank one. Needed because the overlay
/// steps aside during a touch, so the game decides what the pointer looks like. Cursors a game draws
/// itself are not affected. <see cref="ForceRestore"/> runs at launch in case a killed copy left it hidden.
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
        if (hidden)
        {
            Hide();
        }
        else
        {
            Restore();
        }
    }

    public static void Hide()
    {
        if (_hidden)
        {
            return;
        }

        Apply();
        _hidden = true;
    }

    /// <summary>Re-applies the blank cursors if hidden; something may have reloaded the cursor scheme.</summary>
    public static void Reapply()
    {
        if (_hidden)
        {
            Apply();
        }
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
            {
                System.Diagnostics.Debug.WriteLine($"CursorHider: SetSystemCursor failed for {id}");
            }
        }
    }

    /// <summary>Puts the user's normal cursors back if we had hidden them.</summary>
    public static void Restore()
    {
        if (!_hidden)
        {
            return;
        }

        ForceRestore();
    }

    /// <summary>Reloads the user's cursor scheme, even if this copy didn't hide it.</summary>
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
