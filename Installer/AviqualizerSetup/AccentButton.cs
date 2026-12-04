using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace AviqualizerSetup
{
    /// <summary>
    /// Primary button painted like the app's selected tab: the diagonal EmberGradient
    /// from App.xaml, a light border and dark label text.
    /// </summary>
    internal sealed class AccentButton : Button
    {
        // the fill is the app's EmberGradient (or the retro ladder) from InstTheme,
        // so the button follows the swatch the user picked in the installer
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

            // the 6 px margin lets the app's accent glow live inside the control, since a
            // WinForms paint is clipped to its own rectangle
            Rectangle inner = Rectangle.Inflate(bounds, -6, -6);

            if (Enabled)
            {
                using var halo = new SolidBrush(Color.FromArgb(14, InstTheme.Accent));
                for (int i = 5; i >= 1; i--)
                using (GraphicsPath ring = Rounded(Rectangle.Inflate(inner, i, i), 8 + i))
                    g.FillPath(halo, ring);
            }

            using (GraphicsPath path = Rounded(inner, 8))
            {
                using (LinearGradientBrush fill = InstTheme.Gradient(
                    inner, Scaled(InstTheme.PillBlend(), Enabled ? 1f : 0.55f)))
                    g.FillPath(fill, path);

                using Pen stroke = new Pen(Enabled
                    ? (_hot ? InstTheme.Text : InstTheme.AccentStrong)
                    : InstTheme.Line);
                g.DrawPath(stroke, path);
            }

            Color textColor = Enabled ? InstTheme.ButtonText : InstTheme.DisabledText;
            TextRenderer.DrawText(g, Text, Font, inner, textColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }

        /// <summary>The palette's gradient, dimmed while the button is disabled.</summary>
        private static ColorBlend Scaled(ColorBlend blend, float scale)
        {
            if (scale >= 0.999f) return blend;

            Color[] colors = new Color[blend.Colors.Length];
            for (int i = 0; i < colors.Length; i++)
            {
                colors[i] = Color.FromArgb(
                    (int)(blend.Colors[i].R * scale),
                    (int)(blend.Colors[i].G * scale),
                    (int)(blend.Colors[i].B * scale));
            }

            return new ColorBlend(colors.Length) { Colors = colors, Positions = blend.Positions };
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
