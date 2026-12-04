using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using Aviqualizer.Controls;

namespace Aviqualizer
{
    /// <summary>
    /// The visualiser on its own, opened by right-clicking the Equalizer's spectrum: the lit
    /// pillars take the top half of the screen and hang mirrored, faded, in the bottom half.
    /// No stereo dots, no frequency labels and no unlit blocks — just the bars on the black.
    /// The track bar sits on the black above the wall and the sung line is drawn under it,
    /// over the top of the reflection; both can be turned off in Settings.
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
            // the blank band between the foot of the bars and the start of the reflection is
            // set in the constructor, off the screen's own height
            MirrorRows = 0,
            // one block every ~120 ms: the cap falls slowly enough for the faded rows under it
            // to read as a trail, red at the cap down to green at the working top
            DropTicks = 3
        };

        // the track, centred along the top on the black band the bars leave empty: its sleeve
        // first, then the caption, the title and the artist, with the clock on the right
        private readonly Border _bar;
        private readonly Image _art = new() { Stretch = Stretch.UniformToFill };
        private readonly TextBlock _artGlyph = new()
        {
            Text = "\uE8D6",
            FontFamily = new FontFamily("Segoe MDL2 Assets"),
            FontSize = 18,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        private byte[] _artBytes;
        private readonly TextBlock _title = new();
        private readonly TextBlock _artist = new();

        // the lyric lines, under the spectrum, over the first rows of the reflection: the
        // whole sheet is laid out at one pitch and slid past a three-line window, so the sung
        // line always keeps the middle
        private readonly Grid _lyricsHost = new();
        private readonly Grid _lyricsRows = new();
        private readonly TextBlock[] _rows = new TextBlock[RowCount];
        private readonly SolidColorBrush[] _rowInk = new SolidColorBrush[RowCount];
        private readonly TranslateTransform _lyricsShift = new();
        private IReadOnlyList<string> _lyricSheet;
        private int _lyricShown = int.MinValue;
        private int _glide;

        /// <summary>The height of one lyric row: the scroll moves in whole steps of this.</summary>
        private const double LyricPitch = 48;

        /// <summary>How long a line takes to glide up to its next place.</summary>
        /// <summary>The wall's scroll time: the window leads this push so the line lands on time.</summary>
        public const int LyricGlideMs = 380;

        /// <summary>Three rows are on show; the fourth waits under the window to slide in.</summary>
        private const int RowCount = 4;

        /// <summary>How long the line just sung takes to dissolve away above the current one.</summary>
        public const int LyricFadeMs = 2400;

        /// <summary>How long the first line of a sheet takes to come up out of the black.</summary>
        public const int LyricFadeInMs = 700;

        public FullSpectrumWindow(bool retro, bool nowPlaying, bool lyrics)
        {
            _view.Retro = retro;

            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Topmost = true;
            Background = Brushes.Black;

            // a maximised window stops at the work area, so the monitor is covered by hand:
            // the bars belong on the whole screen, with the taskbar under the mirror. The
            // screen is the one the app window sits on, not the primary one, so the wall opens
            // where you asked for it on a two-monitor desk.
            WindowStartupLocation = WindowStartupLocation.Manual;
            Rect screen = AppScreen();
            Left = screen.Left;
            Top = screen.Top;
            Width = screen.Width;
            Height = screen.Height;

            double width = Width;
            double height = Height;

            // the blank band between the foot of the bars and the start of the reflection;
            // the reflection runs the whole lower half, sinking into the black as it falls
            _view.MirrorGap = height * 0.025;

            // the wall hangs below the middle of the screen, so the bars have room to breathe
            // under the track bar; the reflection may reach into the lyric lines
            _view.VerticalShift = height * 0.185;

            // ---- track bar ----
            var caption = new TextBlock
            {
                Text = "Now playing",
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 14, 0)
            };
            caption.SetResourceReference(TextBlock.ForegroundProperty, "ThemeAccentStrong");
            caption.SetResourceReference(TextBlock.FontFamilyProperty, "UiFont");

            _title.FontSize = 15;
            _title.FontWeight = FontWeights.SemiBold;
            _title.MaxWidth = width * 0.38;
            _title.VerticalAlignment = VerticalAlignment.Center;
            _title.TextTrimming = TextTrimming.CharacterEllipsis;
            _title.SetResourceReference(TextBlock.ForegroundProperty, "ThemeTextBright");
            _title.SetResourceReference(TextBlock.FontFamilyProperty, "UiFont");

            _artist.FontSize = 13;
            _artist.VerticalAlignment = VerticalAlignment.Center;
            _artist.Margin = new Thickness(14, 0, 0, 0);
            _artist.MaxWidth = width * 0.24;
            _artist.TextTrimming = TextTrimming.CharacterEllipsis;
            _artist.SetResourceReference(TextBlock.ForegroundProperty, "ThemeTextSoft");
            _artist.SetResourceReference(TextBlock.FontFamilyProperty, "UiFont");

            // the sleeve, rounded to the same 6 px the app's own bar uses, a touch larger here
            // because the wall has room for it
            _artGlyph.SetResourceReference(TextBlock.ForegroundProperty, "ThemeTextSoft");
            var artTile = new Border
            {
                Width = 48,
                Height = 48,
                CornerRadius = new CornerRadius(8),
                Margin = new Thickness(0, 0, 16, 0),
                VerticalAlignment = VerticalAlignment.Center,
                ClipToBounds = true
            };
            artTile.SetResourceReference(Border.BackgroundProperty, "ThemeHover");
            var artLayer = new Grid();
            artLayer.Children.Add(_artGlyph);
            artLayer.Children.Add(_art);
            artTile.Child = artLayer;

            var barRow = new Grid();
            barRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            barRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var words = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            words.Children.Add(caption);
            words.Children.Add(_title);
            words.Children.Add(_artist);
            Grid.SetColumn(artTile, 0);
            Grid.SetColumn(words, 1);
            barRow.Children.Add(artTile);
            barRow.Children.Add(words);

            // no card around it: the sleeve and the words sit straight on the black, centred
            // over the middle of the screen, with no clock beside them
            _bar = new Border
            {
                Margin = new Thickness(0, height * 0.035, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Top,
                Background = Brushes.Transparent,
                Child = barRow
            };

            // ---- lyrics ----
            // four rows at one pitch inside a window three rows tall: the sung line always
            // keeps the middle row, and the rows ride up a pitch per line so the words scroll
            // rather than being swapped out
            _lyricsHost.Height = LyricPitch * 3;
            _lyricsHost.ClipToBounds = true;
            _lyricsHost.HorizontalAlignment = HorizontalAlignment.Center;
            _lyricsHost.VerticalAlignment = VerticalAlignment.Bottom;
            _lyricsHost.Margin = new Thickness(0, 0, 0, height * 0.055);

            _lyricsRows.Height = LyricPitch * RowCount;
            _lyricsRows.VerticalAlignment = VerticalAlignment.Top;
            _lyricsRows.HorizontalAlignment = HorizontalAlignment.Center;
            _lyricsRows.RenderTransform = _lyricsShift;

            for (int i = 0; i < RowCount; i++)
            {
                _lyricsRows.RowDefinitions.Add(new RowDefinition { Height = new GridLength(LyricPitch) });

                var ink = new SolidColorBrush();
                var row = new TextBlock
                {
                    Text = string.Empty,
                    FontSize = 26,
                    Opacity = 0,
                    Foreground = ink,
                    TextAlignment = TextAlignment.Center,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    VerticalAlignment = VerticalAlignment.Center,
                    MaxWidth = width * 0.80
                };
                row.SetResourceReference(TextBlock.FontFamilyProperty, "UiFont");

                Grid.SetRow(row, i);
                _lyricsRows.Children.Add(row);
                _rows[i] = row;
                _rowInk[i] = ink;
            }

            _lyricsHost.Children.Add(_lyricsRows);

            var root = new Grid();
            root.Children.Add(_view);
            root.Children.Add(_bar);
            root.Children.Add(_lyricsHost);
            Content = root;

            NowPlayingVisible = nowPlaying;
            LyricsVisible = lyrics;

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

            SourceInitialized += (_, __) => FitToScreen();
            Loaded += (_, __) => Activate();

            // a screen that changes scale under the open wall is fitted again, so it is still
            // drawn at its own dpi rather than the one it had when it opened
            DpiChanged += (_, __) => FitToScreen();
        }

        /// <summary>
        /// The monitor the app window is on, in the layout units the wall draws in: the wall
        /// covers the screen you opened it from rather than always the primary one, at that
        /// screen's own scale.
        /// </summary>
        private static Rect AppScreen()
        {
            if (TargetMonitor(out MonitorInfo info, out IntPtr monitor))
            {
                double scale = MonitorScale(monitor);
                return new Rect(
                    info.Monitor.Left / scale,
                    info.Monitor.Top / scale,
                    (info.Monitor.Right - info.Monitor.Left) / scale,
                    (info.Monitor.Bottom - info.Monitor.Top) / scale);
            }

            return new Rect(0, 0, SystemParameters.PrimaryScreenWidth, SystemParameters.PrimaryScreenHeight);
        }

        /// <summary>The monitor the app window is on, in device pixels.</summary>
        private static bool TargetMonitor(out MonitorInfo info, out IntPtr monitor)
        {
            info = default;
            monitor = IntPtr.Zero;

            var app = Application.Current?.MainWindow;
            if (app == null) return false;

            IntPtr handle = new WindowInteropHelper(app).Handle;
            if (handle == IntPtr.Zero) return false;

            monitor = MonitorFromWindow(handle, MonitorDefaultToNearest);
            info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
            return GetMonitorInfo(monitor, ref info);
        }

        /// <summary>The monitor's own scale: 1.0 at 96 dpi, 1.5 at 150 %.</summary>
        private static double MonitorScale(IntPtr monitor)
        {
            if (monitor != IntPtr.Zero
                && GetDpiForMonitor(monitor, MdtEffectiveDpi, out uint x, out _) == 0 && x > 0)
                return x / 96.0;

            uint system = GetDpiForSystem();
            return system > 0 ? system / 96.0 : 1.0;
        }

        /// <summary>
        /// Puts the window over the app's monitor in device pixels once it has a handle, then
        /// stores the size back in the units the window is drawing in, so the two agree to the
        /// pixel whatever the monitor's scaling. Sizing by property alone would be a guess:
        /// the units a window is measured in follow the screen it ends up on.
        /// </summary>
        private void FitToScreen()
        {
            IntPtr handle = new WindowInteropHelper(this).Handle;
            if (handle == IntPtr.Zero || !TargetMonitor(out MonitorInfo info, out _)) return;

            int w = info.Monitor.Right - info.Monitor.Left;
            int h = info.Monitor.Bottom - info.Monitor.Top;
            if (w <= 0 || h <= 0) return;

            SetWindowPos(handle, IntPtr.Zero, info.Monitor.Left, info.Monitor.Top, w, h,
                SwpNoZOrder | SwpNoActivate);

            if (PresentationSource.FromVisual(this) is HwndSource source)
            {
                Matrix toDevice = source.CompositionTarget.TransformToDevice;
                if (toDevice.M11 > 0 && toDevice.M22 > 0)
                {
                    Width = w / toDevice.M11;
                    Height = h / toDevice.M22;
                }
            }
        }

        private const uint MonitorDefaultToNearest = 2;
        private const uint SwpNoZOrder = 0x0004;
        private const uint SwpNoActivate = 0x0010;
        private const int MdtEffectiveDpi = 0;

        [DllImport("shcore.dll")]
        private static extern int GetDpiForMonitor(IntPtr monitor, int type, out uint dpiX, out uint dpiY);

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromWindow(IntPtr handle, uint flags);

        [DllImport("user32.dll")]
        private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);

        [DllImport("user32.dll")]
        private static extern uint GetDpiForSystem();

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr handle, IntPtr after, int x, int y, int width, int height, uint flags);

        [StructLayout(LayoutKind.Sequential)]
        private struct MonitorInfo
        {
            public int Size;
            public NativeRect Monitor;
            public NativeRect Work;
            public uint Flags;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct NativeRect
        {
            public int Left, Top, Right, Bottom;
        }

        /// <summary>The track bar along the top; the Settings switch drives this.</summary>
        public bool NowPlayingVisible
        {
            get => _bar.Visibility == Visibility.Visible;
            set
            {
                _bar.Visibility = value ? Visibility.Visible : Visibility.Collapsed;

                // the bar needs the black band above the wall; without it the bars grow into it
                _view.TopPad = value ? 0.20 : 0.06;
            }
        }

        /// <summary>The lyric lines under the wall; a switch of their own.</summary>
        public bool LyricsVisible
        {
            get => _lyricsHost.Visibility == Visibility.Visible;
            set => _lyricsHost.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
        }

        public void SetTrack(string title, string artist)
        {
            _title.Text = string.IsNullOrWhiteSpace(title) ? "Nothing playing" : title;
            _artist.Text = artist ?? string.Empty;
        }

        /// <summary>The sleeve, decoded once per track; null puts the resting glyph back.</summary>
        public void SetArt(byte[] bytes)
        {
            if (bytes == null)
            {
                _artBytes = null;
                _art.Source = null;
                _artGlyph.Visibility = Visibility.Visible;
                return;
            }

            if (_artBytes != null && _artBytes.Length == bytes.Length
                && _artBytes.AsSpan().SequenceEqual(bytes)) return;

            _artBytes = bytes;
            try
            {
                var image = new BitmapImage();
                image.BeginInit();
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.StreamSource = new MemoryStream(bytes);
                image.EndInit();
                image.Freeze();
                _art.Source = image;
            }
            catch
            {
                _art.Source = null;
            }

            _artGlyph.Visibility = _art.Source == null ? Visibility.Visible : Visibility.Collapsed;
        }

        /// <summary>
        /// The sung line in the middle, the line before it above and the line after it below;
        /// the rows ride up one pitch per line, so the words scroll rather than being swapped
        /// out. A track with nothing to sing (instrumental, no synced lyrics, still looking)
        /// shows no text at all: the wall is left clean rather than carrying a message about
        /// the absence of words.
        /// </summary>
        public void SetLyrics(IReadOnlyList<string> lines, int index, TimeSpan untilNext)
        {
            if (lines == null || lines.Count == 0)
            {
                if (_lyricSheet == null) return;
                _lyricSheet = null;
                _lyricShown = int.MinValue;
                _glide++;
                _lyricsShift.BeginAnimation(TranslateTransform.YProperty, null);
                _lyricsShift.Y = 0;
                for (int i = 0; i < RowCount; i++) Blank(_rows[i]);
                return;
            }

            int now = Math.Max(0, Math.Min(index, lines.Count - 1));

            // a new sheet, the first line, or a seek: the three lines go straight in place
            if (!ReferenceEquals(lines, _lyricSheet) || _lyricShown == int.MinValue
                || now < _lyricShown || now > _lyricShown + 1)
            {
                // a sheet arriving on a blank wall comes up out of the black rather than being
                // switched on, so a track starting or the wall opening never pops
                bool arriving = !ReferenceEquals(lines, _lyricSheet) || _lyricShown == int.MinValue;

                _lyricSheet = lines;
                _lyricShown = now;
                _glide++;
                Fill(lines, now, arriving, untilNext);
                return;
            }

            if (now == _lyricShown) return;

            Glide(lines, now, untilNext);
        }

        private static string TextAt(IReadOnlyList<string> lines, int i)
            => i >= 0 && i < lines.Count ? lines[i] : string.Empty;

        private Color Ink(string key) => (TryFindResource(key) as SolidColorBrush)?.Color ?? Colors.White;

        /// <summary>The three lines around the sung one, without animation: the resting picture.</summary>
        private void Fill(IReadOnlyList<string> lines, int now, bool arriving, TimeSpan untilNext)
        {
            _lyricsShift.BeginAnimation(TranslateTransform.YProperty, null);
            _lyricsShift.Y = 0;

            if (arriving)
            {
                // nothing has been sung on this sheet yet, so the row above stays empty
                Blank(_rows[0]);
            }
            else
            {
                Put(_rows[0], _rowInk[0], TextAt(lines, now - 1), 26, 0.42, false);
                Dissolve(_rows[0], untilNext);
            }

            Put(_rows[1], _rowInk[1], TextAt(lines, now), 34, 1.0, true);
            Put(_rows[2], _rowInk[2], TextAt(lines, now + 1), 26, 0.55, false);
            Blank(_rows[3]);

            if (arriving) Rise();
        }

        /// <summary>
        /// The first line of a sheet comes up out of the black over a moment, so the words are
        /// already there as the singing starts instead of appearing in one frame.
        /// </summary>
        private void Rise()
        {
            var span = TimeSpan.FromMilliseconds(LyricFadeInMs);
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };

            _rows[1].BeginAnimation(UIElement.OpacityProperty,
                new DoubleAnimation(0, 1.0, span) { EasingFunction = ease });
            _rows[2].BeginAnimation(UIElement.OpacityProperty,
                new DoubleAnimation(0, 0.55, span) { EasingFunction = ease });
        }

        /// <summary>
        /// One line on: the rows travel up a pitch while the incoming line fades in under the
        /// window, so the picture at the end of the move is the new resting picture exactly.
        /// </summary>
        private void Glide(IReadOnlyList<string> lines, int now, TimeSpan untilNext)
        {
            int token = ++_glide;
            var span = TimeSpan.FromMilliseconds(LyricGlideMs);
            var ease = new CubicEase { EasingMode = EasingMode.EaseInOut };

            // the line after the new one slides in under the window
            _rows[3].Text = TextAt(lines, now + 1);

            Ease(_rows[0], _rowInk[0], 26, 0.00, false, span, ease);   // the previous line lifts away
            Ease(_rows[1], _rowInk[1], 26, 0.42, false, span, ease);   // the sung line becomes the previous
            Ease(_rows[2], _rowInk[2], 34, 1.00, true, span, ease);    // the next line becomes the sung one
            Ease(_rows[3], _rowInk[3], 26, 0.55, false, span, ease);   // the newcomer takes its place

            // the new line is taken as shown at once: the tick that follows asks for the same
            // line again, and restarting the move on every tick kept it from ever finishing
            _lyricShown = now;

            var move = new DoubleAnimation(-LyricPitch, span) { EasingFunction = ease };
            move.Completed += (_, __) =>
            {
                if (token != _glide) return;

                Fill(lines, now, false, untilNext);
            };

            _lyricsShift.BeginAnimation(TranslateTransform.YProperty, move);
        }

        /// <summary>
        /// The line just sung does not stay on the wall: it dims away, so the eye is left with the
        /// line being sung and the one coming next. How long that takes follows the song — a quick
        /// verse clears its lines off the wall quickly, so a lit line is never left behind by the
        /// singing — while a slow one lets the line linger.
        /// </summary>
        private static void Dissolve(TextBlock row, TimeSpan untilNext)
        {
            int span = LyricFadeMs;
            if (untilNext > TimeSpan.Zero)
                span = (int)Math.Min(span, Math.Max(300.0, untilNext.TotalMilliseconds - LyricGlideMs));

            row.BeginAnimation(UIElement.OpacityProperty,
                new DoubleAnimation(0, TimeSpan.FromMilliseconds(span))
                {
                    EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn }
                });
        }

        private void Put(TextBlock row, SolidColorBrush ink, string text, double size, double opacity, bool accent)
        {
            row.BeginAnimation(TextBlock.FontSizeProperty, null);
            row.BeginAnimation(UIElement.OpacityProperty, null);
            ink.BeginAnimation(SolidColorBrush.ColorProperty, null);

            row.Text = text;
            row.FontSize = size;
            row.Opacity = opacity;
            row.FontWeight = accent ? FontWeights.SemiBold : FontWeights.Normal;
            ink.Color = Ink(accent ? "ThemeAccentStrong" : "ThemeTextSoft");
        }

        private void Ease(TextBlock row, SolidColorBrush ink, double size, double opacity,
            bool accent, TimeSpan span, IEasingFunction ease)
        {
            row.BeginAnimation(TextBlock.FontSizeProperty, new DoubleAnimation(size, span) { EasingFunction = ease });
            row.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(opacity, span) { EasingFunction = ease });
            ink.BeginAnimation(SolidColorBrush.ColorProperty,
                new ColorAnimation(Ink(accent ? "ThemeAccentStrong" : "ThemeTextSoft"), span) { EasingFunction = ease });
            row.FontWeight = accent ? FontWeights.SemiBold : FontWeights.Normal;
        }

        private static void Blank(TextBlock row)
        {
            row.BeginAnimation(TextBlock.FontSizeProperty, null);
            row.BeginAnimation(UIElement.OpacityProperty, null);
            row.Text = string.Empty;
            row.FontSize = 26;
            row.Opacity = 0;
        }

        public void SetStereo(float[] left, float[] right) => _view.SetStereo(left, right);
    }
}
