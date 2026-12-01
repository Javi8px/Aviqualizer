using System;
using System.Windows;
using System.Windows.Media;

namespace Aviqualizer.Controls
{
    /// <summary>
    /// Two long horizontal bars, one per channel, that replace the bar spectrum on the
    /// Equalizer page. Each bar fills from the left with the slider gradient, a bright
    /// leading cap and a peak tick that sinks back slowly.
    /// </summary>
    public sealed class StereoMeterView : FrameworkElement
    {
        private float _left, _right;
        private double _peakLeft, _peakRight;

        private static LinearGradientBrush FillBrush;
        private static Brush TrackBrush;
        private static Pen TrackPen;
        private static Brush GlowBrush;
        private static Brush CapBrush;
        private static Brush PeakBrush;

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
            var fill = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0.5),
                EndPoint = new Point(1, 0.5)
            };
            fill.GradientStops.Add(new GradientStop(Theme.Shift(Color.FromRgb(0x8E, 0x2C, 0x04)), 0));
            fill.GradientStops.Add(new GradientStop(Theme.Shift(Color.FromRgb(0xFF, 0x8A, 0x22)), 0.7));
            fill.GradientStops.Add(new GradientStop(Theme.Shift(Color.FromRgb(0xFF, 0xC0, 0x78)), 1));
            fill.Freeze();
            FillBrush = fill;

            TrackBrush = Frozen(Theme.Shift(Color.FromRgb(0x1A, 0x0C, 0x05)));
            TrackPen = FrozenPen(Theme.Shift(Color.FromRgb(0x45, 0x2A, 0x13)), 1);
            GlowBrush = Frozen(Theme.Shift(Color.FromArgb(0x30, 0xFF, 0x8A, 0x22)));
            CapBrush = Frozen(Theme.Shift(Color.FromRgb(0xFF, 0xF3, 0xDC)));
            PeakBrush = Frozen(Theme.Shift(Color.FromArgb(0xDD, 0xFF, 0xD9, 0xA0)));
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
            if (w < 40 || h < 16) return;

            double barHeight = Math.Clamp(h * 0.30, 3, 26);
            double gap = Math.Clamp(h * 0.18, 3, 22);
            double radius = barHeight / 2;
            double top = (h - (barHeight * 2 + gap)) / 2;

            DrawBar(dc, top, w, barHeight, radius, _left, _peakLeft);
            DrawBar(dc, top + barHeight + gap, w, barHeight, radius, _right, _peakRight);
        }

        private static void DrawBar(DrawingContext dc, double y, double w, double barHeight,
            double radius, double level, double peak)
        {
            dc.DrawRoundedRectangle(TrackBrush, TrackPen, new Rect(0, y, w, barHeight), radius, radius);

            double fillWidth = Math.Max(0, level * w);
            if (fillWidth >= 4)
            {
                dc.DrawRoundedRectangle(GlowBrush, null,
                    new Rect(0, y - 3, fillWidth, barHeight + 6), radius + 3, radius + 3);
                dc.DrawRoundedRectangle(FillBrush, null,
                    new Rect(0, y, fillWidth, barHeight), radius, radius);

                double capWidth = Math.Min(3, fillWidth);
                dc.DrawRoundedRectangle(CapBrush, null,
                    new Rect(fillWidth - capWidth, y, capWidth, barHeight), radius, radius);
            }

            if (peak > 0.02)
            {
                double x = Math.Min(peak * w, w - 3);
                dc.DrawRoundedRectangle(PeakBrush, null,
                    new Rect(x, y - 2, 3, barHeight + 4), 1.5, 1.5);
            }
        }

        private static Brush Frozen(Color c)
        {
            var brush = new SolidColorBrush(c);
            brush.Freeze();
            return brush;
        }

        private static Pen FrozenPen(Color c, double thickness)
        {
            var pen = new Pen(new SolidColorBrush(c), thickness);
            pen.Freeze();
            return pen;
        }
    }
}
