using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace AviqualizerSetup
{
    /// <summary>
    /// Secondary button painted like the app's GhostButton — the same treatment as the Settings
    /// tab's "Check for updates": a black plate with 6 px corners and the matte black bezel rim,
    /// whose interior never changes; only the rim lights up under the pointer (the palette accent,
    /// or the frame's metal lip in Retro).
    /// </summary>
    internal sealed class GhostButton : Button
    {
        private bool _hot;

        public GhostButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Color.Black;
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            Font = new Font("Segoe UI", 9.5f);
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

            using (GraphicsPath path = Rounded(bounds, 6))
            {
                using (var fill = new SolidBrush(Color.Black))
                    g.FillPath(fill, path);

                using (LinearGradientBrush rim = InstTheme.Gradient(
                    bounds, InstTheme.BezelBlackBlend(), 90f))
                using (var stroke = new Pen(rim, 1f))
                    g.DrawPath(stroke, path);

                if (_hot)
                {
                    using var lit = new Pen(InstTheme.HoverRim, 1f);
                    g.DrawPath(lit, path);
                }
            }

            TextRenderer.DrawText(g, Text, Font, bounds,
                Enabled ? InstTheme.Text : InstTheme.DisabledText,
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
