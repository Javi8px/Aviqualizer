using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace AviqualizerSetup
{
    /// <summary>
    /// The bars mark from Aviqualizer/AppIcon.cs, drawn with GDI+ so setup can show the
    /// same icon the taskbar and tray use — in the palette the user picked.
    /// </summary>
    internal static class AppMark
    {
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
            Bitmap bitmap = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using Graphics g = Graphics.FromImage(bitmap);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.Clear(Color.Transparent);

            float radius = Math.Max(2f, size * 0.20f);
            using (GraphicsPath tile = RoundedRect(0, 0, size, size, radius))
            using (SolidBrush background = new SolidBrush(InstTheme.Field))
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

            bool retro = InstTheme.IsRetro;
            (float Position, int R, int G, int B)[] stops = retro ? RetroBarStops : BarStops;

            for (int i = 0; i < Heights.Length; i++)
            {
                float x = left + i * (barWidth + gap);
                float height = Math.Max(barWidth, maxHeight * Heights[i]);
                float top = baseline - height;

                using GraphicsPath bar = BarPath(x, top, barWidth, height, barRadius, baseline);
                using LinearGradientBrush brush = new LinearGradientBrush(
                    new PointF(x, top), new PointF(x, baseline), Color.White, Color.Black);

                var blend = new ColorBlend(stops.Length);
                var positions = new float[stops.Length];
                var colors = new Color[stops.Length];
                for (int s = 0; s < stops.Length; s++)
                {
                    positions[s] = stops[s].Position;
                    colors[s] = retro
                        ? Color.FromArgb(255, stops[s].R, stops[s].G, stops[s].B)
                        : InstTheme.Shift(Color.FromArgb(255, stops[s].R, stops[s].G, stops[s].B));
                }

                blend.Positions = positions;
                blend.Colors = colors;
                brush.InterpolationColors = blend;
                g.FillPath(brush, bar);
            }

            float floorHeight = Math.Max(1f, size * 0.045f);
            Color floorColor = retro
                ? Color.FromArgb(255, 0x22, 0xD4, 0x0F)
                : InstTheme.Shift(Color.FromArgb(255, 248, 182, 107));
            using (SolidBrush floor = new SolidBrush(floorColor))
            {
                g.FillRectangle(floor, left, baseline, right - left, floorHeight);
            }

            return bitmap;
        }

        private static GraphicsPath RoundedRect(float x, float y, float w, float h, float r)
        {
            float d = r * 2;
            GraphicsPath path = new GraphicsPath();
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
            GraphicsPath path = new GraphicsPath();
            path.AddArc(x, top, d, d, 180, 90);
            path.AddArc(x + w - d, top, d, d, 270, 90);
            path.AddLine(x + w, baseline, x, baseline);
            path.CloseFigure();
            return path;
        }
    }
}
