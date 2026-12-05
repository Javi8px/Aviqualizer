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

        /// <summary>True when the hue theme's own green palette is active (Retro is its own key).</summary>
        public static bool IsGreen => Current.Key.Equals("green", StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// The three ladder colours, band 0 (quiet) to 2 (loud): the retro green / yellow / red, or
        /// the hue theme's accent / pale accent / near-white. Shared by the meter and the volume fill.
        /// </summary>
        public static Color BandColor(int band)
        {
            if (IsRetro)
                return band <= 0 ? RetroGreen : band == 1 ? RetroYellow : RetroRed;

            Color reference = band <= 0
                ? Color.FromRgb(0xFF, 0x8A, 0x22)
                : band == 1 ? Color.FromRgb(0xFF, 0xC4, 0x6A) : Color.FromRgb(0xFF, 0xF6, 0xEA);

            return Shift(reference);
        }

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

        private static double _dimLights;

        /// <summary>
        /// The Dim Lights slider: how far the window's filled accents are pulled towards its
        /// near-black panel, 0 (as drawn) to 1 (the slider's darkest). Only the app's own window
        /// reads it, so the full-screen visualiser always keeps full-brightness colour.
        /// </summary>
        public static double DimLights
        {
            get => _dimLights;
            set
            {
                double level = Math.Clamp(value, 0, 1);
                if (Math.Abs(_dimLights - level) < 0.0005) return;
                _dimLights = level;
                // the window's filled accents live in the application resources, so they follow
                // by themselves: no control has to be rebuilt for the lights to go down
                ApplyFills();
                DimChanged?.Invoke(null, EventArgs.Empty);
            }
        }

        /// <summary>Raised when Dim Lights moves, so the controls rebuilt their filled brushes.</summary>
        public static event EventHandler DimChanged;

        /// <summary>
        /// One filled colour, pulled towards the window's near-black by the Dim Lights amount. Alpha
        /// is kept, so a translucent glow dims without turning opaque.
        /// </summary>
        public static Color Dim(Color colour)
        {
            if (_dimLights <= 0) return colour;

            double t = _dimLights * 0.82;
            return Color.FromArgb(colour.A,
                (byte)Math.Round(colour.R * (1 - t) + 0x0A * t),
                (byte)Math.Round(colour.G * (1 - t) + 0x08 * t),
                (byte)Math.Round(colour.B * (1 - t) + 0x0E * t));
        }

        /// <summary>
        /// A filled brush with <see cref="Dim"/> mixed into every one of its colours, so a gradient
        /// pill dims stop by stop instead of going flat. Alpha is kept, so a translucent colour dims
        /// without turning opaque.
        /// </summary>
        private static Brush Dimmed(Brush brush)
        {
            if (_dimLights <= 0) return brush;

            if (brush is SolidColorBrush solid) return Solid(Dim(solid.Color));

            if (brush is GradientBrush gradient)
            {
                var copy = (GradientBrush)gradient.Clone();
                foreach (GradientStop stop in copy.GradientStops)
                    stop.Color = Dim(stop.Color);
                copy.Freeze();
                return copy;
            }

            return brush;
        }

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

        /// <summary>Mixes a colour towards white, for hover and press tints of the theme accent.</summary>
        private static Color Lighten(Color colour, double amount) => Color.FromRgb(
            (byte)Math.Round(colour.R + (255 - colour.R) * amount),
            (byte)Math.Round(colour.G + (255 - colour.G) * amount),
            (byte)Math.Round(colour.B + (255 - colour.B) * amount));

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
                // panel interiors are neutral black in every palette: hue-rotating a near-black
                // still showed as a colour wash (dark green in Retro, dark blue in Blue), and the
                // panels are meant to read as black behind the themed chrome
                resources["ThemePanel"] = Solid(Color.FromRgb(0x00, 0x00, 0x00));
                // the cards are a smoked sheet over the carbon weave, not a black fill: at 40 %
                // opacity the texture reads through them and they stay a touch darker than the
                // page, which is what keeps them from looking like holes cut in the backdrop
                resources["ThemePanelSoft"] = Solid(Color.FromArgb(0x66, 0x00, 0x00, 0x00));
                resources["ThemeHover"] = Brush(Color.FromRgb(0x1A, 0x0C, 0x05));
                resources["ThemeAccentColor"] = Shift(Color.FromRgb(0xFF, 0x8A, 0x22));

                if (IsRetro)
                {
                    // the retro family is the spectrum ladder's three colours rather than one
                    // hue: neon green chrome, amber highlights, neutral black panels
                    // Solid(), not Brush(): these colours are already the retro ones and must not
                    // be hue-rotated again (that turned the accent blue)
                    resources["ThemeAccent"] = Solid(RetroRed);
                    resources["ThemeAccentStrong"] = Solid(RetroYellow);
                    resources["ThemeAccentPale"] = Solid(Color.FromRgb(0xE8, 0xF5, 0x6A));
                    resources["ThemeTextBright"] = Solid(Color.FromRgb(0xF3, 0xF8, 0xE4));
                    resources["ThemeTextSoft"] = Solid(Color.FromRgb(0xA6, 0xC7, 0x86));
                    resources["ThemeLine"] = Solid(Color.FromRgb(0x1B, 0x26, 0x10));
                    resources["ThemeLineStrong"] = Solid(Color.FromRgb(0x35, 0x46, 0x1E));
                    // hover and selection tints are neutral grey in retro: the old dark green
                    // (#14200B) read as a green wash under every selected row, hovered tab and
                    // switch track, which fought the black panels it sat on
                    resources["ThemeHover"] = Solid(Color.FromRgb(0x2A, 0x2A, 0x2A));
                    resources["ThemeAccentColor"] = RetroYellow;
                }

                // the slim bar's 1 px frame and the meter housing inside it are neutral in retro: the
                // retro line colour is a dark green, which reads as a green outline around an
                // otherwise black-and-red strip. Almost black, just enough to see the edge.
                resources["CompactFrame"] = IsRetro
                    ? (Brush)Solid(Color.FromRgb(0x14, 0x14, 0x14))
                    : (Brush)resources["ThemeLine"];

                // the empty half of a slider track is neutral in retro for the same reason as the frame:
                // the retro hover colour is a dark green and read as a green bar behind the fill
                resources["SliderTrack"] = IsRetro
                    ? (Brush)Solid(Color.FromRgb(0x14, 0x14, 0x14))
                    : (Brush)resources["ThemeHover"];

                // the pills, their glows, the accent colour the shadows use and the wordmark all
                // carry the Dim Lights amount, so ApplyFills writes them — here, and again each
                // time the slider moves
                ApplyFills();

                // the rim a button lights up with under the pointer: the palette's bright text colour
                // normally, a lighter red in Retro — white looked foreign on the red pill
                resources["ButtonHoverEdge"] = IsRetro
                    ? (Brush)Solid(Color.FromRgb(0xFF, 0x7A, 0x55))
                    : (Brush)resources["ThemeTextBright"];
                // outlined buttons keep a dark rim in the palette's own hue; retro's is red, not the
                // dark green it used to draw around them
                resources["GhostButtonEdge"] = IsRetro
                    ? (Brush)Solid(Color.FromRgb(0x4A, 0x16, 0x10))
                    : (Brush)resources["ThemeLineStrong"];
                // outlined buttons light up the way the preset and output bars do: the palette
                // accent normally, the window frame's metal lip (OutsideRim) in Retro, so the hover
                // takes the silver / gold / matte black bezel chosen in the Settings page
                resources["ButtonHoverRim"] = IsRetro && resources.Contains("OutsideRim")
                    ? resources["OutsideRim"]
                    : resources["ThemeAccent"];

                // the tabs' hover outline follows the same rule: the tab's own colour in retro,
                // the palette accent (a solid colour, as before) everywhere else
                resources["TabEdgeGreen"] = IsRetro ? (Brush)Solid(RetroGreen) : (Brush)resources["ThemeAccent"];
                resources["TabEdgeYellow"] = IsRetro ? (Brush)Solid(RetroYellow) : (Brush)resources["ThemeAccent"];
                resources["TabEdgeRed"] = IsRetro ? (Brush)Solid(RetroRed) : (Brush)resources["ThemeAccent"];

                // the transport symbols are painted in ThemeAccent, so their hover and press states are
                // tints of that same colour: a red theme lights up red, never another hue
                Color symbol = IsRetro ? RetroRed : Shift(Color.FromRgb(0xFF, 0x8A, 0x22));
                resources["ThemeAccentGlowColor"] = symbol;
                resources["ThemeAccentHover"] = Solid(Lighten(symbol, 0.24));
                resources["ThemeAccentPress"] = Solid(Lighten(symbol, 0.44));

                resources["SliderFillGradient"] = IsRetro ? (Brush)Solid(RetroYellow) : (Brush)SliderGradient();
            }

            Version++;
            Changed?.Invoke(null, EventArgs.Empty);
        }

        /// <summary>
        /// Writes the window's filled accents with the Dim Lights amount mixed in: the pill gradient,
        /// the checked header tabs, the accent buttons and their glow, the checked boxes, the bar
        /// behind the selected preset row and the header wordmark. They are all bound with
        /// DynamicResource, so moving the slider repaints them without rebuilding a control; Apply
        /// calls this too, once it has set the palette.
        /// </summary>
        private static void ApplyFills()
        {
            if (Application.Current == null) return;
            ResourceDictionary resources = Application.Current.Resources;

            Color accent = IsRetro ? RetroYellow : Shift(Color.FromRgb(0xFF, 0x8A, 0x22));
            // the drop shadows are accent light too — the halo round the selected preset row, the
            // switch's glow — so they go down with the fills they light
            resources["ThemeAccentColor"] = Dim(accent);

            Brush pill = Dimmed(EmberGradient());
            resources["EmberGradient"] = pill;

            // the checked header tab is filled with its own colour instead of a ramp in retro —
            // Equalizer green, Presets and Processing amber, Settings red — glow included. Every
            // other palette points all three at the centre-out ramp, which is what those tabs show.
            Brush tab = IsRetro ? pill : Dimmed(TabCentreGradient());
            resources["TabPillGreen"] = IsRetro ? (Brush)Solid(Dim(RetroGreen)) : tab;
            resources["TabPillYellow"] = IsRetro ? (Brush)Solid(Dim(RetroYellow)) : tab;
            resources["TabPillRed"] = IsRetro ? (Brush)Solid(Dim(RetroRed)) : tab;
            resources["TabPillGreenGlow"] = IsRetro ? Dim(RetroGreen) : Dim(accent);
            resources["TabPillYellowGlow"] = IsRetro ? Dim(RetroYellow) : Dim(accent);
            resources["TabPillRedGlow"] = IsRetro ? Dim(RetroRed) : Dim(accent);

            // the accent buttons wear the same pill: the palette's gradient normally, the solid red
            // of Retro's Settings tab there, because the gradient starts green in that palette
            resources["ButtonFill"] = IsRetro ? (Brush)Solid(Dim(RetroRed)) : pill;
            resources["ButtonGlowColor"] = IsRetro ? Dim(RetroRed) : Dim(accent);

            resources["WordmarkBrush"] = Dimmed(WordmarkGradient());
            resources["PillInk"] = Solid(PillInkColour());
        }

        /// <summary>
        /// The ink that sits on a filled pill — the checked tab, the accent buttons, the checked box's
        /// tick, the selected preset row. Every other palette keeps the bright ink: the labels stay
        /// white whether Dim Lights is at its top (full-brightness fill) or pulled all the way down.
        /// Retro's pills are the ladder's flat green / amber / red, where black text is the readable
        /// one — the same relationship the ladder has always had on a lit bar. Green takes black ink
        /// for the same reason: its ramp's pale end is a mint light enough to swallow white.
        /// </summary>
        private static Color PillInkColour()
            => IsRetro || IsGreen ? Color.FromRgb(0x00, 0x00, 0x00) : Shift(Color.FromRgb(0xFF, 0xF6, 0xEA));

        /// <summary>
        /// Diagonal pill gradient used by tabs, accent buttons and the selected preset row. The
        /// ramp runs deep to pale — the pale end last, so a filled pill reads dark at its top-left
        /// corner and lifts towards the bottom-right. Retro keeps its own green-to-red ladder.
        /// </summary>
        public static LinearGradientBrush EmberGradient()
        {
            if (IsRetro) return RetroGradient(new Point(0, 0), new Point(1, 1));

            var brush = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(1, 1)
            };
            brush.GradientStops.Add(new GradientStop(Shift(Color.FromRgb(0xD2, 0x50, 0x0C)), 0));
            brush.GradientStops.Add(new GradientStop(Shift(Color.FromRgb(0xFF, 0x9A, 0x2E)), 0.5));
            brush.GradientStops.Add(new GradientStop(Shift(Color.FromRgb(0xFF, 0xC4, 0x6A)), 1));
            brush.Freeze();
            return brush;
        }

        /// <summary>
        /// The checked header tab's fill, taken from the design mock in Design mocks/buttons.png (a
        /// copy is kept in Assets/Reference/tab-buttons.png for future work): the
        /// face brightens straight across from a deep ember at the left to a lighter orange at the
        /// right, with no vertical shading. The mock's own browns are not used here — its bevel was
        /// painted from flat colours that drift off the face, so the bevel is made in the template by
        /// darkening this same ramp, which keeps every pixel on the palette's hue.
        /// </summary>
        public static LinearGradientBrush TabCentreGradient()
        {
            var brush = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0.5),
                EndPoint = new Point(1, 0.5)
            };

            brush.GradientStops.Add(new GradientStop(Shift(Color.FromRgb(0xD0, 0x55, 0x0B)), 0));
            brush.GradientStops.Add(new GradientStop(Shift(Color.FromRgb(0xFF, 0x9E, 0x36)), 1));
            brush.Freeze();
            return brush;
        }

        /// <summary>The retro pills: the spectrum ladder's green, amber and red.</summary>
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

        /// <summary>
        /// Retro wordmark: no ramp at all. The mask is 1720 px wide and the letters sit at
        /// 3-1716, with the Q/U gap centred on 703 and the I/Z gap on 1236, so the word is
        /// split into solid AVIQ green, UALI yellow and ZER red at those columns.
        /// </summary>
        private static LinearGradientBrush WordmarkSolid()
        {
            const double afterQ = 703.0 / 1720.0;
            const double afterI = 1236.0 / 1720.0;

            var brush = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
            brush.GradientStops.Add(new GradientStop(RetroGreen, 0));
            brush.GradientStops.Add(new GradientStop(RetroGreen, afterQ));
            brush.GradientStops.Add(new GradientStop(RetroYellow, afterQ));
            brush.GradientStops.Add(new GradientStop(RetroYellow, afterI));
            brush.GradientStops.Add(new GradientStop(RetroRed, afterI));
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
            if (IsRetro) return WordmarkSolid();

            var brush = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(1, 0.2)
            };
            brush.GradientStops.Add(new GradientStop(Shift(Color.FromRgb(0xE0, 0x5C, 0x10)), 0));
            brush.GradientStops.Add(new GradientStop(Shift(Color.FromRgb(0xFF, 0x9A, 0x2E)), 0.55));
            brush.GradientStops.Add(new GradientStop(Shift(Color.FromRgb(0xFF, 0xE8, 0xC8)), 1));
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
