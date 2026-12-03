using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Aviqualizer.Controls;

namespace Aviqualizer
{
    /// <summary>
    /// The visualiser on its own, opened by right-clicking the Equalizer's spectrum: the lit
    /// pillars take the top half of the screen and hang mirrored, faded, in the bottom half.
    /// No stereo dots, no frequency labels and no unlit blocks — just the bars on the black.
    /// Esc, a right-click or a double-click puts it away again.
    /// </summary>
    public sealed class FullSpectrumWindow : Window
    {
        private readonly SpectrumView _view = new()
        {
            Mirror = true,
            HideUnlit = true,
            // the clip's reading: a left and a right ladder meeting at a black seam, each
            // pillar carrying the whole green/yellow/red ramp on its own height
            Stereo = true,
            FadedGradient = true,
            // the app's own block: its spectrum draws 24 pillars at 0.86 of a slot, with a
            // 7.2 px block and 4.5 px of air (a 5.9:1 brick, gap 0.63 of a block). The same
            // shape here, ten pillars a channel, about twenty rows tall.
            ColumnCount = 10,
            // the equaliser's own ten bands, mirrored about the middle: 16 kHz at both edges
            // and 63 Hz where the two channels meet
            HzScale = true,
            TileHeight = 14,
            TileGap = 9,
            BarShare = 0.86,
            // the whole wall sits smaller on the screen: a wider frame at the sides and black
            // above the tallest bar
            SidePad = 0.20,
            TopPad = 0.20,
            // the two channels run straight into each other with no seam
            CenterPad = 0,
            // the blank band between the foot of the bars and the start of the reflection;
            // the reflection runs the whole lower half, sinking into the black as it falls
            MirrorGap = SystemParameters.PrimaryScreenHeight * 0.025,
            MirrorRows = 0,
            // one block every ~120 ms: the cap falls slowly enough for the faded rows under it
            // to read as a trail, red at the cap down to green at the working top
            DropTicks = 3
        };

        public FullSpectrumWindow(bool retro)
        {
            _view.Retro = retro;

            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Topmost = true;
            Background = Brushes.Black;

            // a maximised window stops at the work area, so the monitor is covered by hand:
            // the bars belong on the whole screen, with the taskbar under the mirror
            WindowStartupLocation = WindowStartupLocation.Manual;
            Left = 0;
            Top = 0;
            Width = SystemParameters.PrimaryScreenWidth;
            Height = SystemParameters.PrimaryScreenHeight;

            Content = _view;

            PreviewKeyDown += (_, e) =>
            {
                if (e.Key != Key.Escape) return;
                Close();
                e.Handled = true;
            };

            // the gesture that opened it closes it, so no chrome is needed
            PreviewMouseRightButtonDown += (_, e) =>
            {
                Close();
                e.Handled = true;
            };

            PreviewMouseLeftButtonDown += (_, e) =>
            {
                if (e.ClickCount < 2) return;
                Close();
                e.Handled = true;
            };

            Loaded += (_, __) => Activate();
        }

        public void SetStereo(float[] left, float[] right) => _view.SetStereo(left, right);
    }
}
