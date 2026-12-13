using System.Drawing.Drawing2D;
using System.Drawing.Text;
using GameTouchLayer.Native;
using GameTouchLayer.Settings;

namespace GameTouchLayer.Overlay;

/// <summary>
/// Small click-through label shown in a corner of the screen while a configured game is in front.
/// It is its own window (the touch overlay is nearly transparent, so anything drawn inside it would be
/// invisible) and is drawn with per-pixel alpha, so the black box behind the text can be made more or
/// less see-through while the text itself stays solid.
/// </summary>
sealed class DebugBadge : Form
{
    const uint ULW_ALPHA = 0x00000002;

    string _text = "";
    int _boxOpacityPercent = AppSettings.DefaultAppNameBoxOpacity;
    bool _dirty = true;

    public DebugBadge()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        TopMost = true;
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            // Layered (we draw it ourselves with per-pixel alpha), click-through and never activated,
            // so it can't interfere with touch or the game.
            cp.ExStyle |= NativeMethods.WS_EX_LAYERED
                        | NativeMethods.WS_EX_TOOLWINDOW
                        | NativeMethods.WS_EX_NOACTIVATE
                        | NativeMethods.WS_EX_TRANSPARENT;
            return cp;
        }
    }

    /// <summary>How opaque the black box behind the text is, 0-100 (%). The text is always fully opaque.</summary>
    public void SetBoxOpacityPercent(int percent)
    {
        percent = AppSettings.ClampBoxOpacity(percent);
        if (percent == _boxOpacityPercent) return;
        _boxOpacityPercent = percent;
        _dirty = true;
        if (Visible) Render();
    }

    /// <summary>
    /// Shows (or updates) the badge with <paramref name="text"/> in the chosen corner of <paramref name="screen"/>.
    /// <paramref name="edgeOffset"/> pushes it away from the top/bottom edge so another window can share the corner.
    /// </summary>
    public void ShowAtCorner(string text, Rectangle screen, BadgePosition position, int edgeOffset = 0)
    {
        if (text != _text)
        {
            _text = text;
            _dirty = true;
        }

        _ = Handle; // the window has to exist before we can draw into it
        if (_dirty) Render();
        if (!Visible) Show();

        var target = CornerLayout.Place(screen, Size, position, edgeOffset);
        if (Location != target) Location = target;
    }

    // Draws the text on a translucent black box into a 32-bit bitmap and hands it to Windows as the window's pixels.
    void Render()
    {
        float scale = DeviceDpi / 96f;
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

        if (Size.Width != width || Size.Height != height) Size = new Size(width, height);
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
            NativeMethods.UpdateLayeredWindow(Handle, screenDc, IntPtr.Zero, ref size, memoryDc, ref source, 0, ref blend, ULW_ALPHA);
        }
        finally
        {
            if (oldBitmap != IntPtr.Zero) NativeMethods.SelectObject(memoryDc, oldBitmap);
            if (hBitmap != IntPtr.Zero) NativeMethods.DeleteObject(hBitmap);
            NativeMethods.DeleteDC(memoryDc);
            NativeMethods.ReleaseDC(IntPtr.Zero, screenDc);
        }
    }
}
