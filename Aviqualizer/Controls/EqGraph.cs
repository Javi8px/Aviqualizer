using System;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Aviqualizer.Audio;

namespace Aviqualizer.Controls
{
    /// <summary>
    /// The equaliser, drawn as a bank of tall vertical faders in the theme colours:
    /// an outlined capsule with a tick ruler, a hatched accent fill under a round
    /// black grip knob, the gain above the knob and the frequency underneath.
    /// The whole column is the drag target.
    /// </summary>
    public sealed class EqGraph : FrameworkElement
    {
        private const double PadLeft = 18;
        private const double PadRight = 18;
        private const double PadTop = 36;
        private const double PadBottom = 46;
        private const double MinDb = -12;
        private const double MaxDb = 12;

        private static Brush LabelBrush;
        private static Brush ValueBrush;
        private static Brush MutedBrush;
        private static Brush HoverColumn;

        private static Brush FaderTrack;
        private static Brush FaderChannel;
        private static Brush FaderFill;
        private static Brush KnobBrush;
        private static Brush KnobShadow;

        private static Pen FaderTrackPen;
        private static Pen TickPen;

        private static Pen KnobRing;
        private static Pen KnobGrip;
        private static Pen KnobGripDim;
        private static Pen GridPen;
        private static Pen ZeroPen;

        private static event EventHandler PaletteChanged;

        static EqGraph()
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
            LabelBrush = Frozen(Theme.Shift(Color.FromRgb(0xFF, 0xD2, 0xA8)));
            ValueBrush = Frozen(Theme.Shift(Color.FromRgb(0xFF, 0xF6, 0xE6)));
            MutedBrush = Frozen(Theme.Shift(Color.FromRgb(0x8E, 0x6C, 0x55)));
            HoverColumn = Frozen(Theme.Shift(Color.FromArgb(0x0C, 0xFF, 0x9A, 0x40)));

            // the housing, ruler and knob stay neutral grey/black like the reference art
            FaderTrack = Vertical(Color.FromRgb(0x18, 0x18, 0x1C), Color.FromRgb(0x08, 0x08, 0x0B));
            FaderChannel = Frozen(Color.FromRgb(0x05, 0x05, 0x07));
            FaderFill = CreateFaderFill();
            FaderTrackPen = FrozenPen(Color.FromRgb(0x05, 0x05, 0x08), 2);

            TickPen = FrozenPen(Theme.Accent(Color.FromArgb(0xC8, 0xFF, 0x9A, 0x2E),
                Color.FromArgb(0xC8, 0x22, 0xD4, 0x0F)), 1);

            KnobBrush = Vertical(Color.FromRgb(0x14, 0x14, 0x18), Color.FromRgb(0x00, 0x00, 0x00));
            KnobShadow = Frozen(Color.FromArgb(0xAA, 0x00, 0x00, 0x00));
            KnobRing = FrozenPen(Color.FromRgb(0x04, 0x04, 0x06), 1.8);
            KnobGrip = FrozenPen(Theme.Accent(Color.FromRgb(0xFF, 0xE2, 0xA6), Theme.RetroRed), 1.8);
            KnobGripDim = FrozenPen(Theme.Accent(Color.FromArgb(0x99, 0xFF, 0xE2, 0xA6),
                Color.FromArgb(0xB4, 0xFF, 0x2A, 0x14)), 1.8);
            GridPen = DashedPen(Theme.Shift(Color.FromArgb(0x2A, 0xFF, 0x9A, 0x50)), 1);
            ZeroPen = FrozenPen(Theme.Shift(Color.FromArgb(0x33, 0xFF, 0xC4, 0x80)), 1);
        }

        private static readonly Typeface Face = new Typeface(UiFont.Family,
            FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);

        private int _dragIndex = -1;
        private int _hoverIndex = -1;

        public double[] Gains { get; } = new double[AudioProcessor.BandCount];

        public event EventHandler GainsChanged;

        public EqGraph()
        {
            MinWidth = 360;
            MinHeight = 200;
            SizeChanged += (_, __) => InvalidateVisual();
            PaletteChanged += (_, __) => InvalidateVisual();
            Cursor = Cursors.Hand;
        }

        public void SetGains(double[] gains, bool silent = true)
        {
            if (gains == null) return;

            int n = Math.Min(gains.Length, Gains.Length);
            for (int i = 0; i < n; i++)
                Gains[i] = Math.Clamp(gains[i], MinDb, MaxDb);
            InvalidateVisual();
        }

        // ---------- geometry ----------

        private double SlotWidth => (ActualWidth - PadLeft - PadRight) / Math.Max(1, Gains.Length);

        private double XFor(int index)
        {
            double slot = SlotWidth;
            return PadLeft + slot * (index + 0.5);
        }

        private double FaderTop => PadTop;
        private double FaderBottom => ActualHeight - PadBottom;

