using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace AviqualizerSetup
{
    /// <summary>
    /// The app's carbon background, composed once at the window's size and handed out to every
    /// control that paints its own face. The app lays this texture behind the whole window with
    /// its panels floating on top; the setup does the same, and each custom-painted control asks
    /// for the slice that sits under it instead of clearing to a flat black square.
    /// </summary>
    internal static class CarbonSurface
    {
        // the app lays this bitmap down at full strength, so the setup does too: the asset is
        // already near-black and any extra veil would flatten the weave out of it entirely
        private const int Veil = 0;

        private static Bitmap _sheet;
        private static Size _size;

        public static void Build(Size size)
        {
            if (size.Width <= 0 || size.Height <= 0) return;
            if (_sheet != null && _size == size) return;

            _sheet?.Dispose();
            _size = size;
            _sheet = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppArgb);

            using Graphics g = Graphics.FromImage(_sheet);
            g.Clear(InstTheme.Surface);

            using (Image source = Load())
            {
                if (source != null)
                {
                    // 1:1 and centred, the way the app's 1180 × 706 window crops the 1720 × 720
                    // bitmap: scaling it to the setup's size would fatten the weave
                    g.InterpolationMode = InterpolationMode.NearestNeighbor;
                    g.PixelOffsetMode = PixelOffsetMode.Half;

                    int width = Math.Max(size.Width, source.Width);
                    int height = Math.Max(size.Height, source.Height);

                    g.DrawImage(source, (size.Width - width) / 2, (size.Height - height) / 2, width, height);
                }
            }

            using (var veil = new SolidBrush(Color.FromArgb(Veil, 0, 0, 0)))
                g.FillRectangle(veil, 0, 0, size.Width, size.Height);
        }

        /// <summary>Paints the part of the texture that lies under <paramref name="control"/>.</summary>
        public static void PaintBehind(Graphics g, Control control)
        {
            Form form = control as Form ?? control.FindForm();

            if (_sheet == null || form == null)
            {
                g.Clear(control.BackColor);
                return;
            }

            PaintAt(g, form.PointToClient(control.PointToScreen(Point.Empty)));
        }

        /// <summary>Paints the texture from a window-relative origin.</summary>
        public static void PaintAt(Graphics g, Point origin)
        {
            if (_sheet == null) return;

            GraphicsState state = g.Save();
            g.TranslateTransform(-origin.X, -origin.Y);
            g.DrawImageUnscaled(_sheet, 0, 0);
            g.Restore(state);
        }

        private static Image Load()
        {
            try
            {
                using Stream resource = Assembly.GetExecutingAssembly()
                    .GetManifestResourceStream("assets.background.jpg");

                if (resource == null) return null;

                using Image loaded = Image.FromStream(resource);
                return new Bitmap(loaded);
            }
            catch
            {
                return null;
            }
        }
    }
}
