using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;

namespace Aviqualizer
{
    /// <summary>
    /// Renders the bars mark in the active theme colour. The .ico in Assets is the fixed
    /// orange build-time icon; the tray and the taskbar use these so they follow the
    /// colour the user picked in Settings.
    /// </summary>
    public static class AppIcon
    {
        // same shapes as Installer/make-icon.ps1, expressed in fractions of the tile
        private static readonly float[] Heights = { 0.71f, 1.00f, 0.86f, 0.62f };

        private static readonly (float Position, int R, int G, int B)[] BarStops =
        {
            (0.00f, 255, 235, 190),
            (0.16f, 255, 208, 135),
            (0.32f, 255, 185, 97),
            (0.46f, 255, 168, 70),
            (0.60f, 255, 149, 47),
            (0.70f, 255, 138, 36),
            (0.80f, 255, 128, 25),
            (0.88f, 246, 114, 16),
            (0.94f, 227, 102, 18),
            (1.00f, 214, 93, 20)
        };

        // the retro palette draws the bars as the spectrum ladder itself: green at the foot,
        // amber in the middle, red at the peak
        private static readonly (float Position, int R, int G, int B)[] RetroBarStops =
        {
            (0.00f, 0xFF, 0x2A, 0x14),
            (0.06f, 0xFF, 0x2A, 0x14),
            (0.16f, 0xFF, 0x2A, 0x14),
            (0.30f, 0xFF, 0xD4, 0x00),
            (0.46f, 0xFF, 0xD4, 0x00),
            (0.58f, 0xFF, 0xD4, 0x00),
            (0.66f, 0x22, 0xD4, 0x0F),
            (1.00f, 0x22, 0xD4, 0x0F)
        };

        public static Bitmap Draw(int size)
        {
            var bitmap = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using Graphics g = Graphics.FromImage(bitmap);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.Clear(Color.Transparent);

            float radius = Math.Max(2f, size * 0.20f);
            using (GraphicsPath tile = RoundedRect(0, 0, size, size, radius))
            using (var background = new SolidBrush(Themed(7, 3, 2)))
            {
                g.FillPath(background, tile);
            }

            float left = size * 0.15f;
            float right = size * 0.85f;
            float baseline = size * 0.80f;
            float barWidth = (right - left) * 0.215f;
            float gap = (right - left - 4 * barWidth) / 3f;
            float maxHeight = baseline - size * 0.14f;
            float barRadius = Math.Max(1f, barWidth / 2f);

            for (int i = 0; i < Heights.Length; i++)
            {
                float x = left + i * (barWidth + gap);
                float height = Math.Max(barWidth, maxHeight * Heights[i]);
                float top = baseline - height;

                using GraphicsPath bar = BarPath(x, top, barWidth, height, barRadius, baseline);
                using var brush = new LinearGradientBrush(
                    new PointF(x, top),
                    new PointF(x, baseline),
                    Color.White,
                    Color.Black);

                bool retro = Theme.IsRetro;
                (float Position, int R, int G, int B)[] stops = retro ? RetroBarStops : BarStops;

                var blend = new ColorBlend(stops.Length);
                var positions = new float[stops.Length];
                var colors = new Color[stops.Length];
                for (int s = 0; s < stops.Length; s++)
                {
                    positions[s] = stops[s].Position;
                    colors[s] = retro
                        ? Color.FromArgb(255, stops[s].R, stops[s].G, stops[s].B)
                        : Themed(stops[s].R, stops[s].G, stops[s].B);
                }

                blend.Positions = positions;
                blend.Colors = colors;
                brush.InterpolationColors = blend;
                g.FillPath(brush, bar);
            }

            float floorHeight = Math.Max(1f, size * 0.045f);
            using (var floor = new LinearGradientBrush(
                new PointF(left, baseline),
                new PointF(left, baseline + floorHeight),
                Theme.IsRetro ? System.Drawing.Color.FromArgb(255, 0x22, 0xD4, 0x0F) : Themed(248, 182, 107),
                Theme.IsRetro ? System.Drawing.Color.FromArgb(255, 0x22, 0xD4, 0x0F) : Themed(234, 179, 107)))
            {
                g.FillRectangle(floor, left, baseline, right - left, floorHeight);
            }

            return bitmap;
        }

        /// <summary>HICON for Shell_NotifyIcon; the caller owns (and destroys) it.</summary>
        public static IntPtr CreateHandle(int size)
        {
            try
            {
                using Bitmap bitmap = Draw(size);
                return bitmap.GetHicon();
            }
            catch
            {
                return IntPtr.Zero;
            }
        }

        /// <summary>WPF window icon (what the taskbar draws).</summary>
        public static BitmapSource CreateImageSource(int size)
        {
            try
            {
                using Bitmap bitmap = Draw(size);
                IntPtr handle = bitmap.GetHicon();
                try
                {
                    BitmapSource source = Imaging.CreateBitmapSourceFromHIcon(
                        handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                    source.Freeze();
                    return source;
                }
                finally
                {
                    DestroyIcon(handle);
                }
            }
            catch
            {
                return null;
            }
        }

        private static Color Themed(int r, int g, int b)
            => Theme.Shift(System.Windows.Media.Color.FromRgb((byte)r, (byte)g, (byte)b)).ToDrawing();

        private static GraphicsPath RoundedRect(float x, float y, float w, float h, float r)
        {
            float d = r * 2;
            var path = new GraphicsPath();
            path.AddArc(x, y, d, d, 180, 90);
            path.AddArc(x + w - d, y, d, d, 270, 90);
            path.AddArc(x + w - d, y + h - d, d, d, 0, 90);
            path.AddArc(x, y + h - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        private static GraphicsPath BarPath(float x, float top, float w, float h, float r, float baseline)
        {
            float d = r * 2;
            var path = new GraphicsPath();
            path.AddArc(x, top, d, d, 180, 90);
            path.AddArc(x + w - d, top, d, d, 270, 90);
            path.AddLine(x + w, baseline, x, baseline);
            path.CloseFigure();
            return path;
        }

        private static Color ToDrawing(this System.Windows.Media.Color color)
            => Color.FromArgb(color.A, color.R, color.G, color.B);

        [DllImport("user32.dll")]
        private static extern bool DestroyIcon(IntPtr icon);
    }
}
