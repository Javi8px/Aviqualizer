using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace AviqualizerSetup
{
    /// <summary>One colour family, mirroring Aviqualizer/Theme.cs.</summary>
    internal sealed class Palette
    {
        public string Key { get; init; }
        public string Name { get; init; }
        public double Hue { get; init; }

        /// <summary>Degrees the orange reference palette is rotated by.</summary>
        public double Delta => Hue - 24.0;
    }

    /// <summary>
    /// The app's seven palettes in System.Drawing form. Setup draws its own chrome, so it
    /// carries the same rotation maths and the same retro family; everything that is a
    /// colour in the form comes from here.
    /// </summary>
    internal static class InstTheme
    {
        public static readonly Color RetroGreen = Color.FromArgb(0x22, 0xD4, 0x0F);
        public static readonly Color RetroYellow = Color.FromArgb(0xFF, 0xD4, 0x00);
        public static readonly Color RetroRed = Color.FromArgb(0xFF, 0x2A, 0x14);

        public static readonly IReadOnlyList<Palette> Palettes = new[]
        {
            new Palette { Key = "orange", Name = "Orange", Hue = 24 },
            new Palette { Key = "pink", Name = "Pink", Hue = 330 },
            new Palette { Key = "blue", Name = "Blue", Hue = 205 },
            new Palette { Key = "green", Name = "Green", Hue = 140 },
            new Palette { Key = "red", Name = "Red", Hue = 2 },
            new Palette { Key = "purple", Name = "Purple", Hue = 275 },
            new Palette { Key = "retro", Name = "Retro", Hue = 140 }
        };

        public static Palette Current { get; private set; } = Palettes[0];

        public static bool IsRetro => Current.Key.Equals("retro", StringComparison.OrdinalIgnoreCase);

        public static bool IsGreen => Current.Key.Equals("green", StringComparison.OrdinalIgnoreCase);

        public static event Action Changed;

        public static void Set(string key)
        {
            Palette palette = Palettes[0];
            foreach (Palette candidate in Palettes)
            {
                if (candidate.Key.Equals(key, StringComparison.OrdinalIgnoreCase)) palette = candidate;
            }

            Current = palette;
            Changed?.Invoke();
        }

        // ---- form colours (Aviqualizer/Theme.cs Apply) ----

        public static Color Surface => Color.Black;

        public static Color Text => IsRetro ? Color.FromArgb(0xF3, 0xF8, 0xE4) : Shift(Color.FromArgb(0xFF, 0xF1, 0xDE));

        public static Color Muted => IsRetro ? Color.FromArgb(0xA6, 0xC7, 0x86) : Shift(Color.FromArgb(0xF0, 0xBE, 0x96));

        public static Color Accent => IsRetro ? RetroRed : Shift(Color.FromArgb(0xFF, 0x9A, 0x2E));

        public static Color AccentStrong => IsRetro ? RetroYellow : Shift(Color.FromArgb(0xFF, 0xC4, 0x6A));

        public static Color Line => IsRetro ? Color.FromArgb(0x1B, 0x26, 0x10) : Shift(Color.FromArgb(0x45, 0x2A, 0x13));

        public static Color LineHot => IsRetro ? Color.FromArgb(0x6C, 0x8A, 0x36) : Shift(Color.FromArgb(0xFF, 0xA3, 0x4D));

        public static Color Field => IsRetro ? Color.FromArgb(0x05, 0x0A, 0x02) : Shift(Color.FromArgb(0x0C, 0x06, 0x03));

        public static Color Card => IsRetro ? Color.FromArgb(0x06, 0x0C, 0x03) : Shift(Color.FromArgb(0x0A, 0x05, 0x03));

        public static Color Hover => IsRetro ? Color.FromArgb(0x14, 0x20, 0x0B) : Shift(Color.FromArgb(0x1A, 0x0C, 0x05));

        public static Color CloseHover => IsRetro ? Color.FromArgb(0x24, 0x0C, 0x0C) : Shift(Color.FromArgb(0x2A, 0x0A, 0x05));

        public static Color ButtonText => IsRetro ? Color.FromArgb(0x08, 0x14, 0x02) : Color.FromArgb(0x20, 0x0D, 0x04);

        public static Color DisabledText => Color.FromArgb(0x8E, 0x6C, 0x55);

        // ---- pill ink and the chrome the app wraps its buttons and panels in ----

        /// <summary>
        /// Text on a filled pill: bright ink everywhere, black on Retro's flat ladder and on Green,
        /// whose ramp's pale end is too light to carry white - the same rule the app's Theme uses.
        /// </summary>
        public static Color PillInk => IsRetro || IsGreen ? Color.Black : Color.FromArgb(0xFF, 0xF6, 0xEA);

        /// <summary>
        /// The matte black bezel the app puts round outlined buttons, checked boxes and panels:
        /// near-black sides with a whisper of grey at the lips. Mapped over the control's height.
        /// </summary>
        public static ColorBlend BezelBlackBlend() => Blend(
            new[]
            {
                Color.FromArgb(0x33, 0x33, 0x33),
                Color.FromArgb(0x2A, 0x2A, 0x2A),
                Color.FromArgb(0x24, 0x24, 0x24),
                Color.FromArgb(0x1F, 0x1F, 0x1F),
                Color.FromArgb(0x24, 0x24, 0x24),
                Color.FromArgb(0x2A, 0x2A, 0x2A),
                Color.FromArgb(0x33, 0x33, 0x33)
            },
            new[] { 0f, 0.008f, 0.02f, 0.5f, 0.98f, 0.992f, 1f });

        /// <summary>
        /// The rim an outlined button lights up with under the pointer: the palette accent
        /// normally, and in Retro the metal lip of the window frame.
        /// </summary>
        public static Color HoverRim => IsRetro ? Color.FromArgb(0xB4, 0xB4, 0xB4) : Accent;

        /// <summary>The accent pill's edge flash on hover: a lighter red in Retro, bright ink elsewhere.</summary>
        public static Color HoverEdge => IsRetro ? Color.FromArgb(0xFF, 0x7A, 0x55) : Text;

        /// <summary>The glow behind a filled pill or a checked box.</summary>
        public static Color AccentGlow => IsRetro ? RetroRed : Accent;

        public static Color CheckGlow => IsRetro ? RetroGreen : Accent;

        // ---- gradients ----

        /// <summary>The selected-tab pill: green → amber → red in retro, the ember ramp otherwise.</summary>
        public static ColorBlend PillBlend() => IsRetro
            ? Blend(new[] { RetroGreen, RetroYellow, RetroRed, RetroRed }, new[] { 0f, 0.45f, 0.75f, 1f })
            : Blend(
                new[] { Shift(Color.FromArgb(0xFF, 0xC4, 0x6A)), Shift(Color.FromArgb(0xFF, 0x9A, 0x2E)), Shift(Color.FromArgb(0xD2, 0x50, 0x0C)) },
                new[] { 0f, 0.5f, 1f });

        /// <summary>
        /// The wordmark's metal fill, matching Theme.WordmarkGradient: the ember ramp runs dark
        /// at the left to pale at the right (not the other way round), and Retro is three solid
        /// blocks — AVIQ green, UALI amber, ZER red — cut at the same places in the artwork, so
        /// the letters change colour where the app's do rather than sliding through every hue.
        /// </summary>
        public static LinearGradientBrush WordmarkFill(Rectangle bounds)
        {
            ColorBlend blend;
            if (IsRetro)
            {
                const float afterQ = 703f / 1720f;
                const float afterI = 1236f / 1720f;
                blend = Blend(
                    new[] { RetroGreen, RetroGreen, RetroYellow, RetroYellow, RetroRed, RetroRed },
                    new[] { 0f, afterQ, afterQ, afterI, afterI, 1f });
            }
            else
            {
                blend = Blend(
                    new[] { Shift(Color.FromArgb(0xE0, 0x5C, 0x10)), Shift(Color.FromArgb(0xFF, 0x9A, 0x2E)), Shift(Color.FromArgb(0xFF, 0xE8, 0xC8)) },
                    new[] { 0f, 0.55f, 1f });
            }

            // the app's brush runs (0,0) → (1,0.2): a near-horizontal ramp with a slight lift
            float angle = (float)(Math.Atan2(bounds.Height * 0.2, Math.Max(1, bounds.Width)) * 180.0 / Math.PI);
            return Gradient(bounds, blend, angle);
        }

        /// <summary>A swatch preview of any palette, so the row shows what you are picking.</summary>
        public static ColorBlend SwatchBlend(Palette palette)
        {
            if (palette.Key.Equals("retro", StringComparison.OrdinalIgnoreCase))
                return Blend(new[] { RetroGreen, RetroYellow, RetroRed }, new[] { 0f, 0.5f, 1f });

            return Blend(
                new[]
                {
                    Shift(Color.FromArgb(0xFF, 0xC4, 0x6A), palette),
                    Shift(Color.FromArgb(0xFF, 0x9A, 0x2E), palette),
                    Shift(Color.FromArgb(0xD2, 0x50, 0x0C), palette)
                },
                new[] { 0f, 0.5f, 1f });
        }

        public static LinearGradientBrush Gradient(Rectangle bounds, ColorBlend blend)
            => Gradient(bounds, blend, 45f);

        public static LinearGradientBrush Gradient(Rectangle bounds, ColorBlend blend, float angle)
        {
            var brush = new LinearGradientBrush(
                new Rectangle(bounds.X, bounds.Y, bounds.Width + 1, bounds.Height + 1),
                blend.Colors[0],
                blend.Colors[blend.Colors.Length - 1],
                angle)
            {
                InterpolationColors = blend,
                WrapMode = WrapMode.TileFlipX
            };

            return brush;
        }

        private static ColorBlend Blend(Color[] colors, float[] positions)
            => new ColorBlend(colors.Length) { Colors = colors, Positions = positions };

        // ---- hue rotation (port of Theme.Shift) ----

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
