using System.Drawing.Drawing2D;
using System.Drawing.Text;
using GameTouchLayer.Native;
using GameTouchLayer.Settings;

namespace GameTouchLayer.Overlay;

/// <summary>
/// Small click-through label in a screen corner while a configured game is in front. It is its own window
/// drawn with per-pixel alpha, so the box can be see-through while the text stays solid.
/// </summary>
sealed class AppLabel : CornerWindow
{
    string _text = "";
    int _boxOpacityPercent = AppSettings.DefaultAppNameBoxOpacity;
    bool _dirty = true;
    uint _renderedDpi;   // the DPI the current bitmap was drawn for

    // Where the label was last asked to be, so it can put itself back after a DPI change.
    Rectangle _screen;
    ScreenCorner _corner;
    int _edgeOffset;

    // Layered (drawn with per-pixel alpha) and click-through, so it can't interfere with touch or the game.
    protected override int ExtraExStyle => NativeMethods.WS_EX_LAYERED | NativeMethods.WS_EX_TRANSPARENT;

    /// <summary>How opaque the black box behind the text is, 0-100 (%). The text is always fully opaque.</summary>
    public void SetBoxOpacityPercent(int percent)
    {
        percent = AppSettings.ClampBoxOpacity(percent);
        if (percent == _boxOpacityPercent)
        {
            return;
        }

        _boxOpacityPercent = percent;
        _dirty = true;
        if (Visible)
        {
            Render();
        }
    }

    /// <summary>
    /// Shows or updates the label in a corner of <paramref name="screen"/>; <paramref name="edgeOffset"/>
    /// leaves room for another window in the same corner.
    /// </summary>
    public void ShowAtCorner(string text, Rectangle screen, ScreenCorner corner, int edgeOffset = 0)
    {
        _screen = screen;
        _corner = corner;
        _edgeOffset = edgeOffset;

        if (text != _text)
        {
            _text = text;
            _dirty = true;
        }

        if (!IsHandleCreated)
        {
            // Create the window on its target monitor so it starts with that monitor's DPI.
            Location = CornerLayout.Place(screen, Size, corner, edgeOffset);
            _ = Handle; // the window has to exist before we can draw into it
            _dirty = true;
        }

        if (_dirty)
        {
            Render();
        }

        Reposition();
        if (!Visible)
        {
            Show();
        }

        // A DPI change means a different bitmap size: redraw and place again.
        if (CurrentDpi() != _renderedDpi)
        {
            Render();
            Reposition();
        }
    }

    void Reposition() => PlaceInCorner(_screen, _corner, _edgeOffset);

    // The DPI of the monitor the window is on right now (DeviceDpi can lag behind, see WndProc).
    uint CurrentDpi()
    {
        uint dpi = IsHandleCreated ? NativeMethods.GetDpiForWindow(Handle) : 0;
        return dpi != 0 ? dpi : (uint)DeviceDpi;
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == NativeMethods.WM_DPICHANGED)
        {
            // The size comes from our bitmap, so don't let WinForms rescale; redraw for the new DPI instead.
            m.Result = IntPtr.Zero;
            if (Visible && CurrentDpi() != _renderedDpi)
            {
                Render();
                Reposition();
            }

            return;
        }

        base.WndProc(ref m);
    }

    // Draws the text on a translucent black box into a 32-bit bitmap and hands it to Windows as the window's pixels.
    void Render()
    {
        uint dpi = CurrentDpi();
        float scale = dpi / 96f;
        _renderedDpi = dpi;
        int padX = (int)Math.Round(8 * scale);
        int padY = (int)Math.Round(4 * scale);

        using var font = new Font("Segoe UI", 9f * scale);
        var format = StringFormat.GenericTypographic;

        SizeF textSize;
        using (var measureBitmap = new Bitmap(1, 1))
        using (var measure = Graphics.FromImage(measureBitmap))
        {
            measure.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            textSize = measure.MeasureString(_text, font, int.MaxValue, format);
        }

        int width = (int)Math.Ceiling(textSize.Width) + 2 * padX;
        int height = (int)Math.Ceiling(textSize.Height) + 2 * padY;

        using var bitmap = new Bitmap(width, height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bitmap))
        {
            g.Clear(Color.Transparent);
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

            int boxAlpha = (int)Math.Round(_boxOpacityPercent * 255 / 100.0);
            using var boxBrush = new SolidBrush(Color.FromArgb(boxAlpha, 0, 0, 0));
            g.FillRectangle(boxBrush, 0, 0, width, height);

            using var textBrush = new SolidBrush(Color.Lime);
            g.DrawString(_text, font, textBrush, new PointF(padX, padY), format);
        }

        if (Size.Width != width || Size.Height != height)
        {
            Size = new Size(width, height);
        }

        UpdateWindowFromBitmap(bitmap);
        _dirty = false;
    }

    void UpdateWindowFromBitmap(Bitmap bitmap)
    {
        IntPtr screenDc = NativeMethods.GetDC(IntPtr.Zero);
        IntPtr memoryDc = NativeMethods.CreateCompatibleDC(screenDc);
        IntPtr hBitmap = IntPtr.Zero;
        IntPtr oldBitmap = IntPtr.Zero;
        try
        {
            hBitmap = bitmap.GetHbitmap(Color.FromArgb(0));
            oldBitmap = NativeMethods.SelectObject(memoryDc, hBitmap);

            var size = new SIZE { cx = bitmap.Width, cy = bitmap.Height };
            var source = new POINT();
            var blend = new BLENDFUNCTION
            {
                BlendOp = 0,              // AC_SRC_OVER
                BlendFlags = 0,
                SourceConstantAlpha = 255,
                AlphaFormat = 1           // AC_SRC_ALPHA: use the bitmap's own per-pixel alpha
            };
            NativeMethods.UpdateLayeredWindow(Handle, screenDc, IntPtr.Zero, ref size, memoryDc, ref source, 0, ref blend, NativeMethods.ULW_ALPHA);
        }
        finally
        {
            if (oldBitmap != IntPtr.Zero)
            {
                NativeMethods.SelectObject(memoryDc, oldBitmap);
            }

            if (hBitmap != IntPtr.Zero)
            {
                NativeMethods.DeleteObject(hBitmap);
            }

            NativeMethods.DeleteDC(memoryDc);
            NativeMethods.ReleaseDC(IntPtr.Zero, screenDc);
        }
    }
}
