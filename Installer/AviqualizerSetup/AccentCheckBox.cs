using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace AviqualizerSetup
{
    /// <summary>Checkbox drawn in the app palette, so no blue native tick appears in setup.</summary>
    internal sealed class AccentCheckBox : CheckBox
    {
        private const int BoxSize = 16;
        private const int Gap = 8;

        private bool _hot;

        public AccentCheckBox()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Color.Black;
            ForeColor = Color.FromArgb(0xFF, 0xF1, 0xDE);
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

            using (GraphicsPath path = Rounded(box, 4))
            {
                if (Checked)
                {
                    using (LinearGradientBrush fill = InstTheme.Gradient(box, InstTheme.PillBlend()))
                    {
                        g.FillPath(fill, path);
                    }

                    using Pen tick = new Pen(InstTheme.ButtonText, 1.9f)
                    {
                        StartCap = LineCap.Round,
                        EndCap = LineCap.Round,
                        LineJoin = LineJoin.Round
                    };
                    g.DrawLines(tick, new[]
                    {
                        new PointF(box.X + 3.6f, box.Y + 8.2f),
                        new PointF(box.X + 6.9f, box.Y + 11.4f),
                        new PointF(box.X + 12.4f, box.Y + 4.6f)
                    });
                }
                else
                {
                    using (SolidBrush fill = new SolidBrush(InstTheme.Field))
                        g.FillPath(fill, path);

                    using Pen stroke = new Pen(_hot ? InstTheme.LineHot : InstTheme.Line);
                    g.DrawPath(stroke, path);
                }
            }

            int textLeft = BoxSize + Gap;
            TextRenderer.DrawText(g, Text, Font,
                new Rectangle(textLeft, 0, Width - textLeft, Height),
                Enabled ? ForeColor : InstTheme.DisabledText,
                TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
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
