using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace AviqualizerSetup
{
    /// <summary>
    /// One palette in the theme row. Setup used to draw a gradient pill here; the app's Settings
    /// page picks a theme by looking at its own glass mark, so the setup now shows that same mark
    /// in each palette. The active one is drawn at full strength and the rest sit back, exactly as
    /// the app dims them.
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
            // parks a white dotted focus rectangle around the mark after every click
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
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            CarbonSurface.PaintBehind(g, this);

            int size = Math.Max(8, Math.Min(ClientSize.Width, ClientSize.Height));

            // drawn at twice the size it is shown, so the glass rim and the segments stay crisp
            using Bitmap mark = AppMark.Draw(size * 2, Palette);

            // the app paints the chosen mark at 100 % and the others at 55 %; hover lifts one a
            // little so the row still answers the pointer
            float opacity = Active ? 1f : (_hot ? 0.78f : 0.55f);

            var attributes = new ImageAttributes();
            attributes.SetColorMatrix(new ColorMatrix { Matrix33 = opacity },
                ColorMatrixFlag.Default, ColorAdjustType.Bitmap);

            var destination = new Rectangle(0, 0, size, size);
            g.DrawImage(mark, destination, 0, 0, mark.Width, mark.Height,
                GraphicsUnit.Pixel, attributes);
            attributes.Dispose();
        }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            InstTheme.Set(Palette.Key);
        }
    }
}
