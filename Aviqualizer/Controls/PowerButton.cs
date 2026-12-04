using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace Aviqualizer.Controls
{
    /// <summary>
    /// The header power switch, after the on/off button reference: a dark disc with a
    /// thin bezel and a power glyph that lights up, glow included, when it is on.
    /// Drawn rather than pasted from the photo so it takes the active palette and stays
    /// crisp at 32 px; the brushed metal plate around the reference is dropped.
    /// </summary>
    public sealed class PowerButton : FrameworkElement
    {
        private static Brush Face;
        private static Pen OffRing;
        private static Pen OffRingHover;
        private static Pen OffGlyph;
        private static Pen OnRing;
        private static Pen OnGlyph;
        private static Pen Glow;
        private static Pen GlowHover;

        private static event EventHandler PaletteChanged;

        static PowerButton()
        {
            RebuildBrushes();
            Theme.Changed += (_, __) =>
            {
                RebuildBrushes();
                PaletteChanged?.Invoke(null, EventArgs.Empty);
            };

            // the lit switch follows the Dim Lights slider; the grey off state is left alone
            Theme.DimChanged += (_, __) =>
            {
                RebuildBrushes();
                PaletteChanged?.Invoke(null, EventArgs.Empty);
            };
        }

        private static void RebuildBrushes()
        {
            var face = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(0, 1)
            };
            face.GradientStops.Add(new GradientStop(Color.FromRgb(0x1C, 0x1C, 0x21), 0));
            face.GradientStops.Add(new GradientStop(Color.FromRgb(0x06, 0x06, 0x08), 1));
            face.Freeze();
            Face = face;

            // off is grey in the hue palettes, but the retro palette reads a red switch
            if (Theme.IsRetro)
            {
                OffRing = FrozenPen(Theme.RetroRed, 1.8);
                OffRingHover = FrozenPen(Color.FromRgb(0xFF, 0x6B, 0x57), 1.8);
                OffGlyph = FrozenPen(Theme.RetroRed, 2);
            }
            else
            {
                OffRing = FrozenPen(Color.FromRgb(0x32, 0x32, 0x38), 1.8);
                OffRingHover = FrozenPen(Color.FromRgb(0x4A, 0x4A, 0x52), 1.8);
                OffGlyph = FrozenPen(Color.FromRgb(0x4E, 0x4E, 0x56), 2);
            }
            OnRing = FrozenPen(Theme.Dim(Theme.Accent(Color.FromRgb(0xFF, 0x9A, 0x2E), Theme.RetroGreen)), 1.8);
            OnGlyph = FrozenPen(Theme.Dim(Theme.Accent(Color.FromRgb(0xFF, 0xC4, 0x6A), Theme.RetroGreen)), 2);
            Glow = FrozenPen(Theme.Dim(Theme.Accent(Color.FromArgb(0x3C, 0xFF, 0xC4, 0x6A),
                Color.FromArgb(0x3C, 0x22, 0xD4, 0x0F))), 5);
            GlowHover = FrozenPen(Theme.Dim(Theme.Accent(Color.FromArgb(0x70, 0xFF, 0xC4, 0x6A),
                Color.FromArgb(0x70, 0x22, 0xD4, 0x0F))), 6);
        }

        private bool _on = true;
        private bool _hover;

        public PowerButton()
        {
            Cursor = Cursors.Hand;
            PaletteChanged += (_, __) => InvalidateVisual();
            MouseEnter += (_, __) => { _hover = true; InvalidateVisual(); };
            MouseLeave += (_, __) => { _hover = false; InvalidateVisual(); };
        }

        public bool IsOn
        {
            get => _on;
            set
            {
                if (_on == value) return;
                _on = value;
                InvalidateVisual();
            }
        }

        public event EventHandler Toggled;

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            _on = !_on;
            InvalidateVisual();
            e.Handled = true;
            Toggled?.Invoke(this, EventArgs.Empty);
        }

        protected override void OnRender(DrawingContext dc)
        {
            double size = Math.Min(ActualWidth, ActualHeight);
            if (size < 8) return;

            var centre = new Point(ActualWidth / 2, ActualHeight / 2);
            double outer = size / 2 - 0.5;
            double bezel = outer - 1.6;

            dc.DrawEllipse(Face, null, centre, outer, outer);

            if (_on)
            {
                // one wide, translucent ring plus a halo around the glyph: the neon bloom
                Pen glow = _hover ? GlowHover : Glow;
                dc.DrawEllipse(null, glow, centre, bezel - 0.5, bezel - 0.5);
                dc.DrawEllipse(null, glow, centre, bezel * 0.55, bezel * 0.55);
            }

            Pen ring = _on ? OnRing : _hover ? OffRingHover : OffRing;
            dc.DrawEllipse(null, ring, centre, bezel, bezel);

            DrawGlyph(dc, centre, bezel * 0.52, _on ? OnGlyph : OffGlyph);
        }

        private static void DrawGlyph(DrawingContext dc, Point centre, double radius, Pen pen)
        {
            // the symbol's ring, open at the top
            double start = -55 * Math.PI / 180.0;
            double sweep = 290 * Math.PI / 180.0;

            var geometry = new StreamGeometry();
            using (StreamGeometryContext ctx = geometry.Open())
            {
                ctx.BeginFigure(PointOn(centre, radius, start), false, false);
                ctx.ArcTo(PointOn(centre, radius, start + sweep), new Size(radius, radius),
                    0, true, SweepDirection.Clockwise, true, false);
            }

            geometry.Freeze();
            dc.DrawGeometry(null, pen, geometry);

            dc.DrawLine(pen,
                new Point(centre.X, centre.Y - radius - 1.4),
                new Point(centre.X, centre.Y - radius * 0.05));
        }

        private static Point PointOn(Point centre, double radius, double angle)
            => new Point(centre.X + radius * Math.Cos(angle), centre.Y + radius * Math.Sin(angle));

        private static Pen FrozenPen(Color c, double thickness)
        {
            var pen = new Pen(new SolidColorBrush(c), thickness);
            pen.Freeze();
            return pen;
        }
    }
}
