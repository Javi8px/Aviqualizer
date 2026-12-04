using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace AviqualizerSetup
{
    /// <summary>
    /// Header glyph button painted like the app's IconButton: a 6 px rounded hover plate
    /// instead of the flat square Windows Forms draws, with a white glyph while hot.
    /// </summary>
    internal sealed class WindowGlyphButton : Button
    {
        private readonly Color _hover;
        private readonly Color _surface;
        private readonly Color _glyph;
        private bool _hot;

        public WindowGlyphButton(string glyph, Color hover, Color surface, Color foreground)
        {
            Text = glyph;
            _hover = hover;
            _surface = surface;
            _glyph = foreground;

            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = surface;
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            Font = new Font("Segoe MDL2 Assets", 10f);
            Cursor = Cursors.Hand;
            TabStop = false;
        }

        protected override void OnMouseEnter(System.EventArgs e)
        {
            base.OnMouseEnter(e);
            _hot = true;
            Invalidate();
        }

        protected override void OnMouseLeave(System.EventArgs e)
        {
            base.OnMouseLeave(e);
            _hot = false;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            CarbonSurface.PaintBehind(g, this);

            Rectangle bounds = new Rectangle(0, 0, Width - 1, Height - 1);

            if (_hot)
            {
                using GraphicsPath plate = Rounded(bounds, 6);
                using SolidBrush fill = new SolidBrush(_hover);
                g.FillPath(fill, plate);
            }

            TextRenderer.DrawText(g, Text, Font, bounds,
                _hot ? Color.White : _glyph,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }

        private static GraphicsPath Rounded(Rectangle bounds, int radius)
        {
            int diameter = radius * 2;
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
