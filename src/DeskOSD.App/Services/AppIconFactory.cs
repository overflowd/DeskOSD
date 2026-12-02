using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DeskOSD.App.Services;

internal static class AppIconFactory
{
    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(IntPtr hIcon);

    public static Icon CreateMonitorIcon(int size = 32)
    {
        using var bitmap = CreateMonitorBitmap(size);
        var hIcon = bitmap.GetHicon();
        try
        {
            using var temp = Icon.FromHandle(hIcon);
            return (Icon)temp.Clone();
        }
        finally
        {
            DestroyIcon(hIcon);
        }
    }

    public static ImageSource CreateWindowIconSource()
    {
        using var bitmap = CreateMonitorBitmap(32);
        var hBitmap = bitmap.GetHbitmap();
        try
        {
            var source = Imaging.CreateBitmapSourceFromHBitmap(
                hBitmap,
                IntPtr.Zero,
                Int32Rect.Empty,
                BitmapSizeOptions.FromEmptyOptions());
            source.Freeze();
            return source;
        }
        finally
        {
            DeleteObject(hBitmap);
        }
    }

    [DllImport("gdi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeleteObject(IntPtr hObject);

    private static Bitmap CreateMonitorBitmap(int size)
    {
        var bmp = new Bitmap(size, size);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(System.Drawing.Color.Transparent);

        var pad = Math.Max(2, size / 10);
        var bezelRect = new Rectangle(pad, pad, size - (pad * 2), (int)(size * 0.62));
        using var frameBrush = new SolidBrush(System.Drawing.Color.FromArgb(255, 0, 120, 212));
        using var screenBrush = new SolidBrush(System.Drawing.Color.FromArgb(255, 24, 30, 38));
        using var sliderPen = new System.Drawing.Pen(System.Drawing.Color.FromArgb(255, 240, 246, 252), Math.Max(1.5f, size / 16f))
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round
        };
        using var knobBrush = new SolidBrush(System.Drawing.Color.FromArgb(255, 96, 205, 255));

        g.FillRectangle(frameBrush, bezelRect);
        var innerPad = Math.Max(2, size / 12);
        var screenRect = new Rectangle(
            bezelRect.X + innerPad,
            bezelRect.Y + innerPad,
            bezelRect.Width - (innerPad * 2),
            bezelRect.Height - (innerPad * 2));
        g.FillRectangle(screenBrush, screenRect);

        // Two mini slider bars inside the monitor glyph
        var y1 = screenRect.Y + (screenRect.Height / 3);
        var y2 = screenRect.Y + ((screenRect.Height * 2) / 3);
        var xLeft = screenRect.X + innerPad;
        var xRight = screenRect.Right - innerPad;
        g.DrawLine(sliderPen, xLeft, y1, xRight, y1);
        g.DrawLine(sliderPen, xLeft, y2, xRight, y2);

        var r = Math.Max(2, size / 12);
        var k1 = xLeft + (int)((xRight - xLeft) * 0.68);
        var k2 = xLeft + (int)((xRight - xLeft) * 0.35);
        g.FillEllipse(knobBrush, k1 - r, y1 - r, r * 2, r * 2);
        g.FillEllipse(knobBrush, k2 - r, y2 - r, r * 2, r * 2);

        // Stand neck and base
        var neckW = Math.Max(3, size / 6);
        var neckH = Math.Max(2, size / 8);
        var neckX = (size - neckW) / 2;
        var neckY = bezelRect.Bottom;
        g.FillRectangle(frameBrush, neckX, neckY, neckW, neckH);

        var baseW = (int)(size * 0.48);
        var baseH = Math.Max(2, size / 12);
        var baseX = (size - baseW) / 2;
        var baseY = Math.Min(size - baseH - 1, neckY + neckH);
        g.FillRectangle(frameBrush, baseX, baseY, baseW, baseH);

        return bmp;
    }
}
