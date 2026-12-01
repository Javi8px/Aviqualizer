using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

namespace Aviqualizer
{
    /// <summary>One colour family: the app's orange stays the reference and every
    /// other theme is that palette rotated around the colour wheel.</summary>
    public sealed class Palette
    {
        public string Key { get; init; }
        public string Name { get; init; }
        public double Hue { get; init; }

        /// <summary>Degrees the orange reference palette is rotated by.</summary>
        public double Delta => Hue - 24.0;
    }

    /// <summary>
    /// Holds the active palette and pushes it into the application resources the
    /// XAML binds to, and into the custom-drawn controls (they cache per Version).
    /// </summary>
    public static class Theme
    {
        public static readonly IReadOnlyList<Palette> Palettes = new[]
        {
            new Palette { Key = "orange", Name = "Orange", Hue = 24 },
            new Palette { Key = "pink", Name = "Pink", Hue = 330 },
            new Palette { Key = "blue", Name = "Blue", Hue = 205 },
            new Palette { Key = "green", Name = "Green", Hue = 140 },
            new Palette { Key = "red", Name = "Red", Hue = 2 },
            new Palette { Key = "purple", Name = "Purple", Hue = 275 },

            // not a hue rotation: the three colours of the retro spectrum ladder
            new Palette { Key = "retro", Name = "Retro", Hue = 140 }
        };

        public static readonly Color RetroGreen = Color.FromRgb(0x22, 0xD4, 0x0F);
        public static readonly Color RetroYellow = Color.FromRgb(0xFF, 0xD4, 0x00);
        public static readonly Color RetroRed = Color.FromRgb(0xFF, 0x2A, 0x14);

