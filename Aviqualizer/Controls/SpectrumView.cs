using System;
using System.Windows;
using System.Windows.Media;

namespace Aviqualizer.Controls
{
    /// <summary>
    /// Dense bar spectrum drawn as chunky LED pillars: each column is a stack of wide
    /// rounded blocks in three height bands, dim below the level and lit above it.
    /// Two palettes: the app theme (accent, pale accent, near-white) and the retro
    /// green/yellow/red of the reference clip, toggled by clicking the visualiser.
    /// </summary>
    public sealed class SpectrumView : FrameworkElement
    {
        private const double GreenTop = 0.60;   // the low band ends here, as a fraction of height
        private const double YellowTop = 0.88;  // and the middle band ends here

        // 96 bands are too thin to read as LED pillars; the same data is shown as 24
        // wide columns (the peak of each group), like the reference clip
        private const int Columns = 24;

        private float[] _bars = Array.Empty<float>();

        // [palette][band] — band 0 is the foot, band 2 the peak
        private static readonly SolidColorBrush[][] Lit =
        {
            new SolidColorBrush[3],
            new SolidColorBrush[3]
        };

        private static readonly SolidColorBrush[][] Dim =
        {
            new SolidColorBrush[3],
            new SolidColorBrush[3]
        };

        private static event EventHandler PaletteChanged;

        private bool _retro;

        /// <summary>False: the app's palette. True: the retro green/yellow/red ladder.</summary>
        public bool Retro
        {
            get => _retro;
            set
            {
                if (_retro == value) return;
                _retro = value;
                InvalidateVisual();
            }
        }

        static SpectrumView()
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
            // theme palette: orange-referenced so every palette rotates with the UI
            Lit[0][0] = Frozen(Theme.Shift(Color.FromRgb(0xFF, 0x8A, 0x22)));
            Lit[0][1] = Frozen(Theme.Shift(Color.FromRgb(0xFF, 0xC4, 0x6A)));
            Lit[0][2] = Frozen(Theme.Shift(Color.FromRgb(0xFF, 0xF6, 0xEA)));

            Dim[0][0] = Frozen(Theme.Shift(Color.FromRgb(0x3A, 0x1B, 0x06)));
            Dim[0][1] = Frozen(Theme.Shift(Color.FromRgb(0x4A, 0x2A, 0x13)));
            Dim[0][2] = Frozen(Theme.Shift(Color.FromRgb(0x4A, 0x2A, 0x13)));

            // retro palette: the clip's green / yellow / red with its dark unlit steps
            Lit[1][0] = Frozen(Color.FromRgb(0x22, 0xD4, 0x0F));
            Lit[1][1] = Frozen(Color.FromRgb(0xFF, 0xD4, 0x00));
            Lit[1][2] = Frozen(Color.FromRgb(0xFF, 0x2A, 0x14));

            Dim[1][0] = Frozen(Color.FromRgb(0x0A, 0x2E, 0x06));
            Dim[1][1] = Frozen(Color.FromRgb(0x3C, 0x32, 0x00));
            Dim[1][2] = Frozen(Color.FromRgb(0x3A, 0x08, 0x06));
        }

        public SpectrumView()
        {
            SizeChanged += (_, __) => InvalidateVisual();
            PaletteChanged += (_, __) => InvalidateVisual();
            IsHitTestVisible = false;   // the border around it takes the clicks
        }

        public void SetBars(float[] bars)
        {
            if (bars == null || bars.Length == 0) return;
            _bars = bars;
            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth;
            double h = ActualHeight;
            if (w <= 4 || h <= 8 || _bars.Length == 0) return;

            // short ladder of fat blocks, like the reference
            int steps = Math.Clamp((int)Math.Round(h / 10.5), 6, 10);
            double gap = Math.Clamp(h * 0.045, 2.5, 4.5);
            double stepHeight = (h - gap * (steps - 1)) / steps;
            if (stepHeight < 1) return;

            double corner = Math.Min(stepHeight * 0.26, 2.4);

            int columns = Math.Min(Columns, _bars.Length);
            double slot = w / columns;
            double barWidth = Math.Clamp(slot * 0.72, 2.0, 40.0);
            double left = (slot - barWidth) / 2;

            int palette = _retro ? 1 : 0;
            int perColumn = _bars.Length / columns;

            for (int i = 0; i < columns; i++)
            {
                // the peak of the group keeps transients visible at this width
                float peak = 0f;
                int from = i * perColumn;
                int to = i == columns - 1 ? _bars.Length : from + perColumn;
                for (int b = from; b < to; b++) peak = Math.Max(peak, _bars[b]);

                double value = Math.Clamp(peak, 0, 1);
                int lit = (int)Math.Round(value * steps);
                if (lit <= 0 && value > 0.01) lit = 1;

                double x = i * slot + left;

                for (int s = 0; s < steps; s++)
                {
                    // s counts up from the foot, so the palette bands match the picture:
                    // green at the bottom, yellow in the middle, red at the peak
                    float height = steps > 1 ? s / (float)(steps - 1) : 0f;
                    int band = height < GreenTop ? 0 : height < YellowTop ? 1 : 2;

                    double y = h - (s + 1) * stepHeight - s * gap;
                    Brush brush = s < lit ? Lit[palette][band] : Dim[palette][band];

                    dc.DrawRoundedRectangle(brush, null,
                        new Rect(x, y, barWidth, stepHeight), corner, corner);
                }
            }
        }

        private static SolidColorBrush Frozen(Color c)
        {
            var brush = new SolidColorBrush(c);
            brush.Freeze();
            return brush;
        }
    }
}
