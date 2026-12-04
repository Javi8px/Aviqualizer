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
    /// an outlined capsule filled full width with the accent under the round black
    /// grip knob and with a dim, unlit version of it above, the gain above the knob
    /// and the frequency underneath. The whole column is the drag target.
    /// </summary>
    public sealed class EqGraph : FrameworkElement
    {
        private const double PadLeft = 18;
        private const double PadRight = 18;
        // the gain label sits just above the track top; anything more here is dead air at the
        // top of the graph card, and the window is sized to the faders, so it is kept tight
        private const double PadTop = 24;
        private const double PadBottom = 46;
        private const double MinDb = -12;
        private const double MaxDb = 12;

        private static Brush MutedBrush;
        private static Brush HoverColumn;

        private static Brush FaderTrack;
        private static Brush FaderChannel;
        private static Brush FaderFill;
        private static Brush FaderFillDim;
        private static Brush KnobBrush;
        private static Brush KnobShadow;
        private static Brush GainTextLit;
        private static Brush[] FaderTone = Array.Empty<Brush>();
        private static Brush GainTextDim;
        private static Brush FaderTopShade;

        private static Pen FaderTrackPen;
        private static Pen FaderLip;

        private static Pen KnobRing;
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

            // the lit part of every fader follows the Dim Lights slider
            Theme.DimChanged += (_, __) =>
            {
                RebuildBrushes();
                PaletteChanged?.Invoke(null, EventArgs.Empty);
            };
        }

        private static void RebuildBrushes()
        {
            // the idle Hz labels follow the palette too: dim red in retro, warm grey elsewhere
            MutedBrush = Theme.IsRetro
                ? Frozen(Color.FromArgb(0xB0, Theme.RetroRed.R, Theme.RetroRed.G, Theme.RetroRed.B))
                : Frozen(Theme.Shift(Color.FromRgb(0x8E, 0x6C, 0x55)));
            HoverColumn = Frozen(Theme.IsRetro
                ? Color.FromArgb(0x12, Theme.RetroRed.R, Theme.RetroRed.G, Theme.RetroRed.B)
                : Theme.Shift(Color.FromArgb(0x12, 0xFF, 0x9A, 0x40)));

            // the housing and knob stay neutral grey/black like the reference art;
            // the rim is black and the top of the inside darkens, so the capsule
            // reads as a groove cut into the panel rather than a tube on it
            FaderTrack = Vertical(Color.FromRgb(0x10, 0x10, 0x14), Color.FromRgb(0x05, 0x05, 0x07));
            FaderChannel = Frozen(Color.FromRgb(0x05, 0x05, 0x07));
            FaderFill = CreateFaderFill();
            // the unlit half is simply the dark channel: no tinted glow, so the column
            // reads as switched off rather than a dim version of the theme colour
            FaderFillDim = FaderChannel;
            FaderTrackPen = FrozenPen(Color.FromRgb(0x00, 0x00, 0x00), 2.4);

            // a faint light edge around the whole housing, outside the black rim
            FaderLip = FrozenPen(Color.FromArgb(0x26, 0xE4, 0xE4, 0xEC), 1);

            FaderTopShade = Vertical(Color.FromArgb(0x66, 0x00, 0x00, 0x00), Color.FromArgb(0x00, 0x00, 0x00, 0x00));

            KnobBrush = Vertical(Color.FromRgb(0x14, 0x14, 0x18), Color.FromRgb(0x00, 0x00, 0x00));
            KnobShadow = Frozen(Color.FromArgb(0xAA, 0x00, 0x00, 0x00));
            KnobRing = FrozenPen(Color.FromRgb(0x04, 0x04, 0x06), 1.8);

            // the gain readout sits in the knob: dim when idle, the fill's own
            // colour while the band is hovered or dragged
            Color fillColour = Theme.IsRetro
                ? Theme.RetroRed
                : Theme.Shift(Color.FromRgb(0xFF, 0x8A, 0x22));
            GainTextLit = Frozen(fillColour);
            GainTextDim = Frozen(Color.FromArgb(0x78, fillColour.R, fillColour.G, fillColour.B));

            // three 1 px tone lines per side of the lit fill, dark at the rim and
            // lighter inwards, so the column reads with depth in every palette
            var toneBrushes = new Brush[3];
            // the depth lines are drawn in the fill's own colour, so they dim with it
            Color tint = Theme.Dim(fillColour);
            var shade = Color.FromRgb(
                (byte)(tint.R * 0.22),
                (byte)(tint.G * 0.22),
                (byte)(tint.B * 0.22));
            double[] mix = { 0.62, 0.42, 0.22 };
            for (int i = 0; i < toneBrushes.Length; i++)
            {
                double t = mix[i];
                toneBrushes[i] = Frozen(Color.FromRgb(
                    (byte)Math.Round(tint.R + (shade.R - tint.R) * t),
                    (byte)Math.Round(tint.G + (shade.G - tint.G) * t),
                    (byte)Math.Round(tint.B + (shade.B - tint.B) * t)));
            }
            FaderTone = toneBrushes;

            GridPen = DashedPen(Theme.Shift(Color.FromArgb(0x2A, 0xFF, 0x9A, 0x50)), 1);
            ZeroPen = FrozenPen(Theme.Shift(Color.FromArgb(0x33, 0xFF, 0xC4, 0x80)), 1);
        }

        private static readonly Typeface Face = new Typeface(UiFont.Family,
            FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);

        private static readonly Typeface GainFace = new Typeface(UiFont.Family,
            FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);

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
                // a tight glow hugging the housing, not the whole band slot
                double cx = XFor(focus);
                double trackWidth = Math.Clamp(slot * 0.22, 16, 28);
                const double pad = 4;
                double columnWidth = trackWidth + pad * 2;
                dc.DrawRectangle(HoverColumn, null,
                    new Rect(cx - columnWidth / 2, top - pad, columnWidth, bottom - top + pad * 2));
            }

            for (int i = 0; i < Gains.Length; i++)
            {
                double x = XFor(i);
                bool active = i == focus;

                DrawFader(dc, x, slot, Gains[i], active, top, bottom, dpi);

                var ft = new FormattedText(FormatFreq(AudioProcessor.BandFreqs[i]), CultureInfo.InvariantCulture,
                    FlowDirection.LeftToRight, Face, 11, active ? GainTextLit : MutedBrush, dpi);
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
        /// A tall fader in the reference's style: an outlined capsule whose inside is
        /// one continuous full-width fill, lit from the foot to the knob and dim above
        /// it, with a round black grip knob and three lines.
        /// </summary>
        private static void DrawFader(DrawingContext dc, double cx, double slot, double gain,
            bool active, double top, double bottom, double dpi)
        {
            double trackWidth = Math.Clamp(slot * 0.22, 16, 28);
            double trackX = cx - trackWidth / 2;

            dc.DrawRectangle(FaderTrack, FaderTrackPen,
                new Rect(trackX, top, trackWidth, bottom - top));

            // faint light lip around the whole housing: the rim catching the room
            // light, which seats the capsule in the panel
            dc.DrawRectangle(null, FaderLip,
                new Rect(trackX - 1, top - 1, trackWidth + 2, bottom - top + 2));

            const double inset = 2.5;
            double innerX = trackX + inset;
            double innerWidth = trackWidth - inset * 2;
            double innerTop = top + inset;
            double innerBottom = bottom - inset;

            dc.DrawRectangle(FaderChannel, null,
                new Rect(innerX, innerTop, innerWidth, innerBottom - innerTop));

            double t = (gain - MinDb) / (MaxDb - MinDb);
            double handleY = innerBottom - t * (innerBottom - innerTop);

            // The inside reads as one capsule: the unlit part above the knob is the
            // same full-width rounded fill as the lit part, just in a dim shade, so
            // dragging only moves the boundary between the two.
            double fillWidth = trackWidth - 2.4;
            double fillX = trackX + 1.2;
            var inside = new Rect(fillX, innerTop, fillWidth, innerBottom - innerTop);

            dc.PushClip(new RectangleGeometry(inside));
            dc.DrawRectangle(FaderFillDim, null, inside);

            // runs up under the knob so its straight top edge is hidden by the grip
            double litTop = handleY - 10;
            if (innerBottom - litTop > 1)
            {
                dc.DrawRectangle(FaderFill, null,
                    new Rect(fillX, litTop, fillWidth, innerBottom - litTop));

                if (FaderTone.Length > 0 && fillWidth > 9)
                {
                    var guide = new GuidelineSet();
                    for (int i = 0; i < FaderTone.Length; i++)
                    {
                        // the edge columns themselves carry the darkest tone, then it
                        // lightens inwards, so no bright sliver sits outside the lines
                        double l = fillX + i;
                        double r = fillX + fillWidth - 1 - i;
                        guide.GuidelinesX.Add(l);
                        guide.GuidelinesX.Add(l + 1);
                        guide.GuidelinesX.Add(r);
                        guide.GuidelinesX.Add(r + 1);
                    }

                    dc.PushGuidelineSet(guide);
                    for (int i = 0; i < FaderTone.Length; i++)
                    {
                        double l = fillX + i;
                        double r = fillX + fillWidth - 1 - i;
                        dc.DrawRectangle(FaderTone[i], null, new Rect(l, litTop, 1, innerBottom - litTop));
                        dc.DrawRectangle(FaderTone[i], null, new Rect(r, litTop, 1, innerBottom - litTop));
                    }
                    dc.Pop();
                }
            }

            // soft shadow under the top lip: the inside sits below the surface
            dc.DrawRectangle(FaderTopShade, null,
                new Rect(fillX, innerTop, fillWidth, Math.Min(22, innerBottom - innerTop)));
            dc.Pop();

            double knobRadius = trackWidth * 0.62 + 2.5;
            dc.DrawEllipse(KnobShadow, null, new Point(cx + 1, handleY + 2.5), knobRadius, knobRadius);
            dc.DrawEllipse(KnobBrush, KnobRing, new Point(cx, handleY), knobRadius, knobRadius);

            // the gain lives in the knob; three characters shrink a little to fit
            string gainText = FormatGain(gain);
            double size = Math.Clamp(knobRadius * 0.68 - (gainText.Length - 2) * 0.9, 7.5, 11.5);
            var gt = new FormattedText(gainText, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                GainFace, size, active ? GainTextLit : GainTextDim, dpi);
            dc.DrawText(gt, new Point(cx - gt.Width / 2, handleY - gt.Height / 2));
        }

        // ---------- brushes ----------

        private static Brush CreateFaderFill()
        {
            // the retro fill is a flat colour from the ladder palette, not a shaded gradient
            if (Theme.IsRetro) return Frozen(Theme.Dim(Theme.RetroRed));

            var brush = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(0, 1)
            };
            // one clean, saturated colour that only shades slightly, like the reference fill
            brush.GradientStops.Add(new GradientStop(Theme.Dim(Theme.Shift(Color.FromRgb(0xFF, 0xB2, 0x54))), 0));
            brush.GradientStops.Add(new GradientStop(Theme.Dim(Theme.Shift(Color.FromRgb(0xFF, 0x8A, 0x22))), 0.55));
            brush.GradientStops.Add(new GradientStop(Theme.Dim(Theme.Shift(Color.FromRgb(0xD6, 0x5E, 0x08))), 1));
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
