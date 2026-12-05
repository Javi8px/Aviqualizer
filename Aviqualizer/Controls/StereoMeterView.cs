using System;
using System.Windows;
using System.Windows.Media;

namespace Aviqualizer.Controls
{
    /// <summary>
    /// Two horizontal LED ladders, one per channel, built like the Equalizer page's bars:
    /// chunky rounded segments in three bands, lit from the left up to the level and dim
    /// past it, with one bright segment marking the peak.
    /// </summary>
    public sealed class StereoMeterView : FrameworkElement
    {
        // retro splits the run 70 / 20 / 10: green to 70 %, yellow to 90 %, red for the last 10 %
        private const double LowTop = 0.70;   // the quiet band ends here, as a fraction of the run
        private const double HighTop = 0.90;  // and the middle band ends here

        private float _left, _right;
        private double _peakLeft, _peakRight;

        // [band] — band 0 is the quiet end, band 2 the loud end
        private static readonly SolidColorBrush[] Lit = new SolidColorBrush[3];

        // the unlit tail: three dims, one per band, so the ladder's zones stay visible on a
        // quiet bar in every palette
        private static readonly SolidColorBrush[] Dim = new SolidColorBrush[3];
        private static SolidColorBrush Tail;
        private static bool BandedTail;

        private static event EventHandler PaletteChanged;

        static StereoMeterView()
        {
            RebuildBrushes();
            Theme.Changed += (_, __) =>
            {
                RebuildBrushes();
                PaletteChanged?.Invoke(null, EventArgs.Empty);
            };
        }

        private static void RebuildBrushes()
        {
            if (Theme.IsRetro)
            {
                // the reference clip's green / yellow / red ladder
                Lit[0] = Frozen(Color.FromRgb(0x22, 0xD4, 0x0F));
                Lit[1] = Frozen(Color.FromRgb(0xFF, 0xD4, 0x00));
                Lit[2] = Frozen(Color.FromRgb(0xFF, 0x2A, 0x14));

                Dim[0] = Frozen(Color.FromRgb(0x0A, 0x2E, 0x06));
                Dim[1] = Frozen(Color.FromRgb(0x3C, 0x32, 0x00));
                Dim[2] = Frozen(Color.FromRgb(0x3C, 0x1A, 0x00));

                Tail = Frozen(Color.FromRgb(0x0A, 0x2E, 0x06));
                BandedTail = true;
                return;
            }

            // theme palette, the same three bands the visualiser uses
            Lit[0] = Frozen(Theme.BandColor(0));
            Lit[1] = Frozen(Theme.BandColor(1));
            Lit[2] = Frozen(Theme.BandColor(2));

            // the blocks behind the lit ones keep those same three tones, as retro's do, so the
            // ladder reads in three colours on a quiet bar rather than one flat dim
            for (int band = 0; band < 3; band++) Dim[band] = Frozen(Behind(Theme.BandColor(band)));

            Tail = Dim[0];
            BandedTail = true;
        }

        public StereoMeterView()
        {
            SizeChanged += (_, __) => InvalidateVisual();
            PaletteChanged += (_, __) => InvalidateVisual();
            IsHitTestVisible = false;
        }

        public void SetLevels(float left, float right)
        {
            _left = (float)Math.Clamp(left, 0, 1);
            _right = (float)Math.Clamp(right, 0, 1);

            _peakLeft = Math.Max(_peakLeft * 0.988, _left);
            _peakRight = Math.Max(_peakRight * 0.988, _right);

            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth;
            double h = ActualHeight;

            // the slim bar leaves this control under 20 px tall, so the floor stays low
            if (w < 30 || h < 6) return;

            double gap = Math.Clamp(h * 0.16, 2, 6);
            double barHeight = (h - gap) / 2;
            if (barHeight < 2) return;

            DrawLadder(dc, 0, w, barHeight, _left, _peakLeft);
            DrawLadder(dc, barHeight + gap, w, barHeight, _right, _peakRight);
        }

        private static void DrawLadder(DrawingContext dc, double y, double w, double h,
            double level, double peak)
        {
            // square segments: a block as tall as the row, on a slightly wider pitch
            double gap = Math.Clamp(h * 0.30, 1.5, 3.0);
            double pitch = h + gap;
            double side = h;

            int steps = (int)Math.Floor((w + gap) / pitch);
            if (steps < 4) return;

            // the run is centred in whatever width the border leaves over
            double offset = Math.Max(0, (w - (steps * pitch - gap)) / 2);

            int lit = (int)Math.Round(Math.Clamp(level, 0, 1) * steps);
            if (lit <= 0 && level > 0.01) lit = 1;

            for (int s = 0; s < steps; s++)
            {
                int band = BandAt(s, steps);
                Brush brush = s < lit
                    ? Lit[band]
                    : BandedTail ? Dim[band] : Tail;

                dc.DrawRectangle(brush, null,
                    new Rect(offset + s * pitch, y, side, h));
            }

            if (peak > 0.02)
            {
                // the falling-edge square keeps the colour of the stretch it sits in,
                // so it stays green while the bar is green and only reddens in the red end
                int at = Math.Min((int)Math.Round(peak * steps), steps - 1);
                dc.DrawRectangle(Lit[BandAt(at, steps)], null,
                    new Rect(offset + at * pitch, y, side, h));
            }
        }

        /// <summary>A lit tone as the block behind it is drawn: dark, but keeping the tone's hue.</summary>
        private static Color Behind(Color tone) => Color.FromRgb(
            (byte)Math.Round(tone.R * 0.22 + 4),
            (byte)Math.Round(tone.G * 0.22 + 4),
            (byte)Math.Round(tone.B * 0.22 + 4));

        /// <summary>The quiet / middle / loud band that a segment belongs to.</summary>
        private static int BandAt(int index, int steps)
        {
            double t = steps > 1 ? index / (double)(steps - 1) : 0;
            return t < LowTop ? 0 : t < HighTop ? 1 : 2;
        }

        private static SolidColorBrush Frozen(Color c)
        {
            var brush = new SolidColorBrush(c);
            brush.Freeze();
            return brush;
        }
    }
}
