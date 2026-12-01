using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace AviqualizerSetup
{
    /// <summary>
    /// One palette in the theme row: a rounded pill of that palette's gradient, outlined
    /// when it is the active one — the same swatch the app's Settings tab shows.
    /// </summary>
    internal sealed class ThemeSwatch : Control
    {
        private bool _hot;

        public Palette Palette { get; }

        public ThemeSwatch(Palette palette)
        {
            Palette = palette;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = InstTheme.Surface;
            Cursor = Cursors.Hand;
            TabStop = false;
            // a swatch is a swatch, not a focusable widget: without this the base class
            // parks a white dotted focus rectangle around the pill after every click
            SetStyle(ControlStyles.Selectable, false);
            AccessibleName = palette.Name;
            Tag = palette.Key;
        }

        public bool Active => ReferenceEquals(InstTheme.Current, Palette);

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            _hot = true;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hot = false;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);

            // inset by the pen so the ring is not clipped, and a radius of exactly half the
            // height makes a true circle — the old Height/2 radius on a Width-1 box pushed
            // the arc centres outside the rect and notched the corners
            Rectangle bounds = Rectangle.Inflate(ClientRectangle, -1, -1);
            using GraphicsPath pill = Rounded(bounds, Math.Min(bounds.Width, bounds.Height) / 2);

            using (LinearGradientBrush fill = InstTheme.Gradient(bounds, InstTheme.SwatchBlend(Palette)))
                g.FillPath(fill, pill);

            Color ring = Active
                ? InstTheme.Text
                : (_hot ? InstTheme.LineHot : InstTheme.Line);

            using (Pen pen = new Pen(ring, Active ? 1.8f : 1f))
                g.DrawPath(pen, pill);
        }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            InstTheme.Set(Palette.Key);
        }

        private static GraphicsPath Rounded(Rectangle bounds, int radius)
        {
            int diameter = Math.Min(Math.Max(2, radius * 2), Math.Min(bounds.Width, bounds.Height));
            GraphicsPath path = new GraphicsPath();
            path.AddArc(bounds.X, bounds.Y, diameter, diameter, 180, 90);
            path.AddArc(bounds.Right - diameter, bounds.Y, diameter, diameter, 270, 90);
            path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - diameter, diameter, diameter, 90, 90);
            path.CloseFigure();
            return path;
        }
    }
}
