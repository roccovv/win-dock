using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using PixelFormats = System.Windows.Media.PixelFormats;
using System.Windows.Media.Imaging;
using System.Windows.Forms;
using DrawingImage = System.Drawing.Image;

namespace PebbleDock;

// Reconstruct just the wallpaper under the Dock. Application windows and the Dock itself never enter the sample.
internal static class DesktopWallpaper
{
    public static BitmapSource? Sample(Rectangle sample)
    {
        IDesktopWallpaper? desktop = null;
        try
        {
            desktop = (IDesktopWallpaper)new DesktopWallpaperCom();
            desktop.GetMonitorDevicePathCount(out var count);
            for (uint i = 0; i < count; i++)
            {
                desktop.GetMonitorDevicePathAt(i, out var id);
                desktop.GetMonitorRECT(id, out var r);
                if (r.Left != 0 || r.Top != 0) continue; // Dock lives on the primary display.
                desktop.GetWallpaper(id, out var path);
                if (string.IsNullOrEmpty(path)) return null; // Solid-color desktop.
                desktop.GetPosition(out var position);
                desktop.GetBackgroundColor(out var color);
                var bounds = position == Position.Span ? SystemInformation.VirtualScreen
                    : Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom);
                using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                using var wallpaper = DrawingImage.FromStream(stream);
                return Render(wallpaper, bounds, sample, position, ColorTranslator.FromWin32(color));
            }
            return null;
        }
        catch (Exception e) when (e is COMException || e is IOException || e is UnauthorizedAccessException ||
                                  e is ArgumentException || e is ExternalException || e is OutOfMemoryException)
        {
            return null; // Unsupported image or shell replacement: retain the transparent background.
        }
        finally { if (desktop != null) Marshal.ReleaseComObject(desktop); }
    }

    internal enum Position { Center, Tile, Stretch, Fit, Fill, Span }

    internal static BitmapSource Render(DrawingImage wallpaper, Rectangle bounds, Rectangle sample,
        Position position, System.Drawing.Color color)
    {
        using var strip = new Bitmap(sample.Width, sample.Height, PixelFormat.Format32bppRgb);
        using (var g = Graphics.FromImage(strip))
        {
            g.Clear(color);
            g.TranslateTransform(-sample.X, -sample.Y);
            if (position == Position.Tile)
            {
                using var tiles = new TextureBrush(wallpaper, WrapMode.Tile);
                g.FillRectangle(tiles, sample);
            }
            else
            {
                float width = wallpaper.Width, height = wallpaper.Height;
                float sx = bounds.Width / width, sy = bounds.Height / height;
                if (position == Position.Stretch) { width = bounds.Width; height = bounds.Height; }
                else if (position != Position.Center)
                {
                    var scale = position == Position.Fit ? Math.Min(sx, sy) : Math.Max(sx, sy);
                    width *= scale;
                    height *= scale;
                }
                var dest = new RectangleF(bounds.X + (bounds.Width - width) / 2, bounds.Y + (bounds.Height - height) / 2, width, height);
                g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                g.DrawImage(wallpaper, dest);
            }
        }
        var data = strip.LockBits(new Rectangle(0, 0, strip.Width, strip.Height), ImageLockMode.ReadOnly, strip.PixelFormat);
        try
        {
            var image = BitmapSource.Create(strip.Width, strip.Height, 96, 96, PixelFormats.Bgr32, null,
                data.Scan0, data.Stride * strip.Height, data.Stride);
            image.Freeze();
            return image;
        }
        finally { strip.UnlockBits(data); }
    }

    [ComImport, Guid("C2CF3110-460E-4FC1-B9D0-8A1C0C9CC4BD")] private class DesktopWallpaperCom { }
    [StructLayout(LayoutKind.Sequential)] private struct NativeRect { public int Left, Top, Right, Bottom; }
    [ComImport, Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDesktopWallpaper
    {
        void SetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string id, [MarshalAs(UnmanagedType.LPWStr)] string path);
        void GetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string id, [MarshalAs(UnmanagedType.LPWStr)] out string path);
        void GetMonitorDevicePathAt(uint index, [MarshalAs(UnmanagedType.LPWStr)] out string id);
        void GetMonitorDevicePathCount(out uint count);
        void GetMonitorRECT([MarshalAs(UnmanagedType.LPWStr)] string id, out NativeRect rect);
        void SetBackgroundColor(int color);
        void GetBackgroundColor(out int color);
        void SetPosition(Position position);
        void GetPosition(out Position position);
    }
}
