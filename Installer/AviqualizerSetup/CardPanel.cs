using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace AviqualizerSetup
{
    /// <summary>
    /// A rounded plate in the app's card style — 8 px corners, 1 px Stroke rim, and a 40 %
    /// smoke fill so the carbon weave reads through it the way ThemePanelSoft does in the app —
    /// used for the folder field and the log, which were square panels.
    /// </summary>
    internal sealed class CardPanel : Panel
    {
        public CardPanel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = InstTheme.Card;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            CarbonSurface.PaintBehind(g, this);

            Rectangle bounds = new Rectangle(0, 0, Width - 1, Height - 1);

            using GraphicsPath path = Rounded(bounds, 8);
            using (SolidBrush fill = new SolidBrush(Color.FromArgb(0x66, 0, 0, 0)))
                g.FillPath(fill, path);

            using Pen stroke = new Pen(InstTheme.Line);
            g.DrawPath(stroke, path);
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