        /// <summary>True when the retro three-colour palette is active.</summary>
        public static bool IsRetro => Current.Key.Equals("retro", StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// The palette's take on an accent colour: normally a hue rotation of the orange
        /// reference, but the retro palette is flat, so its greens are the bar ladder's green.
        /// </summary>
        public static Color Accent(Color orangeReference, Color retro) => IsRetro ? retro : Shift(orangeReference);

        private static readonly Palette Fallback = Palettes[0];

        /// <summary>Bumped on every change so the custom controls rebuild their brushes.</summary>
        public static int Version { get; private set; } = 1;

        public static Palette Current { get; private set; } = Fallback;

        public static event EventHandler Changed;

        public static Palette Find(string key)
        {
            if (string.IsNullOrWhiteSpace(key)) return Fallback;
            foreach (Palette palette in Palettes)
            {
                if (palette.Key.Equals(key, StringComparison.OrdinalIgnoreCase)) return palette;
            }

            return Fallback;
        }

        /// <summary>Hue-rotates one of the orange reference colours into the active theme.</summary>
        public static Color Shift(Color orangeReference) => Shift(orangeReference, Current);

        public static Color Shift(Color orangeReference, Palette palette)
        {
            if (Math.Abs(palette.Delta) < 0.01) return orangeReference;

            RgbToHsl(orangeReference, out double h, out double s, out double l);
            h = (h + palette.Delta) % 360.0;
            if (h < 0) h += 360.0;

            // the near-blacks barely show a hue, so lean on saturation a little
            if (l < 0.16) s = Math.Min(0.78, s * 1.9);

            return HslToRgb(h, s, l, orangeReference.A);
        }

        /// <summary>A brush of an exact colour — no palette rotation.</summary>
        private static SolidColorBrush Solid(Color colour)
        {
            var brush = new SolidColorBrush(colour);
            brush.Freeze();
            return brush;
        }

        public static SolidColorBrush Brush(Color orangeReference)
        {
            var brush = new SolidColorBrush(Shift(orangeReference));
            brush.Freeze();
            return brush;
        }

        public static void Apply(string key)
        {
            Palette palette = Find(key);
            Current = palette;

            if (Application.Current != null)
            {
                ResourceDictionary resources = Application.Current.Resources;

                resources["ThemeAccent"] = Brush(Color.FromRgb(0xFF, 0x8A, 0x22));
                resources["ThemeAccentStrong"] = Brush(Color.FromRgb(0xFF, 0xC4, 0x6A));
                resources["ThemeAccentPale"] = Brush(Color.FromRgb(0xFF, 0xD9, 0xA0));
                resources["ThemeTextBright"] = Brush(Color.FromRgb(0xFF, 0xF6, 0xEA));
                resources["ThemeTextSoft"] = Brush(Color.FromRgb(0xE0, 0xAE, 0x86));
                resources["ThemeLine"] = Brush(Color.FromRgb(0x2A, 0x14, 0x08));
                resources["ThemeLineStrong"] = Brush(Color.FromRgb(0x4A, 0x2A, 0x13));
                resources["ThemePanel"] = Brush(Color.FromRgb(0x07, 0x03, 0x02));
                resources["ThemePanelSoft"] = Brush(Color.FromArgb(0xD9, 0x07, 0x03, 0x02));
                resources["ThemeHover"] = Brush(Color.FromRgb(0x1A, 0x0C, 0x05));
                resources["ThemeAccentColor"] = Shift(Color.FromRgb(0xFF, 0x8A, 0x22));

                if (IsRetro)
                {
                    // the retro family is the spectrum ladder's three colours rather than one
                    // hue: neon green chrome, amber highlights, olive-black panels
                    // Solid(), not Brush(): these colours are already the retro ones and must not
                    // be hue-rotated again (that turned the accent blue)
                    resources["ThemeAccent"] = Solid(RetroRed);
                    resources["ThemeAccentStrong"] = Solid(RetroYellow);
                    resources["ThemeAccentPale"] = Solid(Color.FromRgb(0xE8, 0xF5, 0x6A));
                    resources["ThemeTextBright"] = Solid(Color.FromRgb(0xF3, 0xF8, 0xE4));
                    resources["ThemeTextSoft"] = Solid(Color.FromRgb(0xA6, 0xC7, 0x86));
                    resources["ThemeLine"] = Solid(Color.FromRgb(0x1B, 0x26, 0x10));
                    resources["ThemeLineStrong"] = Solid(Color.FromRgb(0x35, 0x46, 0x1E));
                    resources["ThemePanel"] = Solid(Color.FromRgb(0x05, 0x0A, 0x02));
                    resources["ThemePanelSoft"] = Solid(Color.FromArgb(0xD9, 0x05, 0x0A, 0x02));
                    resources["ThemeHover"] = Solid(Color.FromRgb(0x14, 0x20, 0x0B));
                    resources["ThemeAccentColor"] = RetroYellow;
                }

                resources["EmberGradient"] = EmberGradient();
                resources["WordmarkBrush"] = WordmarkGradient();
                resources["SliderFillGradient"] = SliderGradient();
            }

            Version++;
            Changed?.Invoke(null, EventArgs.Empty);
        }

        /// <summary>Diagonal pill gradient used by tabs, accent buttons and the selected preset row.</summary>
        public static LinearGradientBrush EmberGradient()
        {
            if (IsRetro) return RetroGradient(new Point(0, 0), new Point(1, 1));

            var brush = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(1, 1)
            };
            brush.GradientStops.Add(new GradientStop(Shift(Color.FromRgb(0xFF, 0xC4, 0x6A)), 0));
            brush.GradientStops.Add(new GradientStop(Shift(Color.FromRgb(0xFF, 0x9A, 0x2E)), 0.5));
            brush.GradientStops.Add(new GradientStop(Shift(Color.FromRgb(0xD2, 0x50, 0x0C)), 1));
            brush.Freeze();
            return brush;
        }

        /// <summary>Swatch preview for a palette: the pill gradient in that colour.</summary>
        public static LinearGradientBrush GradientFor(Palette palette)
        {
            if (palette.Key.Equals("retro", StringComparison.OrdinalIgnoreCase))
                return RetroGradient(new Point(0, 0), new Point(1, 1));

            var brush = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(1, 1)
            };
            brush.GradientStops.Add(new GradientStop(Shift(Color.FromRgb(0xFF, 0xC4, 0x6A), palette), 0));
            brush.GradientStops.Add(new GradientStop(Shift(Color.FromRgb(0xFF, 0x9A, 0x2E), palette), 0.5));
            brush.GradientStops.Add(new GradientStop(Shift(Color.FromRgb(0xD2, 0x50, 0x0C), palette), 1));
            brush.Freeze();
            return brush;
        }

