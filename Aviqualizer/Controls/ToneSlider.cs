using System;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace Aviqualizer.Controls
{
    /// <summary>FxSound-style effect row: label above a thin track with a round handle and a readout.</summary>
    public sealed class ToneSlider : FrameworkElement
    {
        private const double TrackLeft = 2;
        private const double TrackRightPad = 2;
        private const double TrackY = 39;
        private const double KnobRadius = 9.5;

        /// <summary>
        /// How far down the row the label and its readout sit. They were drawn at the very top of
        /// the 54 px row, which left a wide gap above the track; dropping them keeps the name and
        /// the number level with each other and closer to the bar they belong to. The help sheet
        /// reads this too, so its headings stay level with the labels.
        /// </summary>
        public const double LabelTop = 11;

        private static Brush LabelBrush;
        private static Brush ValueBrush;
        private static Brush DimBrush;
        private static Brush KnobFace;
        private static Brush KnobShadow;
        private static Brush FillBrush;
        private static Pen KnobRing;
        private static Pen KnobGrip;

        private static event EventHandler PaletteChanged;

        static ToneSlider()
        {
            RebuildBrushes();
            Theme.Changed += (_, __) =>
            {
                RebuildBrushes();
                PaletteChanged?.Invoke(null, EventArgs.Empty);
            };

            // the filled part of the track follows the Dim Lights slider
            Theme.DimChanged += (_, __) =>
            {
                RebuildBrushes();
                PaletteChanged?.Invoke(null, EventArgs.Empty);
            };
        }

        private static void RebuildBrushes()
        {
            LabelBrush = Frozen(Theme.Shift(Color.FromRgb(0xEA, 0xD6, 0xC4)));
            ValueBrush = Frozen(Theme.Dim(Theme.Shift(Color.FromRgb(0xFF, 0xBE, 0x76))));
            // in retro the unfilled track is dark green so it belongs with the green fill
            DimBrush = Theme.IsRetro
                ? Frozen(Color.FromRgb(0x0A, 0x2E, 0x06))
                : Frozen(Theme.Shift(Color.FromRgb(0x2A, 0x18, 0x0F)));
            FillBrush = CreateFillBrush();

            // the handle matches the EQ faders: black disc, black ring, themed grip lines
            KnobFace = Vertical(Color.FromRgb(0x14, 0x14, 0x18), Color.FromRgb(0x00, 0x00, 0x00));
            KnobShadow = Frozen(Color.FromArgb(0xAA, 0x00, 0x00, 0x00));
            KnobRing = FrozenPen(Color.FromRgb(0x04, 0x04, 0x06), 1.6);
            KnobGrip = FrozenPen(Theme.Dim(Theme.Accent(Color.FromRgb(0xFF, 0xE2, 0xA6), Theme.RetroGreen)), 1.4);
        }

        private static readonly Typeface Face = new Typeface(UiFont.Family,
            FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);

        private double _value;

        public string Label { get; set; } = string.Empty;

        public double MinValue { get; set; }

        public double MaxValue { get; set; } = 10;

        public int Decimals { get; set; }

        public string Suffix { get; set; } = string.Empty;

        public bool SignPositive { get; set; }

        public double Value
        {
            get => _value;
            set
            {
                double clamped = Math.Clamp(Snap(value), MinValue, MaxValue);
                if (Math.Abs(clamped - _value) < 0.0001) return;
                _value = clamped;
                InvalidateVisual();
                ValueChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public event EventHandler ValueChanged;

        public ToneSlider()
        {
            Height = 54;
            SizeChanged += (_, __) => InvalidateVisual();
            PaletteChanged += (_, __) => InvalidateVisual();
            Cursor = Cursors.Hand;
        }

        public void SetValueSilent(double value)
        {
            _value = Math.Clamp(Snap(value), MinValue, MaxValue);
            InvalidateVisual();
        }

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            CaptureMouse();
            SetFromPoint(e.GetPosition(this).X);
            e.Handled = true;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (IsMouseCaptured) SetFromPoint(e.GetPosition(this).X);
        }

        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            if (IsMouseCaptured) ReleaseMouseCapture();
        }

        protected override void OnMouseWheel(MouseWheelEventArgs e)
        {
            base.OnMouseWheel(e);
            Value = _value + (e.Delta > 0 ? Step : -Step);
            e.Handled = true;
        }

        /// <summary>
        /// One stop of the readout's own scale: 1 on a whole-number slider, 0.1 on one that shows a
        /// decimal. The handle never steps by less than that, so every stop moves the number on
        /// screen. Without it a 0-10 slider stepped in halves while showing whole numbers: the top
        /// two stops both read "10" though only the last gave the engine a full 10.
        /// </summary>
        private double DisplayUnit => Math.Pow(10, -Math.Clamp(Decimals, 0, 6));

        private double Step => Math.Max(DisplayUnit, (MaxValue - MinValue) / 20.0);

        /// <summary>Rounds to what the readout can show, so the number is the value the engine gets.</summary>
        private double Snap(double value)
        {
            double unit = DisplayUnit;
            double snapped = Math.Round(value / unit) * unit;
            return Decimals > 0 ? Math.Round(snapped, Decimals) : snapped;
        }

        private void SetFromPoint(double x)
        {
            double width = Math.Max(1, ActualWidth - TrackLeft - TrackRightPad);
            double travel = Math.Max(1, width - KnobRadius * 2);
            double t = Math.Clamp((x - TrackLeft - KnobRadius) / travel, 0, 1);
            double raw = MinValue + t * (MaxValue - MinValue);
            double step = Step;
            Value = Math.Round(raw / step) * step;
        }

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth;
            if (w <= TrackLeft + 10) return;

            double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;

            var label = new FormattedText(Label, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                Face, 12.5, LabelBrush, dpi);
            dc.DrawText(label, new Point(0, LabelTop));

            string text = _value.ToString("F" + Decimals, CultureInfo.InvariantCulture);
            if (SignPositive && _value > 0.0001) text = "+" + text;
            text += Suffix;

            var readout = new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                Face, 11.5, ValueBrush, dpi);
            dc.DrawText(readout, new Point(w - readout.Width, LabelTop + 1));

            double trackWidth = w - TrackLeft - TrackRightPad;
            double t = MaxValue - MinValue <= 0 ? 0 : (_value - MinValue) / (MaxValue - MinValue);
            // the round handle is wider than the bar, so it travels inside the bar's ends
            double travel = Math.Max(1, trackWidth - KnobRadius * 2);
            double knobX = TrackLeft + KnobRadius + t * travel;

            dc.DrawRoundedRectangle(DimBrush, null,
                new Rect(TrackLeft, TrackY - 2, trackWidth, 4), 2, 2);

            if (t > 0.001)
            {
                dc.DrawRoundedRectangle(FillBrush, null,
                    new Rect(TrackLeft, TrackY - 2, Math.Max(3, knobX - TrackLeft), 4), 2, 2);
            }

            dc.DrawEllipse(KnobShadow, null, new Point(knobX + 0.5, TrackY + 1.5), KnobRadius, KnobRadius);
            dc.DrawEllipse(KnobFace, KnobRing, new Point(knobX, TrackY), KnobRadius, KnobRadius);

            // vertical grip lines, since this knob travels horizontally
            double gripHalf = KnobRadius * 0.46;
            for (int line = -1; line <= 1; line++)
                dc.DrawLine(KnobGrip,
                    new Point(knobX + line * 2.6, TrackY - gripHalf),
                    new Point(knobX + line * 2.6, TrackY + gripHalf));
        }

        private static Brush CreateFillBrush()
        {
            // flat retro green, matching the EQ's faders in that palette
            if (Theme.IsRetro) return Frozen(Theme.Dim(Theme.RetroGreen));

            var brush = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0.5),
                EndPoint = new Point(1, 0.5)
            };
            brush.GradientStops.Add(new GradientStop(Theme.Dim(Theme.Shift(Color.FromRgb(0x8E, 0x2C, 0x04))), 0));
            brush.GradientStops.Add(new GradientStop(Theme.Dim(Theme.Shift(Color.FromRgb(0xFF, 0x8A, 0x22))), 0.7));
            brush.GradientStops.Add(new GradientStop(Theme.Dim(Theme.Shift(Color.FromRgb(0xFF, 0xC0, 0x78))), 1));
            brush.Freeze();
            return brush;
        }

        private static Brush Vertical(Color top, Color bottom)
        {
            var brush = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(0, 1)
            };
            brush.GradientStops.Add(new GradientStop(top, 0));
            brush.GradientStops.Add(new GradientStop(bottom, 1));
            brush.Freeze();
            return brush;
        }

        private static Brush Frozen(Color c)
        {
            var brush = new SolidColorBrush(c);
            brush.Freeze();
            return brush;
        }

        private static Brush Frozen(byte r, byte g, byte b) => Frozen(Color.FromRgb(r, g, b));

        private static Pen FrozenPen(Color c, double thickness)
        {
            var pen = new Pen(new SolidColorBrush(c), thickness);
            pen.Freeze();
            return pen;
        }
    }
}