        private double YFor(double db)
        {
            double height = FaderBottom - FaderTop;
            double t = (MaxDb - db) / (MaxDb - MinDb);
            return FaderTop + t * height;
        }

        private double DbFor(double y)
        {
            double height = FaderBottom - FaderTop;
            if (height <= 0) return 0;
            double t = (y - FaderTop) / height;
            return Math.Clamp(MaxDb - t * (MaxDb - MinDb), MinDb, MaxDb);
        }

        private int NearestBand(double x)
        {
            if (Gains.Length == 0) return -1;

            double slot = SlotWidth;
            int index = (int)Math.Floor((x - PadLeft) / slot);
            index = Math.Clamp(index, 0, Gains.Length - 1);

            return Math.Abs(XFor(index) - x) <= slot / 2 ? index : -1;
        }

        // ---------- input ----------

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonDown(e);

            Point p = e.GetPosition(this);
            int index = NearestBand(p.X);
            if (index < 0) return;

            if (e.ClickCount == 2)
            {
                Gains[index] = 0;
                InvalidateVisual();
                GainsChanged?.Invoke(this, EventArgs.Empty);
                return;
            }

            _dragIndex = index;
            CaptureMouse();
            Gains[index] = DbFor(p.Y);
            InvalidateVisual();
            GainsChanged?.Invoke(this, EventArgs.Empty);
            e.Handled = true;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);

            Point p = e.GetPosition(this);

            if (_dragIndex < 0)
            {
                int hover = NearestBand(p.X);
                if (hover != _hoverIndex)
                {
                    _hoverIndex = hover;
                    InvalidateVisual();
                }
                return;
            }

            if (!IsMouseCaptured) return;

            Gains[_dragIndex] = DbFor(p.Y);
            InvalidateVisual();
            GainsChanged?.Invoke(this, EventArgs.Empty);
        }

        protected override void OnMouseLeave(MouseEventArgs e)
        {
            base.OnMouseLeave(e);
            if (_hoverIndex != -1)
            {
                _hoverIndex = -1;
                InvalidateVisual();
            }
        }

        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            if (IsMouseCaptured) ReleaseMouseCapture();
            _dragIndex = -1;
            InvalidateVisual();
        }

        protected override void OnMouseWheel(MouseWheelEventArgs e)
        {
            base.OnMouseWheel(e);

            int index = _dragIndex >= 0 ? _dragIndex : NearestBand(e.GetPosition(this).X);
            if (index < 0) return;

            Gains[index] = Math.Clamp(Gains[index] + (e.Delta > 0 ? 0.5 : -0.5), MinDb, MaxDb);
            InvalidateVisual();
            GainsChanged?.Invoke(this, EventArgs.Empty);
            e.Handled = true;
        }

        // ---------- drawing ----------

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth;
            double h = ActualHeight;
            if (w <= PadLeft + PadRight + 10 || h <= PadTop + PadBottom + 20) return;

            double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
            double slot = SlotWidth;
            double top = FaderTop;
            double bottom = FaderBottom;

            int focus = _dragIndex >= 0 ? _dragIndex : _hoverIndex;

            // faint dB guides, the zero line a little stronger
            foreach (double db in new[] { 6.0, 0.0, -6.0 })
            {
                double y = YFor(db);
                dc.DrawLine(db == 0 ? ZeroPen : GridPen,
                    new Point(PadLeft, y), new Point(w - PadRight, y));
            }

            if (focus >= 0 && focus < Gains.Length)
            {
                double cx = XFor(focus);
                dc.DrawRoundedRectangle(HoverColumn, null,
                    new Rect(cx - slot / 2 + 1, top - 12, slot - 2, bottom - top + 32), 8, 8);
            }

            for (int i = 0; i < Gains.Length; i++)
            {
                double x = XFor(i);
                bool active = i == focus;

                DrawFader(dc, x, slot, Gains[i], active, top, bottom);

                double handleY = YFor(Gains[i]);
                string gainText = FormatGain(Gains[i]);
                var gt = new FormattedText(gainText, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                    Face, 12, active ? ValueBrush : LabelBrush, dpi);
                double gy = Math.Max(0, handleY - 20 - gt.Height);
                dc.DrawText(gt, new Point(x - gt.Width / 2, gy));

                var ft = new FormattedText(FormatFreq(AudioProcessor.BandFreqs[i]), CultureInfo.InvariantCulture,
                    FlowDirection.LeftToRight, Face, 11, active ? ValueBrush : MutedBrush, dpi);
                dc.DrawText(ft, new Point(x - ft.Width / 2, h - 28));
            }
        }

        private static string FormatGain(double db)
        {
            int rounded = (int)Math.Round(db);
            if (rounded == 0) return "0";
            return (rounded > 0 ? "+" : "") + rounded.ToString(CultureInfo.InvariantCulture);
        }

        private static string FormatFreq(double hz)
        {
            if (hz >= 1000)
                return (hz / 1000.0).ToString("0.00", CultureInfo.InvariantCulture) + " kHz";
            return hz.ToString("0", CultureInfo.InvariantCulture) + " Hz";
        }

        /// <summary>
        /// A tall fader in the reference's style: an outlined capsule around a darker
        /// channel, a fine tick ruler down one side, a diagonally hatched accent fill
        /// from the foot to the knob, and a round black grip knob with three lines.
        /// </summary>
        private static void DrawFader(DrawingContext dc, double cx, double slot, double gain,
            bool active, double top, double bottom)
        {
            double trackWidth = Math.Clamp(slot * 0.22, 16, 28);
            double trackX = cx - trackWidth / 2;
            double radius = trackWidth * 0.32;

            dc.DrawRoundedRectangle(FaderTrack, FaderTrackPen,
                new Rect(trackX, top, trackWidth, bottom - top), radius, radius);

            const double inset = 2.5;
            double innerX = trackX + inset;
            double innerWidth = trackWidth - inset * 2;
            double innerTop = top + inset;
            double innerBottom = bottom - inset;

            dc.DrawRoundedRectangle(FaderChannel, null,
                new Rect(innerX, innerTop, innerWidth, innerBottom - innerTop), radius * 0.8, radius * 0.8);

            double t = (gain - MinDb) / (MaxDb - MinDb);
            double handleY = innerBottom - t * (innerBottom - innerTop);

            // the fill spans the whole inside of the capsule, right up to the outline
            double fillWidth = trackWidth - 2.4;
            double fillX = trackX + 1.2;
            double fillTop = Math.Min(handleY, innerBottom - 3);

            // fine tick ruler down the right of the channel, under the fill from the knob down
            double tickLeft = innerX + innerWidth * 0.58;
            double tickRight = innerX + innerWidth - 2;
            if (tickRight > tickLeft + 1)
            {
                for (double y = innerTop + 5; y < innerBottom - 4; y += 2.6)
                    dc.DrawLine(TickPen, new Point(tickLeft, y), new Point(tickRight, y));
            }

            if (innerBottom - fillTop > 2)
            {
                // runs up under the knob so its rounded top is hidden by the grip
                double extend = fillTop - 10;
                var area = new Rect(fillX, extend, fillWidth, innerBottom - extend);
                dc.PushClip(new RectangleGeometry(area, radius, radius));
                dc.DrawRectangle(FaderFill, null, area);
                dc.Pop();
            }

            double knobRadius = trackWidth * 0.62 + 2.5;
            dc.DrawEllipse(KnobShadow, null, new Point(cx + 1, handleY + 2.5), knobRadius, knobRadius);
            dc.DrawEllipse(KnobBrush, KnobRing, new Point(cx, handleY), knobRadius, knobRadius);

            double gripHalf = knobRadius * 0.44;
            Pen grip = active ? KnobGrip : KnobGripDim;
            for (int line = -1; line <= 1; line++)
                dc.DrawLine(grip,
                    new Point(cx - gripHalf, handleY + line * 3.1),
                    new Point(cx + gripHalf, handleY + line * 3.1));
        }

        // ---------- brushes ----------

        private static Brush CreateFaderFill()
        {
            // the retro fill is the bar ladder's flat green, not a shaded gradient
            if (Theme.IsRetro) return Frozen(Theme.RetroGreen);

            var brush = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(0, 1)
            };
            // one clean, saturated colour that only shades slightly, like the reference fill
            brush.GradientStops.Add(new GradientStop(Theme.Shift(Color.FromRgb(0xFF, 0xB2, 0x54)), 0));
            brush.GradientStops.Add(new GradientStop(Theme.Shift(Color.FromRgb(0xFF, 0x8A, 0x22)), 0.55));
            brush.GradientStops.Add(new GradientStop(Theme.Shift(Color.FromRgb(0xD6, 0x5E, 0x08)), 1));
            brush.Freeze();
            return brush;
        }

        private static Brush Vertical(Color from, Color to)
        {
            var brush = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
            brush.GradientStops.Add(new GradientStop(from, 0));
            brush.GradientStops.Add(new GradientStop(to, 1));
            brush.Freeze();
            return brush;
        }

        private static Brush Frozen(Color c)
        {
            var brush = new SolidColorBrush(c);
            brush.Freeze();
            return brush;
        }

        private static Pen FrozenPen(Color c, double thickness)
        {
            var pen = new Pen(new SolidColorBrush(c), thickness)
            {
                StartLineCap = PenLineCap.Round,
                EndLineCap = PenLineCap.Round,
                LineJoin = PenLineJoin.Round
            };
            pen.Freeze();
            return pen;
        }

        private static Pen DashedPen(Color c, double thickness)
        {
            var pen = new Pen(new SolidColorBrush(c), thickness)
            {
                DashStyle = new DashStyle(new double[] { 2, 5 }, 0),
                DashCap = PenLineCap.Round
            };
            pen.Freeze();
            return pen;
        }
    }
}