        /// <summary>The retro swatch and pills: the spectrum ladder's green, amber and red.</summary>
        private static LinearGradientBrush RetroGradient(Point start, Point end)
        {
            var brush = new LinearGradientBrush { StartPoint = start, EndPoint = end };
            // green, then amber, then a solid red tail so the ramp always finishes on the
            // ladder's red rather than passing through orange
            brush.GradientStops.Add(new GradientStop(RetroGreen, 0));
            brush.GradientStops.Add(new GradientStop(RetroYellow, 0.45));
            brush.GradientStops.Add(new GradientStop(RetroRed, 0.75));
            brush.GradientStops.Add(new GradientStop(RetroRed, 1));
            brush.Freeze();
            return brush;
        }

        /// <summary>Left-to-right gradient for a slider's filled track.</summary>
        public static LinearGradientBrush SliderGradient()
        {
            if (IsRetro)
                return RetroGradient(new Point(0, 0.5), new Point(1, 0.5));

            var brush = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0.5),
                EndPoint = new Point(1, 0.5)
            };
            brush.GradientStops.Add(new GradientStop(Shift(Color.FromRgb(0xB8, 0x40, 0x08)), 0));
            brush.GradientStops.Add(new GradientStop(Shift(Color.FromRgb(0xFF, 0x8A, 0x22)), 0.55));
            brush.GradientStops.Add(new GradientStop(Shift(Color.FromRgb(0xFF, 0xD0, 0x8A)), 1));
            brush.Freeze();
            return brush;
        }

        /// <summary>Slightly warmer fill used behind the header wordmark.</summary>
        public static LinearGradientBrush WordmarkGradient()
        {
            if (IsRetro) return RetroGradient(new Point(0, 0), new Point(1, 0.2));

            var brush = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(1, 0.2)
            };
            brush.GradientStops.Add(new GradientStop(Shift(Color.FromRgb(0xFF, 0xE8, 0xC8)), 0));
            brush.GradientStops.Add(new GradientStop(Shift(Color.FromRgb(0xFF, 0x9A, 0x2E)), 0.55));
            brush.GradientStops.Add(new GradientStop(Shift(Color.FromRgb(0xE0, 0x5C, 0x10)), 1));
            brush.Freeze();
            return brush;
        }

        private static void RgbToHsl(Color c, out double h, out double s, out double l)
        {
            double r = c.R / 255.0, g = c.G / 255.0, b = c.B / 255.0;
            double max = Math.Max(r, Math.Max(g, b));
            double min = Math.Min(r, Math.Min(g, b));
            double delta = max - min;

            l = (max + min) / 2.0;
            if (delta < 0.00001)
            {
                h = 0;
                s = 0;
                return;
            }

            s = l > 0.5 ? delta / (2.0 - max - min) : delta / (max + min);

            if (Math.Abs(max - r) < 0.00001) h = ((g - b) / delta + (g < b ? 6 : 0)) * 60.0;
            else if (Math.Abs(max - g) < 0.00001) h = ((b - r) / delta + 2) * 60.0;
            else h = ((r - g) / delta + 4) * 60.0;
        }

        private static Color HslToRgb(double h, double s, double l, byte alpha)
        {
            h = ((h % 360.0) + 360.0) % 360.0;

            double c = (1 - Math.Abs(2 * l - 1)) * s;
            double x = c * (1 - Math.Abs((h / 60.0) % 2 - 1));
            double m = l - c / 2.0;

            double r, g, b;
            if (h < 60) { r = c; g = x; b = 0; }
            else if (h < 120) { r = x; g = c; b = 0; }
            else if (h < 180) { r = 0; g = c; b = x; }
            else if (h < 240) { r = 0; g = x; b = c; }
            else if (h < 300) { r = x; g = 0; b = c; }
            else { r = c; g = 0; b = x; }

            return Color.FromArgb(alpha,
                (byte)Math.Round(Math.Clamp(r + m, 0, 1) * 255),
                (byte)Math.Round(Math.Clamp(g + m, 0, 1) * 255),
                (byte)Math.Round(Math.Clamp(b + m, 0, 1) * 255));
        }
    }
}
