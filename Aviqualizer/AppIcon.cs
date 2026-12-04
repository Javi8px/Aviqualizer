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
    /// Renders the segmented bars mark in the active theme colour. The .ico in Assets is the
    /// fixed orange build-time icon; the tray, taskbar and the header use these so they follow
    /// the colour the user picked in Settings.
    /// </summary>
    public static class AppIcon
    {
        // same silhouette as the original mark: four bars, these fractions of the tallest
        private static readonly float[] Heights = { 0.71f, 1.00f, 0.86f, 0.62f };

        // the spectrum-ladder ramp, sampled once per segment: deep ember at the top, a pale
        // band just above the middle, then the theme's accent down to the baseline
        private static readonly (float Position, int R, int G, int B)[] BarStops =
        {
            (0.00f, 0x4A, 0x1E, 0x08),
            (0.10f, 0x7A, 0x32, 0x0C),
            (0.18f, 0xC8, 0x5C, 0x12),
            (0.22f, 0xFF, 0xD9, 0xA0),
            (0.31f, 0xFF, 0xD9, 0xA0),
            (0.42f, 0xFF, 0x9A, 0x2E),
            (0.65f, 0xFF, 0x8A, 0x22),
            (0.85f, 0xFF, 0x8A, 0x22),
            (1.00f, 0xFF, 0xA8, 0x46)
        };

        // the retro palette is the spectrum ladder itself: green at the foot,
        // amber in the middle, red at the peak
        private static readonly (float Position, int R, int G, int B)[] RetroBarStops =
        {
            (0.00f, 0xB0, 0x16, 0x08),
            (0.10f, 0xFF, 0x2A, 0x14),
            (0.38f, 0xFF, 0x2A, 0x14),
            (0.46f, 0xFF, 0xD4, 0x00),
            (0.68f, 0xFF, 0xD4, 0x00),
            (0.76f, 0x22, 0xD4, 0x0F),
            (1.00f, 0x22, 0xD4, 0x0F)
        };

        /// <summary>
        /// Renders the mark. <paramref name="glass"/> is the clear housing used inside the app
        /// (header and compact bar); the shipped icon keeps the original dark tile, because a
        /// transparent housing disappears on a light desktop and reads as a frame on a dark one.
        /// </summary>
        public static Bitmap Draw(int size, bool glass = true, Palette palette = null)
        {
            // the theme row draws one mark per palette, so the colour family is a parameter rather
            // than whatever happens to be active; everything else passes nothing and gets the current
            palette ??= Theme.Current;
            var bitmap = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using Graphics g = Graphics.FromImage(bitmap);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.Clear(Color.Transparent);

            // The mark sits in a clear glass housing: a wafer of frost, then the bars,
            // then the surface light over everything — rim, sheen, hairline and a halo
            // outside the tile. Drawn in two passes so the glass sits on the artwork the
            // way it would on a real plate rather than behind it.
            float radius = Math.Max(2f, size * 0.20f);
            using (GraphicsPath tile = RoundedRect(0, 0, size, size, radius))
            {
                if (glass)
                {
                    DrawGlassFrost(g, tile, size);
                }
                else
                {
                    using var tileBrush = new SolidBrush(Color.FromArgb(255, 7, 3, 2));
                    g.FillPath(tileBrush, tile);
                }
            }

            float left = size * 0.15f;
            float right = size * 0.85f;
            float baseline = size * 0.80f;
            float barWidth = (right - left) * 0.215f;
            float gap = (right - left - 4 * barWidth) / 3f;
            float maxHeight = baseline - size * 0.14f;

            // fewer, thicker steps at icon sizes; the full ladder once there is room for it
            int rows = RowsFor(size);
            float pitch = maxHeight / rows;
            float segmentGap = Math.Max(0.55f, pitch * 0.16f);
            float segmentHeight = pitch - segmentGap;
            float segmentRadius = Math.Max(0.4f, Math.Min(barWidth, segmentHeight) * 0.22f);

            bool retro = palette.Key.Equals("retro", StringComparison.OrdinalIgnoreCase);
            (float Position, int R, int G, int B)[] stops = retro ? RetroBarStops : BarStops;

            for (int i = 0; i < Heights.Length; i++)
            {
                int count = Math.Clamp((int)Math.Round(Heights[i] * rows), 2, rows);
                float x = left + i * (barWidth + gap);

                // bars grow up from the baseline, so a short bar starts further down the ramp
                for (int row = rows - count; row < rows; row++)
                {
                    float cellTop = baseline - (rows - row) * pitch;
                    float y = cellTop + segmentGap / 2f;

                    Color colour = RampColor(stops, (row + 0.5f) / rows, palette);
                    using GraphicsPath segment = RoundedRect(
                        x, y, barWidth, Math.Max(0.6f, segmentHeight), segmentRadius);
                    using var brush = new SolidBrush(colour);
                    g.FillPath(brush, segment);
                }
            }

            // slim cream floor line under the bars, as on the original mark
            float floorHeight = Math.Max(1f, size * 0.035f);
            using (GraphicsPath floor = RoundedRect(
                left, baseline, right - left, floorHeight, floorHeight / 2f))
            using (var brush = new SolidBrush(RampColor(stops, 1f, palette)))
            {
                g.FillPath(brush, floor);
            }

            if (glass)
            {
                using GraphicsPath tile = RoundedRect(0, 0, size, size, radius);
                DrawGlassSurface(g, tile, size);
            }

            return bitmap;
        }

        /// <summary>A wafer of frost, so the surface exists even on a black background.</summary>
        private static void DrawGlassFrost(Graphics g, GraphicsPath tile, float size)
        {
            var bounds = new RectangleF(0, 0, size, size);
            double k = size >= 48f ? 1.0 : 0.85;

            using var frost = new LinearGradientBrush(bounds, Color.White, Color.White, 90f)
            {
                InterpolationColors = new ColorBlend
                {
                    Colors = new[]
                    {
                        Color.FromArgb((int)Math.Round(30 * k), 255, 255, 255),
                        Color.FromArgb((int)Math.Round(12 * k), 255, 255, 255),
                        Color.FromArgb((int)Math.Round(8 * k), 235, 252, 246),
                        Color.FromArgb((int)Math.Round(20 * k), 255, 255, 255)
                    },
                    Positions = new[] { 0f, 0.45f, 0.75f, 1f }
                }
            };

            g.FillPath(frost, tile);
        }

        /// <summary>
        /// The surface light, drawn over the artwork: rim lit at the top left, two
        /// specular sweeps, an inner shade that gives the edge thickness, and a halo that
        /// only exists outside the tile. Parts that would be noise at small sizes are
        /// skipped, and every alpha is trimmed a little below 48 px.
        /// </summary>
        private static void DrawGlassSurface(Graphics g, GraphicsPath tile, float size)
        {
            var bounds = new RectangleF(0, 0, size, size);
            float radius = Math.Max(2f, size * 0.20f);

            // the alphas are dialled back at tiny sizes, where a full rim would swamp the bars
            double k = size >= 48f ? 1.0 : 0.85;
            int A(int alpha) => (int)Math.Round(alpha * k);

            if (size >= 24f)
            {
                using var shadow = new SolidBrush(Color.FromArgb(A(26), 0, 0, 0));
                int steps = size >= 48f ? 6 : 3;
                for (int i = steps; i >= 1; i--)
                {
                    float grow = i * 1.15f;
                    using GraphicsPath halo = RoundedRect(
                        -grow * 0.5f, i * 0.5f, size + grow, size + grow, radius + grow * 0.5f);
                    using var region = new Region(halo);
                    region.Exclude(tile);
                    g.FillRegion(shadow, region);
                }
            }

            if (size >= 32f)
            {
                GraphicsState state = g.Save();
                g.SetClip(tile);
                g.TranslateTransform(size / 2f, size / 2f);
                g.RotateTransform(-38f);

                FillBand(g, size * -0.10f, size * 0.62f, size, A(34));
                FillBand(g, size * 0.24f, size * 0.07f, size, A(24));

                g.Restore(state);
            }

            ColorBlend rim = new()
            {
                Colors = new[]
                {
                    Color.FromArgb(A(245), 255, 255, 255),
                    Color.FromArgb(A(120), 255, 255, 255),
                    Color.FromArgb(A(72), 205, 240, 232),
                    Color.FromArgb(A(165), 255, 255, 255)
                },
                Positions = new[] { 0f, 0.40f, 0.72f, 1f }
            };

            float rimWidth = Math.Max(1.0f, size * 0.011f);
            using (var brush = new LinearGradientBrush(bounds, Color.White, Color.White, 135f)
                   { InterpolationColors = rim })
            using (var pen = new Pen(brush, rimWidth) { Alignment = PenAlignment.Inset })
            {
                g.DrawPath(pen, tile);
            }

            // a dark hairline outside, so the tile has an edge on a white background
            using (var pen = new Pen(
                Color.FromArgb((int)Math.Max(26, 95 - size * 0.08), 0, 0, 0),
                Math.Max(0.8f, size * 0.004f)))
            {
                g.DrawPath(pen, tile);
            }

            // a shade just inside the rim: this is the line that makes the glass read as
            // having an edge at 32-64 px, where a single hairline looks like a sticker
            if (size >= 24f)
            {
                float inset = rimWidth;
                using GraphicsPath inner = RoundedRect(
                    inset, inset, size - inset * 2f, size - inset * 2f, Math.Max(1f, radius - inset));
                using var pen = new Pen(
                    Color.FromArgb(A(78), 0, 0, 0), Math.Max(0.7f, size * 0.005f));
                g.DrawPath(pen, inner);
            }

            if (size >= 64f)
            {
                float inset = rimWidth * 1.9f;
                using GraphicsPath inner = RoundedRect(
                    inset, inset, size - inset * 2f, size - inset * 2f, Math.Max(1f, radius - inset));
                using var pen = new Pen(
                    Color.FromArgb(A(46), 255, 255, 255), Math.Max(0.7f, size * 0.003f));
                g.DrawPath(pen, inner);
            }
        }

        private static void FillBand(Graphics g, float x, float width, float size, int alpha)
        {
            var band = new RectangleF(x, -size, width, size * 2f);
            using var brush = new LinearGradientBrush(band, Color.White, Color.White, 0f)
            {
                InterpolationColors = new ColorBlend
                {
                    Colors = new[]
                    {
                        Color.FromArgb(0, 255, 255, 255),
                        Color.FromArgb(alpha, 255, 255, 255),
                        Color.FromArgb(0, 255, 255, 255)
                    },
                    Positions = new[] { 0f, 0.5f, 1f }
                }
            };

            g.FillRectangle(brush, band);
        }

        private static int RowsFor(int size)
        {
            if (size <= 20) return 6;
            if (size <= 64) return 8;
            return 10;
        }

        private static Color RampColor(
            (float Position, int R, int G, int B)[] stops, float t, Palette palette)
        {
            if (t <= stops[0].Position)
                return Finish(stops[0].R, stops[0].G, stops[0].B, palette);

            for (int s = 1; s < stops.Length; s++)
            {
                if (t > stops[s].Position) continue;

                (float Position, int R, int G, int B) from = stops[s - 1];
                (float Position, int R, int G, int B) to = stops[s];
                float span = Math.Max(0.0001f, to.Position - from.Position);
                float k = (t - from.Position) / span;

                return Finish(
                    (int)Math.Round(from.R + (to.R - from.R) * k),
                    (int)Math.Round(from.G + (to.G - from.G) * k),
                    (int)Math.Round(from.B + (to.B - from.B) * k),
                    palette);
            }

            (float Position, int R, int G, int B) last = stops[stops.Length - 1];
            return Finish(last.R, last.G, last.B, palette);
        }

        private static Color Finish(int r, int g, int b, Palette palette)
            => palette.Key.Equals("retro", StringComparison.OrdinalIgnoreCase)
                ? Color.FromArgb(255, r, g, b)
                : Themed(r, g, b, palette);

        /// <summary>HICON for Shell_NotifyIcon; the caller owns (and destroys) it.</summary>
        public static IntPtr CreateHandle(int size, bool glass = true)
        {
            try
            {
                using Bitmap bitmap = Draw(size, glass);
                return bitmap.GetHicon();
            }
            catch
            {
                return IntPtr.Zero;
            }
        }

        /// <summary>WPF window icon (what the taskbar draws).</summary>
        public static BitmapSource CreateImageSource(int size, bool glass = true, Palette palette = null)
        {
            try
            {
                using Bitmap bitmap = Draw(size, glass, palette);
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

        private static Color Themed(int r, int g, int b, Palette palette)
            => Theme.Shift(System.Windows.Media.Color.FromRgb((byte)r, (byte)g, (byte)b), palette).ToDrawing();

        private static GraphicsPath RoundedRect(float x, float y, float w, float h, float r)
        {
            r = Math.Min(r, Math.Min(w, h) / 2f);
            float d = r * 2;
            var path = new GraphicsPath();
            path.AddArc(x, y, d, d, 180, 90);
            path.AddArc(x + w - d, y, d, d, 270, 90);
            path.AddArc(x + w - d, y + h - d, d, d, 0, 90);
            path.AddArc(x, y + h - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        private static Color ToDrawing(this System.Windows.Media.Color color)
            => Color.FromArgb(color.A, color.R, color.G, color.B);

        [DllImport("user32.dll")]
        private static extern bool DestroyIcon(IntPtr icon);
    }
}
