using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace AviqualizerSetup
{
    /// <summary>
    /// The app's SquareCheck, drawn here so setup carries no native blue tick: an 18 px box with
    /// 4 px corners, the matte black bezel rim while empty, and — when ticked — the "green pill"
    /// fill (Retro's flat green), its glow, and a PillInk tick. The rim lights up on hover.
    /// </summary>
    internal sealed class AccentCheckBox : CheckBox
    {
        private const int BoxSize = 18;
        private const int Gap = 10;
        private const int Radius = 4;

        private bool _hot;

        public AccentCheckBox()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Color.Black;
            ForeColor = InstTheme.Text;
            Font = new Font("Segoe UI", 9.5f);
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

            int top = (Height - BoxSize) / 2;
            Rectangle box = new Rectangle(0, top, BoxSize, BoxSize);

            if (Checked) PaintGlow(g, box);

            using (GraphicsPath path = Rounded(box, Radius))
            {
                if (Checked)
                {
                    if (InstTheme.IsRetro)
                    {
                        using var fill = new SolidBrush(InstTheme.RetroGreen);
                        g.FillPath(fill, path);
                    }
                    else
                    {
                        using LinearGradientBrush fill = InstTheme.Gradient(box, InstTheme.PillBlend());
                        g.FillPath(fill, path);
                    }
                }
                else
                {
                    using LinearGradientBrush rim = InstTheme.Gradient(
                        box, InstTheme.BezelBlackBlend(), 90f);
                    using var stroke = new Pen(rim, 1f);
                    g.DrawPath(stroke, path);
                }

                if (_hot)
                {
                    using var lit = new Pen(InstTheme.HoverRim, 1f);
                    g.DrawPath(lit, path);
                }
            }

            if (Checked)
            {
                // the app's tick geometry, scaled onto the 18 px box
                using var tick = new Pen(InstTheme.PillInk, 2f)
                {
                    StartCap = LineCap.Round,
                    EndCap = LineCap.Round,
                    LineJoin = LineJoin.Round
                };
                g.DrawLines(tick, new[]
                {
                    new PointF(box.X + 4.2f, box.Y + 9.6f),
                    new PointF(box.X + 7.5f, box.Y + 12.9f),
                    new PointF(box.X + 14.2f, box.Y + 6.0f)
                });
            }

            int textLeft = BoxSize + Gap;
            TextRenderer.DrawText(g, Text, Font,
                new Rectangle(textLeft, 0, Width - textLeft, Height),
                Enabled ? ForeColor : InstTheme.DisabledText,
                TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }

        /// <summary>Soft ring standing in for the app's 10 px green drop shadow.</summary>
        private static void PaintGlow(Graphics g, Rectangle box)
        {
            for (int i = 5; i >= 1; i--)
            {
                using GraphicsPath ring = Rounded(Rectangle.Inflate(box, i, i), Radius + i);
                using var brush = new SolidBrush(Color.FromArgb(55 - i * 8, InstTheme.CheckGlow));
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
