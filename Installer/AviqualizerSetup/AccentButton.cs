using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace AviqualizerSetup
{
    /// <summary>
    /// Primary button painted like the app's AccentButton: a 6 px pill filled with the
    /// EmberGradient (Retro gets the solid red of the app's Settings button), a soft glow of the
    /// palette accent, and PillInk on top — bright ink normally, black on Retro's flat fills.
    /// Under the pointer the app shows a 1 px edge in ButtonHoverEdge.
    /// </summary>
    internal sealed class AccentButton : Button
    {
        private bool _hot;

        public AccentButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Color.Black;
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            Font = new Font("Segoe UI Semibold", 10f);
            Cursor = Cursors.Hand;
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

            // the margin holds the app's 16 px glow, which a WinForms paint would otherwise clip
            Rectangle inner = Rectangle.Inflate(bounds, -5, -5);

            if (Enabled) PaintGlow(g, inner);

            using (GraphicsPath path = Rounded(inner, 6))
            {
                if (InstTheme.IsRetro)
                {
                    using var fill = new SolidBrush(InstTheme.RetroRed);
                    g.FillPath(fill, path);
                }
                else
                {
                    using LinearGradientBrush fill = InstTheme.Gradient(inner, InstTheme.PillBlend());
                    g.FillPath(fill, path);
                }

                // the app's pill has no stroke of its own; the edge only appears on hover
                if (_hot)
                {
                    using var edge = new Pen(InstTheme.HoverEdge);
                    g.DrawPath(edge, path);
                }
            }

            Color textColor = Enabled ? InstTheme.PillInk : InstTheme.DisabledText;
            TextRenderer.DrawText(g, Text, Font, inner, textColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }

        /// <summary>Soft halo in the fill's own colour, standing in for the app's 16 px drop shadow.</summary>
        private static void PaintGlow(Graphics g, Rectangle inner)
        {
            Color glow = InstTheme.AccentGlow;

            for (int i = 8; i >= 1; i--)
            {
                int alpha = 42 - i * 5;
                if (alpha <= 0) continue;

                using GraphicsPath ring = Rounded(Rectangle.Inflate(inner, i, i), 6 + i);
                using var brush = new SolidBrush(Color.FromArgb(alpha, glow));
                g.FillPath(brush, ring);
            }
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
