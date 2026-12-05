using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shell;
using System.Windows.Threading;
using Microsoft.Win32;
using Aviqualizer.Audio;

namespace Aviqualizer
{
    public partial class MainWindow : Window
    {
        private sealed class DeviceItem
        {
            public string Id { get; set; }
            public string Name { get; set; }
            public override string ToString() => Name;
        }

        // taken from the resources so the status line follows the theme
        private static Brush AccentText => (Brush)Application.Current.Resources["ThemeAccentStrong"];

        private static Brush MutedText => (Brush)Application.Current.Resources["ThemeTextSoft"];

        private readonly Settings _settings = Settings.Load();
        private readonly List<(Palette Palette, Button Button, Image Mark)> _themeSwatches = new();

        private readonly AudioEngine _engine = new();
        private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(40) };
        private readonly List<Preset> _presets = new();
        private readonly DispatcherTimer _customSave = new() { Interval = TimeSpan.FromMilliseconds(600) };
        // debounce for the window's position: a drag fires LocationChanged on every frame
        private readonly DispatcherTimer _spotTimer = new() { Interval = TimeSpan.FromMilliseconds(300) };

        // footer track info: the system media session, polled a few times a second
        private readonly PlayerWatcher _player = new();
        private readonly DispatcherTimer _nowTimer = new() { Interval = TimeSpan.FromSeconds(2) };
        private bool _readingTrack;
        private byte[] _artBytes;

        // lyrics: LRCLIB timings for the current track, folded out of the now playing bar
        private bool _lyricsOpen;
        private bool _lyricsWanted;        // the panel has been opened once this session

        // The sung line is picked from the track's own clock a few times a second, which is
        // all the timing needs. A CompositionTarget.Rendering hook would keep the UI thread's
        // frame loop turning every frame the panel was open, and the spectrum — driven by a
        // plain 40 ms timer — came out jerky behind it.
        private readonly DispatcherTimer _lyricTimer = new() { Interval = TimeSpan.FromMilliseconds(90) };
        private int _lyricsAnimation;
        private string _lyricsKey = string.Empty;
        private string _lyricsNote;          // what the sheet said instead of lines, if anything
        private LyricSheet _sheet;
        private readonly List<TextBlock> _lyricLines = new();
        // the wall's copy of the words: one list per sheet, handed over as it is every tick
        private List<string> _lyricTexts = new();
        private int _lyricIndex = -99;

        // the first line of a fresh sheet fades up rather than arriving in one frame
        private bool _lyricFirstLine;

        // the slim bar is showing the line being sung instead of the track
        private bool _compactLyric;
        private readonly List<TextBlock> _compactLyricLines = new();
        private List<string> _compactLyricSheet;   // the sheet the row was laid out from
        private int _compactLyricSung = -99;       // the line the row is holding in the middle
        private bool _compactLyricHeld;            // the row is held still because the music is
        private const double CompactLyricGap = 14;

        /// <summary>The size every line of the row is set at, sung or not.</summary>
        private const double CompactLyricFont = 13;

        /// <summary>How many pixels the words take to fade out at the right end of the bar.</summary>
        private const double CompactLyricFade = 30;

        /// <summary>How long the highlight takes to cross-fade from one line to the next.</summary>
        private const double CompactLyricGlowMs = 220;

        /// <summary>
        /// How much a line that is not being sung is held back: not at all. Only the two ends of
        /// the bar fade, so every line along the middle of it is read at full strength, and the
        /// line being sung is marked by the amber accent rather than by dimming the others.
        /// </summary>
        private const double CompactLyricDim = 1;

        /// <summary>The spectrum's longest length, at the bar's full width.</summary>
        private const double CompactSpectrum = 560;

        /// <summary>The shortest length the spectrum is pulled down to before the words give way.</summary>
        private const double CompactMeterMin = 220;

        /// <summary>
        /// The room the words are given before the spectrum takes its length: enough for the line
        /// being sung to be read whole with a fade of its own width left at either end of the bar.
        /// </summary>
        private const double CompactWordsMin = 430;

        /// <summary>The bar's margins, the logo, the volume and the transport, in pixels.</summary>
        private const double CompactChrome = 255;

        /// <summary>The pace the words fall back to when the sheet has no next line to wait for.</summary>
        private const double CompactLyricSpeed = 700;

        // a resize drag fires far more size changes than the settings file wants
        private readonly DispatcherTimer _compactSave = new() { Interval = TimeSpan.FromMilliseconds(400) };
        private double _lyricsViewport = -1;
        private string _trackTitle = string.Empty;
        private string _trackArtist = string.Empty;

        // the position/time line is drawn from the local clock ten times a second, so the seconds
        // turn over as they happen rather than up to a second late
        private readonly DispatcherTimer _clockTimer = new() { Interval = TimeSpan.FromMilliseconds(100) };

        // the playhead alone, asked four times a second: a browser reports it about once a
        // second, so this is what keeps the clock and the lyrics level with the music
        private readonly DispatcherTimer _timelineTimer = new() { Interval = TimeSpan.FromMilliseconds(250) };
        private bool _readingTimeline;

        // the window scale is redrawn at most once a frame while the slider is dragged: the
        // slider raises a change for every pixel of the mouse, and a resize on each of those
        // is what made the drag stutter
        private readonly DispatcherTimer _scaleApply = new() { Interval = TimeSpan.FromMilliseconds(16) };
        // a player can keep reporting the old state for a while after a click; hold our intent
        private DateTime _playIntentUntil;
        private bool _playIntent;

        private TimeSpan _trackStart;
        private TimeSpan _trackDuration;
        private readonly Stopwatch _trackWatch = new();
        private bool _trackPlaying;
        private string _trackKey = string.Empty;

        // the raw playhead as the player last reported it, and whether we have one yet:
        // a repeated value carries no information and must not move the clock
        private TimeSpan _lastRawPosition;
        private bool _hasRawPosition;

        // one-off messages (routing changed, cable missing …) that should not stick
        private DateTime _statusUntil;
        private bool _statusSticky;

        // what the bottom line is carrying: a confirmation outranks a hover hint
        private string _statusText;
        private string _hoverHint;

        private const string CustomPresetName = "Custom";

        // the "Custom" row that always mirrors what is dialled in
        private Preset _customPreset;

        // clarity, ambience, surround, dynamic boost, bass boost
        private readonly double[] _tone = { 3, 3, 3, 2, 4 };

        private bool _suppress;
        private int _statusTicks;

        // true while the window is still being built and while the scale slider is being brought
        // in line with the saved setting: a value moved in code must not be written back
        private bool _syncingScale = true;

        // the 100 % mark is a magnet rather than a release snap: a hand on the thumb is followed,
        // but while it is still within a point of the mark the thumb stays on it. Pushing past
        // that point is how 99 or 101 is picked, so those neighbours are ordinary percents
        private bool _scaleHeld;
        private bool _scaleDragging;

        // virtual-cable routing: the device Windows gets back when routing stops
        private bool _routing;
        // the cable was in the path when the power switch went off, so it goes back on power up
        private bool _routingBeforePowerOff;
        private string _physicalDefaultId;

        // set while the routing switch is being moved by the app rather than by the user
        private bool _updatingRoute;
        private string _lastDefaultId;
        private string _pendingTargetId;

        // the visualiser can take over the lower half of the Equalizer page
        private bool _spectrumExpanded;
        private int _spectrumAnimation;
        // …and the whole screen, in its own window, from a right-click
        private FullSpectrumWindow _fullSpectrum;
        // the lyrics panel was out when the visualiser grew: put it back when it shrinks
        private bool _lyricsBeforeSpectrum;
        // lyrics were asked for while the visualiser was full: shrink it, then open the panel
        private bool _lyricsAfterSpectrum;
        // the visualiser was full when the lyrics came out: give it the page back once they go
        private bool _spectrumAfterLyrics;

        // the Effects card's help sheet, slid in over the sliders from its left edge
        private bool _effectsHelpOpen;

        // closing hides to the notification area so the equaliser keeps running
        private TrayIcon _tray;
        private bool _exiting;
        private bool _started;

        // collapsed bar: wordmark, spectrum, presets, expand, close
        private bool _compact;

        // the app is coming back straight into the bar, so it belongs on the screen it was left on
        private bool _reopeningCompact;
        private Rect _expandedBounds;
        private bool _expandedTopmost;
        private const double CompactHeight = 23;
        private IntPtr _hwnd;

        /// <summary>
        /// No floating balloons anywhere in the app. Every ToolTip is only the carrier for its
        /// text now, and MainWindow_PreviewMouseMove puts that text on the bottom line instead.
        /// Registered as a class handler because ToolTipService.IsEnabled does not inherit from
        /// the window, so the opening event is the one place that can be stopped for every
        /// element at once.
        /// </summary>
        static MainWindow()
        {
            EventManager.RegisterClassHandler(typeof(FrameworkElement), ToolTipService.ToolTipOpeningEvent,
                new ToolTipEventHandler((_, e) => e.Handled = true));
        }

        public MainWindow()
        {
            InitializeComponent();

            foreach (Preset preset in Preset.All)
                _presets.Add(preset);

            foreach (Preset preset in PresetStore.Load())
            {
                preset.IsUser = true;
                _presets.Add(preset);
            }

            _customPreset = _presets.FirstOrDefault(p => p.IsUser &&
                p.Name.Equals(CustomPresetName, StringComparison.OrdinalIgnoreCase));

            _customSave.Tick += (_, __) =>
            {
                _customSave.Stop();
                SaveUserPresets();
            };

            // the window's spot is written as the drag settles, not on shutdown: a forced close
            // (task manager, a crash) has no shutdown to write it, and the spot has to survive
            _spotTimer.Tick += (_, __) =>
            {
                _spotTimer.Stop();
                RememberWindowSpot();
            };
            LocationChanged += (_, __) =>
            {
                if (_compact) return;
                _spotTimer.Stop();
                _spotTimer.Start();
            };

            // the window's own scale first: its spot is restored against the size that gives it
            SyncScaleSlider();
            ApplyUiScale();

            RestoreWindowSpot();

            _suppress = true;
            RebuildPresetLists();
            LevelingSlider.Value = 0;
            MasterGainSlider.Value = 0;
            FilterQSlider.Value = 1;
            BalanceSlider.Value = 0;
            StartWithWindowsCheck.IsChecked = StartsWithWindows();
            MetalFrameCheck.IsChecked = _settings.MetalFrame;
            FullScreenNowPlayingCheck.IsChecked = _settings.FullScreenNowPlaying;
            FullScreenLyricsCheck.IsChecked = _settings.FullScreenLyrics;
            _suppress = false;
            ApplyFrame();

            // the bar's slider follows the Windows volume, not master gain
            SyncCompactVolume(_engine.GetVolume() * 100.0);
            _syncingVolume = false;   // set true above the constructor, see the field

            UpdateVolumeColour();

            Spectrum.Retro = Theme.IsRetro;

            // Dim Lights reads as a brightness: 10 is the window as drawn, 0 the deepest dim,
            // so it opens at the top and only ever pulls the colours down
            DimSlider.SetValueSilent(DimSlider.MaxValue);
            Theme.DimChanged += (_, __) => ApplyDimLights();
            Theme.Changed += (_, __) => ApplyDimLights();
            ApplyDimLights();

            PowerToggle.IsOn = _settings.Enabled;
            UpdatePowerTip();

            _timer.Tick += OnTick;
            _nowTimer.Tick += async (_, __) => await RefreshNowPlaying();
            _clockTimer.Tick += (_, __) => UpdateTime();
            _scaleApply.Tick += (_, __) => FlushScale();
            _timelineTimer.Tick += async (_, __) => await RefreshTimeline();
            _lyricTimer.Tick += (_, __) => Lyrics_Tick();

            // the bar comes back showing whichever of the track and the line being sung was up
            _compactLyric = _settings.CompactLyric;
            SetCompactLyricShown(_compactLyric);

            // pulling the bar wider by its sides is only remembered once the hand stops
            _compactSave.Tick += (_, __) =>
            {
                _compactSave.Stop();
                RememberCompactSpot();
            };

            SizeChanged += CompactBar_SizeChanged;

            // the mark's magnet is felt under a hand on the thumb, so the drag is bracketed: the
            // hand takes the thumb off the mark by pushing, and letting go writes what it settled on
            ScaleSlider.PreviewMouseLeftButtonDown += (_, __) =>
            {
                _scaleDragging = true;
                _scaleHeld = false;
            };
            ScaleSlider.PreviewMouseLeftButtonUp += (_, __) =>
            {
                _scaleDragging = false;
                ReleaseScale();
            };
            ScaleSlider.LostMouseCapture += (_, __) => _scaleDragging = false;

            PreviewKeyDown += MainWindow_PreviewKeyDown;
            Loaded += OnLoaded;

            // the tooltips stay where they are - they are the source of the hint text - but the
            // balloon itself never opens (see the static constructor)
            PreviewMouseMove += MainWindow_PreviewMouseMove;
            MouseLeave += (_, __) => HideHint();
            // a click anywhere but the routing help sheet puts the settings back the way they were
            PreviewMouseDown += MainWindow_PreviewMouseDown;

            Closing += OnClosing;
            Closed += (_, __) =>
            {
                if (_customSave.IsEnabled)
                {
                    _customSave.Stop();
                    SaveUserPresets();
                }

                _lyricTimer.Stop();
                _timelineTimer.Stop();
                _scaleApply.Stop();

                _tray?.Dispose();
                RestoreDefaultDevice();
                _engine.Dispose();
            };

            BuildThemeSwatches();

            Theme.Changed += (_, __) =>
            {
                ApplyThemeIcon();
                // the ladder colours belong to the Retro palette now, not to a separate toggle
                Spectrum.Retro = Theme.IsRetro;
                UpdateVolumeColour();
            };
            ApplyThemeIcon();

            VersionRun.Text = "Version " + (typeof(MainWindow).Assembly.GetName().Version?.ToString(3) ?? "1.0.0")
                + " ten-band octave equaliser.";

            _statusFade.Tick += StatusFade_Tick;
            ApplyPreset(_presets[0]);
        }

        /// <summary>
        /// Five colour families plus the current orange, each shown as the app's own glass mark in
        /// that palette — the same housing the header wears, so a theme is picked by looking at the
        /// mark it will paint rather than at a colour chip.
        /// </summary>
        private void BuildThemeSwatches()
        {
            ThemeRow.Children.Clear();
            _themeSwatches.Clear();

            foreach (Palette palette in Theme.Palettes)
            {
                var mark = new Image
                {
                    Width = 34,
                    Height = 34,
                    Stretch = Stretch.Uniform,
                    Source = GlassTile(palette)
                };
                RenderOptions.SetBitmapScalingMode(mark, BitmapScalingMode.HighQuality);

                var button = new Button
                {
                    Style = (Style)FindResource("ThemeSwatchButton"),
                    Content = mark,
                    Margin = new Thickness(0, 0, 12, 0),
                    Padding = new Thickness(0),
                    ToolTip = palette.Name
                };

                Palette chosen = palette;
                button.Click += (_, __) => ChooseTheme(chosen);

                ThemeRow.Children.Add(button);
                _themeSwatches.Add((palette, button, mark));
            }

            UpdateThemeSelection();
        }

        // the size the window is designed at; the scale setting divides it
        private const double DesignWidth = 1180;
        private const double DesignHeight = 706;

        // the slider's ends: 85 % is the smallest scale whose 11.5 px labels still read (50 and
        // 75 were tried and are too small), and 150 % fills a 4K screen's usable height without
        // asking for anything outside the desktop
        private const int MinUiScale = 85;
        private const int MaxUiScale = 150;

        /// <summary>
        /// Draws the main window at the chosen scale: the whole window is laid out smaller and the
        /// window is sized to match, so every page keeps its proportions and nothing is cut off. The
        /// slim bar is a layer of its own and is never scaled - it is a 23 px strip already, and its
        /// length is the user's to pull.
        /// </summary>
        private void ApplyUiScale()
        {
            int percent = Math.Clamp(_settings.UiScale, MinUiScale, MaxUiScale);
            double scale = percent / 100.0;

            if (ScaleValueText != null) ScaleValueText.Text = percent + " %";

            ApplyCornerScale(scale);

            FullLayout.LayoutTransform = Math.Abs(scale - 1) < 0.001
                ? Transform.Identity
                : new ScaleTransform(scale, scale);

            if (_compact)
            {
                // the bar keeps its size; the window it goes back to follows the setting
                if (!_expandedBounds.IsEmpty)
                {
                    _expandedBounds = new Rect(_expandedBounds.X, _expandedBounds.Y,
                        Math.Round(DesignWidth * scale), Math.Round(DesignHeight * scale));
                }

                return;
            }

            Width = Math.Round(DesignWidth * scale);
            Height = Math.Round(DesignHeight * scale);
        }

        /// <summary>
        /// The four lit corners are window-level quarter tiles, siblings of FullLayout rather than
        /// children of it: the layout transform draws the rim inside FullLayout at the chosen scale
        /// but leaves the tiles at theirs. At 85 % the straight band is 2.55 px and its radius 11.9
        /// while the arc kept 3 px and 14, so the corner stepped out of line with the sides and the
        /// bottom. Each tile is drawn at the same scale instead, so the arc meets both tangents.
        /// </summary>
        private void ApplyCornerScale(double scale)
        {
            double tile = 14 * scale;
            double arc = 28 * scale;
            var thickness = new Thickness(3 * scale, 5 * scale, 3 * scale, 5 * scale);

            foreach (Grid clip in new[] { CornerClipTL, CornerClipTR, CornerClipBL, CornerClipBR })
            {
                clip.Width = tile;
                clip.Height = tile;
            }

            foreach (Border border in new[] { CornerArcTL, CornerArcTR, CornerArcBL, CornerArcBR })
            {
                border.Width = arc;
                border.Height = arc;
                border.CornerRadius = new CornerRadius(arc / 2);
                border.BorderThickness = thickness;
            }
        }

        // the deadband around 100 %: the hand has to push a point of window size past the mark
        // before the thumb leaves it. A point either way keeps 99 and 101 within reach as ordinary
        // percents, while passing through the middle still sticks there
        private const double ScaleDetent = 1.0;

        /// <summary>
        /// The slider's own units for a percent, before it is rounded to a whole one. The track's
        /// middle is 100 %, the left half runs down to 85 and the right half up to 150: the default
        /// then sits on the centered mark rather than near an end, while both the readable floor
        /// and the 4K ceiling stay.
        /// </summary>
        private static double RawForPercent(double percent)
        {
            percent = Math.Clamp(percent, MinUiScale, MaxUiScale);

            return percent <= 100
                ? (percent - MinUiScale) * 50.0 / (100 - MinUiScale)
                : 50 + (percent - 100) * 50.0 / (MaxUiScale - 100);
        }

        /// <summary>The percent the thumb is on, before it is rounded to a whole one.</summary>
        private static double PercentForRaw(double raw)
        {
            double percent = raw <= 50
                ? MinUiScale + raw / 50.0 * (100 - MinUiScale)
                : 100 + (raw - 50) / 50.0 * (MaxUiScale - 100);

            return Math.Clamp(percent, MinUiScale, MaxUiScale);
        }

        private static double RawForScale(int percent) => RawForPercent(percent);

        /// <summary>The whole percent the thumb is on.</summary>
        private static int ScaleForRaw(double raw) => (int)Math.Round(PercentForRaw(raw));

        /// <summary>Puts the thumb exactly on a whole percent.</summary>
        private void SetScaleSlider(int percent)
        {
            _syncingScale = true;
            ScaleSlider.Value = RawForScale(percent);
            _syncingScale = false;
        }

        /// <summary>
        /// The hand let go of the slider: the thumb settles on the whole percent the magnet left it
        /// on, and the settings file is written once. Writing it on every pixel of the drag was half
        /// the stutter, together with the resize on every pixel.
        /// </summary>
        private void ReleaseScale()
        {
            if (_syncingScale) return;

            _scaleHeld = false;

            int percent = Math.Clamp(_settings.UiScale, MinUiScale, MaxUiScale);

            _settings.UiScale = percent;
            _settings.Save();

            SetScaleSlider(percent);
            FlushScale();
        }

        /// <summary>
        /// Draws the latest percent, once a frame: a fast drag is then one resize a frame
        /// instead of one per pixel of the mouse, and the frame keeps the latest value.
        /// </summary>
        private void FlushScale()
        {
            _scaleApply.Stop();
            ApplyUiScale();
            KeepWindowOnScreen();
        }

        /// <summary>Brings the slider and its readout in line with the saved scale.</summary>
        private void SyncScaleSlider()
        {
            int percent = Math.Clamp(_settings.UiScale, MinUiScale, MaxUiScale);

            SetScaleSlider(percent);

            if (ScaleValueText != null) ScaleValueText.Text = percent + " %";
        }

        /// <summary>
        /// The window scale slider: any whole percent from 85 to 150. The window is redrawn and
        /// resized under the thumb while it is dragged, so the page answers as it moves, and a spot
        /// near an edge is pulled back onto the screen afterwards.
        /// </summary>
        private void ScaleSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_syncingScale) return;

            // a click on the track, the wheel and the keyboard are ordinary steps: the magnet is
            // felt under a hand dragging the thumb, not under every way the value can be moved
            if (!_scaleDragging)
            {
                _scaleHeld = false;

                int stepped = ScaleForRaw(e.NewValue);
                if (_settings.UiScale == stepped) return;

                _settings.UiScale = stepped;
                if (!_scaleApply.IsEnabled) _scaleApply.Start();
                return;
            }

            double percent = PercentForRaw(e.NewValue);

            if (_scaleHeld)
            {
                // where the hand itself is, in the slider's percent: the thumb holds on the mark
                // until the hand is a point past it, so the deadband is the same distance however
                // fast the drag is cut into steps
                double pushed = PercentAtPointer();

                if (Math.Abs(pushed - 100) <= ScaleDetent)
                {
                    HoldScale();
                    return;
                }

                // the hand is past the deadband: the thumb lets go and settles on the percent under
                // it, so 99, 98, 101, 102 … are picked by pushing a little further
                _scaleHeld = false;

                int landed = ScaleForRaw(RawForPercent(pushed));
                _settings.UiScale = landed;

                _syncingScale = true;
                ScaleSlider.Value = RawForScale(landed);
                _syncingScale = false;

                if (!_scaleApply.IsEnabled) _scaleApply.Start();
                return;
            }

            // arriving on the mark from 99 or 101 catches the thumb: get within half a point and
            // the mark takes it, so crossing 100 sticks there instead of sliding straight past
            if (Math.Abs(percent - 100) <= ScaleDetent / 2)
            {
                _scaleHeld = true;
                HoldScale();
                return;
            }

            int whole = ScaleForRaw(e.NewValue);
            if (_settings.UiScale == whole) return;

            _settings.UiScale = whole;

            // the window itself is redrawn by FlushScale, at most once a frame; the thumb is
            // left where the hand has it and settles on a whole percent when the hand lets go
            if (!_scaleApply.IsEnabled) _scaleApply.Start();
        }

        /// <summary>
        /// The percent the hand on the slider is on, read off where the hand is rather than added up
        /// from the drag's steps: the slider reports one step of the hand at a time, so summing them
        /// drifted with the speed of the drag and the magnet held or let go at the wrong distance.
        /// </summary>
        private double PercentAtPointer()
        {
            double width = ScaleSlider.ActualWidth;
            if (width <= 0) return 100;

            // the thumb cannot travel through its own width, so that much of the track is taken out
            Thumb part = (ScaleSlider.Template?.FindName("PART_Track", ScaleSlider) as Track)?.Thumb;
            double thumb = part != null && part.ActualWidth > 0 ? part.ActualWidth : 15;

            double travel = Math.Max(1, width - thumb);
            double t = Math.Clamp((Mouse.GetPosition(ScaleSlider).X - thumb / 2) / travel, 0, 1);

            return PercentForRaw(t * 100);
        }

        /// <summary>Puts the thumb back on the 100 % mark while the magnet holds it there.</summary>
        private void HoldScale()
        {
            _settings.UiScale = 100;

            _syncingScale = true;
            ScaleSlider.Value = RawForScale(100);
            _syncingScale = false;

            if (!_scaleApply.IsEnabled) _scaleApply.Start();
        }

        /// <summary>
        /// Keeps the window reachable after a scale change: a window grown from a spot near the
        /// bottom right would otherwise put most of itself past the screen's edge.
        /// </summary>
        private void KeepWindowOnScreen()
        {
            if (_compact) return;
            if (double.IsNaN(Left) || double.IsNaN(Top)) return;

            var screen = new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop,
                SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);

            Left = Math.Clamp(Left, screen.Left, Math.Max(screen.Left, screen.Right - Width));
            Top = Math.Clamp(Top, screen.Top, Math.Max(screen.Top, screen.Bottom - Height));
        }

        private void ChooseTheme(Palette palette)
        {
            Theme.Apply(palette.Key);
            _settings.Theme = palette.Key;
            _settings.Save();
            UpdateThemeSelection();
            RefreshCompactLyricColors();
        }

        private void UpdateThemeSelection()
        {
            foreach ((Palette palette, Button _, Image mark) in _themeSwatches)
            {
                bool active = palette.Key == Theme.Current.Key;
                mark.Opacity = active ? 1.0 : 0.55;
            }

        }

        /// <summary>
        /// The window's outline. The metal bezel is the default; the Settings switch takes it off
        /// completely - bare backdrop to the window edge, no outline at all - which is the one-click
        /// way to undo it, and the chips under it pick the metal.
        /// </summary>
        private void ApplyFrame()
        {
            if (FullLayout == null) return;

            bool metal = _settings.MetalFrame;

            // off used to fall back to a 1 px ThemeLine hairline, which is palette-tinted and read as a
            // green rounded line in the Green theme (pink in Pink, blue in Blue...). The frame-off
            // window is now borderless: the backdrop runs straight to the edge and DWM rounds the
            // corners, so no coloured line is left anywhere.
            //
            // The bezel has no margin either (FullLayout and CornerLip are Margin="0" in the XAML):
            // it used to stop 1 px short of the window edge, and that sliver showed as an outline
            // running outside the metal. It now covers the outermost pixel, so nothing is left
            // between the band and the edge, and SetSystemBorder(false) drops the 1 px frame
            // Windows 11 would otherwise paint on top of that pixel.
            FullLayout.BorderBrush = metal
                ? (Brush)Application.Current.Resources["Bezel" + BezelMetal + "Rim"]
                : Brushes.Transparent;
            // the lips are thicker than the sides: the band is 3 px across, 5 px along the top and
            // bottom edges where the light catches it
            FullLayout.BorderThickness = metal ? new Thickness(3, 5, 3, 5) : new Thickness(0);
            FullLayout.CornerRadius = new CornerRadius(metal ? 14 : 0);
            // panels light up in the metal worn on the outside of the window, so a hover never
            // brings the palette accent into the chrome
            Application.Current.Resources["OutsideRim"] = Application.Current.Resources["Bezel" + BezelMetal + "Lip"];
            // Retro lights its buttons up in the same metal, so a bezel change has to repoint them;
            // every other palette keeps the accent rim it has always had
            Application.Current.Resources["ButtonHoverRim"] = Theme.IsRetro
                ? Application.Current.Resources["OutsideRim"]
                : Application.Current.Resources["ThemeAccent"];
            Brush corner = (Brush)Application.Current.Resources["Bezel" + BezelMetal + "Corner"];
            foreach (Border arc in new[] { CornerArcTL, CornerArcTR, CornerArcBL, CornerArcBR })
                arc.BorderBrush = corner;
            FrameEdge.Visibility = metal ? Visibility.Visible : Visibility.Collapsed;
            CornerLip.Visibility = metal ? Visibility.Visible : Visibility.Collapsed;
            UpdateBezelSelection();
        }

        /// <summary>The saved bezel metal, as the stem of its brush names: Silver, Gold or Black.</summary>
        private string BezelMetal => (_settings.Bezel ?? "").ToLowerInvariant() switch
        {
            "gold" => "Gold",
            "black" => "Black",
            _ => "Silver"
        };

        private void BezelColour_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button button || button.CommandParameter is not string key) return;

            _settings.Bezel = key;
            _settings.Save();
            ApplyFrame();
        }

        /// <summary>
        /// Lights the chip of the metal in use, so the row doubles as the current reading. The glow
        /// sits outside the glass and the other two chips are left alone, so silver, gold and matte
        /// black always read at their real colour.
        /// </summary>
        private void UpdateBezelSelection()
        {
            if (BezelRow == null) return;

            string active = (_settings.Bezel ?? "").ToLowerInvariant();
            foreach (UIElement child in BezelRow.Children)
            {
                if (child is not Button button || button.CommandParameter is not string key) continue;
                // the light is the mark: the metal in use glows, nothing dims
                ChipState.SetGlow(button, key == active ? 1.0 : 0.0);
            }
        }

        private void FullScreenNowPlaying_Changed(object sender, RoutedEventArgs e)
        {
            if (_suppress) return;

            _settings.FullScreenNowPlaying = FullScreenNowPlayingCheck.IsChecked == true;
            _settings.Save();

            // a wall that is already up follows the switch straight away
            if (_fullSpectrum != null) _fullSpectrum.NowPlayingVisible = _settings.FullScreenNowPlaying;
        }

        private void FullScreenLyrics_Changed(object sender, RoutedEventArgs e)
        {
            if (_suppress) return;

            _settings.FullScreenLyrics = FullScreenLyricsCheck.IsChecked == true;
            _settings.Save();

            if (_fullSpectrum == null) return;
            _fullSpectrum.LyricsVisible = _settings.FullScreenLyrics;

            // ticking it on an open wall draws the words at once instead of on the next line
            if (_settings.FullScreenLyrics) PushFullScreenLyrics();
        }

        private void MetalFrame_Changed(object sender, RoutedEventArgs e)
        {
            if (_suppress || FullLayout == null) return;

            _settings.MetalFrame = MetalFrameCheck.IsChecked == true;
            _settings.Save();
            ApplyFrame();
        }

        private void OnLoaded(object sender, RoutedEventArgs e) => Startup();

        /// <summary>
        /// Starts with nothing on screen: the window handle is created so the tray
        /// icon and its message hook exist, then the equaliser runs as usual. Used
        /// by the entry that starts the app with Windows.
        /// </summary>
        public void StartInTray()
        {
            ShowInTaskbar = false;
            new WindowInteropHelper(this).EnsureHandle();
            Startup();
        }

        private void Startup()
        {
            if (_started) return;
            _started = true;

            // the shell builds the taskbar button while the window is appearing and can
            // miss the icon set at construction, leaving its blank placeholder icon;
            // pushing the themed icon once more after load always lands
            Dispatcher.BeginInvoke(new Action(ApplyThemeIcon), DispatcherPriority.Background);

            AutoRouteThroughCable();
            RefreshDevices();
            AdoptExistingRouting();

            _nowTimer.Start();
            _clockTimer.Start();
            _timelineTimer.Start();
            _ = RefreshNowPlaying();

            // the slim bar comes back where it was left, not back in the header centre
            if (_settings.Compact)
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    // the screen it was left on is the one its last spot is filed under, which is
                    // not necessarily the screen the full window would have opened on
                    _reopeningCompact = true;
                    SetCompact(true);
                    _reopeningCompact = false;
                }), DispatcherPriority.Loaded);
        }

        /// <summary>
        /// With a cable installed the app belongs in the Windows path. Routing on
        /// start keeps it from tapping the speakers it renders to, which would
        /// capture its own output and double the sound. Closing the app hands the
        /// previous default device back, same as "Stop routing".
        /// </summary>
        private void AutoRouteThroughCable()
        {
            if (_routing) return;

            (string Id, string Name)? cable = _engine.FindRoutableCable();
            if (cable == null) return;

            string defaultId = _engine.GetDefaultRenderId();
            if (defaultId == cable.Value.Id) return; // Windows already plays into the cable

            // the cable itself (or the dead 16ch side) is never the device we render to
            var devices = _engine.GetRenderDevices();
            string physical = null;
            foreach ((string id, string name) in devices)
            {
                if (VirtualCable.IsVirtual(name)) continue;
                if (id == defaultId)
                {
                    physical = id;
                    break;
                }

                physical ??= id;
            }

            if (physical == null) return;
            if (!DefaultDevice.Set(cable.Value.Id)) return;

            _routing = true;
            _physicalDefaultId = physical;
            _pendingTargetId = physical;
        }

        /// <summary>
        /// Windows can be left pointing at the cable from an earlier run, or by the
        /// VB-CABLE installer. When the engine is already capturing a cable, show
        /// that as routing in progress and remember what to hand Windows back.
        /// </summary>
        private void AdoptExistingRouting()
        {
            if (_routing || !_engine.IsVirtualRoute) return;

            var selected = DeviceCombo.SelectedItem as DeviceItem;
            if (selected == null || VirtualCable.IsVirtual(selected.Name)) return;

            _routing = true;
            _physicalDefaultId = selected.Id;
            UpdateRoutingUi();
        }

        // ---------- devices ----------

        private void RefreshDevices()
        {
            _suppress = true;
            try
            {
                DeviceCombo.Items.Clear();

                DeviceItem defaultItem = null;
                DeviceItem preferred = null;
                var items = new List<DeviceItem>();
                string defaultId = _engine.GetDefaultRenderId();

                // while routing, the output stays the physical device: the cable is
                // the Windows default but never the thing we render to
                string wanted = _routing
                    ? (_pendingTargetId ?? _physicalDefaultId)
                    : (_pendingTargetId ?? defaultId);
                _pendingTargetId = null;

                foreach ((string id, string name) in _engine.GetRenderDevices())
                {
                    var item = new DeviceItem { Id = id, Name = name };
                    items.Add(item);
                    DeviceCombo.Items.Add(item);
                    if (id == defaultId) defaultItem = item;
                    if (id == wanted) preferred = item;
                }

                // never auto-select a virtual cable as the output: the app would
                // capture and re-render into the same pipe
                DeviceItem chosen = preferred;
                if (chosen != null && VirtualCable.IsVirtual(chosen.Name))
                    chosen = null;
                if (chosen == null && defaultItem != null && !VirtualCable.IsVirtual(defaultItem.Name))
                    chosen = defaultItem;
                if (chosen == null)
                    chosen = items.FirstOrDefault(i => !VirtualCable.IsVirtual(i.Name));

                DeviceCombo.SelectedItem = chosen
                    ?? defaultItem
                    ?? (DeviceCombo.Items.Count > 0 ? DeviceCombo.Items[0] : null);

                _lastDefaultId = defaultId;
            }
            finally
            {
                _suppress = false;
            }

            StartEngine();
        }

        private void StartEngine()
        {
            var item = DeviceCombo.SelectedItem as DeviceItem;
            if (item == null)
            {
                ShowStatus("No audio output device found.");
                return;
            }

            if (_engine.Start(item.Id, out string error))
            {
                PushTone();
                _engine.Processor.Enabled = PowerToggle.IsOn;
                _timer.Start();
                UpdateStatus();
            }
            else
            {
                // keep watching the default device, so a device switch in Windows
                // can bring the engine back without touching the app
                _timer.Start();
                ShowStatus("Could not start audio: " + error);
                SettingsDeviceText.Text = "Audio engine stopped: " + error;
            }

            UpdateRoutingUi();
        }

        // ---------- presets ----------

        private void RebuildPresetLists()
        {
            bool previous = _suppress;
            _suppress = true;

            object selected = PresetCombo.SelectedItem;

            PresetCombo.ItemsSource = null;
            PresetCombo.ItemsSource = _presets;
            PresetList.ItemsSource = null;
            PresetList.ItemsSource = _presets;

            PresetCombo.SelectedItem = selected ?? (_presets.Count > 0 ? _presets[0] : null);
            PresetList.SelectedItem = PresetCombo.SelectedItem;
            // a preset saved at the end of the list would otherwise sit below the fold
            if (PresetList.SelectedItem != null) PresetList.ScrollIntoView(PresetList.SelectedItem);

            _suppress = previous;
        }

        private void SelectPreset(Preset preset)
        {
            if (preset == null) return;

            bool previous = _suppress;
            _suppress = true;
            PresetCombo.SelectedItem = preset;
            PresetList.SelectedItem = preset;
            PresetList.ScrollIntoView(preset);
            _suppress = previous;
        }

        private void ApplyPreset(Preset preset)
        {
            if (preset == null || Graph == null) return;

            _suppress = true;
            Graph.SetGains(preset.Gains ?? new double[AudioProcessor.BandCount]);
            _tone[0] = preset.Clarity;
            _tone[1] = preset.Ambience;
            _tone[2] = preset.Surround;
            _tone[3] = preset.DynamicBoost;
            _tone[4] = preset.BassBoost;
            SyncToneSliders();
            LevelingSlider.SetValueSilent(preset.VolumeLeveling);
            _suppress = false;

            PushTone();

            CurrentPresetText.Text = "Current: " + preset.Name;
        }

        /// <summary>Copies the live controls into a preset.</summary>
        private void CaptureInto(Preset preset)
        {
            preset.Gains = (double[])Graph.Gains.Clone();
            preset.Clarity = _tone[0];
            preset.Ambience = _tone[1];
            preset.Surround = _tone[2];
            preset.DynamicBoost = _tone[3];
            preset.BassBoost = _tone[4];
            preset.VolumeLeveling = LevelingSlider.Value;
        }

        /// <summary>
        /// Any edit to the curve or the effects keeps a single "Custom" preset in the
        /// list, so the change is saved without going through the name dialog.
        /// </summary>
        private void TouchCustom()
        {
            if (_suppress || Graph == null) return;

            bool added = false;

            if (_customPreset == null || !_presets.Contains(_customPreset))
            {
                _customPreset = new Preset
                {
                    Name = CustomPresetName,
                    Description = "Your own settings, kept up to date automatically.",
                    IsUser = true
                };

                _presets.Add(_customPreset);
                added = true;
            }

            CaptureInto(_customPreset);

            if (added)
            {
                bool previous = _suppress;
                _suppress = true;
                RebuildPresetLists();
                _suppress = previous;
            }

            SelectPreset(_customPreset);
            CurrentPresetText.Text = "Current: " + CustomPresetName;

            _customSave.Stop();
            _customSave.Start();
        }

        private void SaveUserPresets()
        {
            try
            {
                PresetStore.Save(_presets.Where(p => p.IsUser));
            }
            catch (Exception ex)
            {
                ShowStatus("Could not save preset: " + ex.Message);
            }
        }

        private void SyncToneSliders()
        {
            ClaritySlider.SetValueSilent(_tone[0]);
            AmbienceSlider.SetValueSilent(_tone[1]);
            SurroundSlider.SetValueSilent(_tone[2]);
            DynamicSlider.SetValueSilent(_tone[3]);
            BassSlider.SetValueSilent(_tone[4]);
        }

        // ---------- dsp ----------

        private void PushTone()
        {
            AudioProcessor processor = _engine.Processor;
            if (processor == null) return;

            processor.SetClarity(_tone[0]);
            processor.SetAmbience(_tone[1]);
            processor.SetSurround(_tone[2]);
            processor.SetDynamicBoost(_tone[3]);
            processor.SetBassBoost(_tone[4]);
            processor.SetVolumeLeveling(LevelingSlider?.Value ?? 0);
            processor.SetMasterGainDb(MasterGainSlider?.Value ?? 0);
            processor.SetFilterQ(FilterQSlider?.Value ?? 1);
            processor.SetBalanceDb(BalanceSlider?.Value ?? 0);
            if (Graph != null) processor.SetBandGains(Graph.Gains);
        }

        // ---------- status ----------

        private void OnTick(object sender, EventArgs e)
        {
            SpectrumAnalyzer spectrum = _engine.Spectrum;
            if (spectrum != null)
            {
                float[] bars = spectrum.Snapshot();
                Spectrum?.SetBars(bars);
                _fullSpectrum?.SetStereo(spectrum.SnapshotLeft(), spectrum.SnapshotRight());
                CompactMeter?.SetLevels(spectrum.LevelLeft, spectrum.LevelRight);
            }

            int tick = ++_statusTicks;

            // follow Windows volume changes (volume keys, flyout, other apps) in the
            // compact bar; skip while the user is dragging the thumb
            if (tick % 5 == 0 && CompactVolume != null && !CompactVolume.IsMouseCaptureWithin)
            {
                double windows = _engine.GetVolume() * 100.0;
                if (Math.Abs(CompactVolume.Value - windows) >= 0.5) SyncCompactVolume(windows);
            }

            if (tick % 25 == 0)
            {
                UpdateStatus();

                // follow default-device changes made in Windows, and pick up a
                // cable that was installed while the app was running
                string current = _engine.GetDefaultRenderId();
                if (!string.IsNullOrEmpty(current) && !string.IsNullOrEmpty(_lastDefaultId)
                    && current != _lastDefaultId)
                {
                    FollowDefaultDevice(current);
                }
            }
        }

        /// <summary>
        /// Follows a default-device change made in Windows. When the cable comes
        /// back, routing can resume. When Windows leaves the cable for a physical
        /// device, restarting would make the engine capture the very device it
        /// renders to and be refused, so the running cable loopback is kept and
        /// picking the cable again resumes without a restart.
        /// </summary>
        private void FollowDefaultDevice(string id)
        {
            _lastDefaultId = id;

            if (_engine.IsCableRender(id))
            {
                string target = null;
                if (DeviceCombo.SelectedItem is DeviceItem selected && !VirtualCable.IsVirtual(selected.Name))
                    target = selected.Id;

                _pendingTargetId = _routing ? _physicalDefaultId : target;
                RefreshDevices();

                if (!_routing && _engine.IsRunning && _engine.IsVirtualRoute)
                {
                    AdoptExistingRouting();
                    ShowStatus("System audio is routed through the cable again.");
                }

                return;
            }

            if (_routing && _engine.IsRunning && _engine.IsVirtualRoute)
            {
                ShowStatus("Windows is playing to \u201c"
                    + (_engine.GetRenderName(id) ?? "another device")
                    + "\u201d directly; pick the cable to route through the equaliser again.");
                return;
            }

            _pendingTargetId = null;
            RefreshDevices();
        }

        /// <summary>
        /// The footer is the now-playing bar; the bottom line only carries a problem while
        /// something is wrong, plus a few seconds for one-off confirmations.
        /// </summary>
        private void UpdateStatus()
        {
            SettingsDeviceText.Text =
                $"Source: {_engine.SourceName}\nOutput: {_engine.TargetName}";

            if (!_engine.IsRunning)
            {
                if (string.IsNullOrEmpty(_statusText)) ShowStatus("Audio engine is stopped.");
                _statusSticky = true;
                return;
            }

            string problem = null;
            if (_engine.SourceId == _engine.TargetId)
                problem = $"Playing to \u201c{_engine.TargetName}\u201d   \u26a0 same device: audio is doubled";
            else if (!_engine.IsVirtualRoute && !string.IsNullOrEmpty(_engine.LastError))
                problem = "\u26a0 " + _engine.LastError;

            if (problem != null)
            {
                if (_statusText != problem) ShowStatus(problem);
                _statusSticky = true;
            }
            else if (!string.IsNullOrEmpty(_statusText)
                && (_statusSticky || DateTime.UtcNow >= _statusUntil))
            {
                _statusSticky = false;
                FadeStatusOut();
            }
        }

        // every confirmation is a five-second toast: it fades out on its own, and the fade is
        // driven by a timer rather than by the next engine update so the timing is exact
        private readonly DispatcherTimer _statusFade = new() { Interval = TimeSpan.FromSeconds(5) };

        private bool _statusFading;

        /// <summary>
        /// One line for everything the app has to say: a hover hint while the pointer rests on a
        /// control, or the answer to the button that was just pressed. The confirmation wins, so
        /// sliding the mouse about can never wipe a message that was just given.
        /// </summary>
        private void PaintNotice()
        {
            string text = !string.IsNullOrEmpty(_statusText) ? _statusText : _hoverHint;

            if (string.IsNullOrEmpty(text))
            {
                HintLine.Text = string.Empty;
                HintLine.Visibility = Visibility.Collapsed;
                return;
            }

            HintLine.Text = text;
            HintLine.Visibility = Visibility.Visible;
        }

        private void ShowStatus(string text)
        {
            // device and startup confirmations belong to the Settings page, where the controls that
            // raise them sit; a message raised on another tab would only turn up later as stale news
            if (SettingsPage.Visibility != Visibility.Visible) return;

            ShowNotice(text);
        }

        /// <summary>
        /// A confirmation from the page itself rather than from Settings: the two reset marks sit on
        /// the Equalizer and the Processing pages, so their answers are shown wherever the mark is,
        /// on the same bottom line a hover hint uses.
        /// </summary>
        private void ShowNotice(string text)
        {
            HintLine.BeginAnimation(OpacityProperty, null);
            _statusText = text;
            _statusFading = false;
            _statusSticky = false;
            _statusUntil = DateTime.UtcNow.AddSeconds(5);
            HintLine.Opacity = 1;
            PaintNotice();

            _statusFade.Stop();
            _statusFade.Start();
        }

        /// <summary>The tooltip text under the pointer, shown on the bottom line; null hides it.</summary>
        private void ShowHint(string text)
        {
            if (_hoverHint == text) return;
            _hoverHint = text;

            if (!string.IsNullOrEmpty(_statusText)) return;   // a confirmation is up

            HintLine.BeginAnimation(OpacityProperty, null);
            HintLine.Opacity = 1;
            PaintNotice();
        }

        private void HideHint() => ShowHint(null);

        /// <summary>
        /// No floating balloons anywhere in the window: a ToolTip is only the carrier for its text
        /// now, and that text is shown on the bottom line while the pointer is over the element
        /// that carries it.
        /// </summary>
        private void MainWindow_PreviewMouseMove(object sender, MouseEventArgs e)
        {
            if (e.OriginalSource is not DependencyObject source)
            {
                HideHint();
                return;
            }

            for (DependencyObject node = source; node != null && node is not Window; node = ParentNode(node))
            {
                if (node is FrameworkElement element && element.ToolTip is string tip && tip.Length > 0)
                {
                    ShowHint(tip);
                    return;
                }
            }

            HideHint();
        }

        private static DependencyObject ParentNode(DependencyObject node)
            => node is Visual or System.Windows.Media.Media3D.Visual3D
                ? VisualTreeHelper.GetParent(node)
                : LogicalTreeHelper.GetParent(node);

        private void StatusFade_Tick(object sender, EventArgs e)
        {
            _statusFade.Stop();

            // a real problem stays on screen until it is fixed
            if (string.IsNullOrEmpty(_statusText) || _statusSticky) return;

            FadeStatusOut();
        }

        /// <summary>Wipes the toast at once, with no fade, when the page is left.</summary>
        private void ClearStatus()
        {
            _statusFade.Stop();
            HintLine.BeginAnimation(OpacityProperty, null);
            _statusText = null;
            HintLine.Opacity = 1;
            _statusFading = false;
            _statusSticky = false;
            PaintNotice();
        }

        /// <summary>Melts the toast away without collapsing it mid-frame, then clears it.</summary>
        private void FadeStatusOut()
        {
            _statusFade.Stop();
            if (_statusFading) return;
            _statusFading = true;

            var fade = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(700))
            {
                FillBehavior = FillBehavior.Stop
            };
            fade.Completed += (_, __) =>
            {
                _statusFading = false;
                _statusText = null;
                HintLine.Opacity = 1;

                // a hint that arrived during the fade takes the line back over
                PaintNotice();
            };
            HintLine.BeginAnimation(OpacityProperty, fade);
        }

        // ---------- now playing ----------

        private async Task RefreshNowPlaying()
        {
            if (_readingTrack) return;
            _readingTrack = true;
            try
            {
                ApplyNowPlaying(await _player.ReadAsync());
            }
            finally
            {
                _readingTrack = false;
            }
        }

        private void ApplyNowPlaying(PlayerWatcher.Track track)
        {
            if (track == null)
            {
                _artBytes = null;
                NowArt.Source = null;
                NowArtGlyph.Visibility = Visibility.Visible;
                _fullSpectrum?.SetArt(null);
                NowTitleRun.Text = "Nothing playing";
                NowArtistRun.Text = _engine.IsRunning
                    ? "   \u00b7   output: " + _engine.TargetName
                    : "   \u00b7   audio engine is stopped";
                _trackPlaying = false;
                _trackDuration = TimeSpan.Zero;
                _trackKey = string.Empty;
                NowTime.Text = string.Empty;
                UpdateCompactTrack(null);
                ResetLyrics();
                return;
            }

            // A station that publishes artist and title itself often packs both into one string —
            // "Artist - Title" in the title, with no artist at all. They are separated here, so the
            // bar reads the way the station meant and LRCLIB is given a name and an artist it can
            // actually find. A live stream is the only case: a player names its tracks itself.
            if (track.Duration <= TimeSpan.Zero)
            {
                (string tagTitle, string tagArtist) = SplitStreamTag(track.Title, track.Artist, track.App);
                track.Title = tagTitle;
                track.Artist = tagArtist;
            }

            NowTitleRun.Text = string.IsNullOrWhiteSpace(track.Title) ? track.Artist : track.Title;
            NowArtistRun.Text = string.IsNullOrWhiteSpace(track.Title) || string.IsNullOrWhiteSpace(track.Artist)
                ? string.Empty
                : "   \u00b7   " + track.Artist;
            // a click we just made wins over a stale playback status
            if (DateTime.UtcNow < _playIntentUntil) track.Playing = _playIntent;

            // the playhead: a new track starts the clock over, everything else follows the
            // position the player reports (AlignTimeline), and the local stopwatch carries the
            // clock between reports
            string key = (track.Title ?? string.Empty) + "|" + (track.Artist ?? string.Empty)
                + "|" + track.Duration.TotalSeconds;

            bool changed = key != _trackKey;
            if (changed) _hasRawPosition = false;

            // the clock itself is carried by the timeline poll (see AlignTimeline), which reads
            // the playhead four times a second: this only re-reads the track's own details
            UpdateTime();

            _trackKey = key;
            UpdateCompactTrack(track);

            if (changed)
            {
                _trackTitle = track.Title ?? string.Empty;
                _trackArtist = track.Artist ?? string.Empty;
                _lyricsKey = key;

                // the bar showing the line being sung is a reason to ask, the same as the panel
                if (_lyricsWanted || (_compact && _compactLyric))
                    _ = LoadLyricsAsync(key, _trackTitle, _trackArtist, track.Duration);
                else
                    ClearLyrics();
            }

            if (track.Art == null)
            {
                _artBytes = null;
                NowArt.Source = null;
                NowArtGlyph.Visibility = Visibility.Visible;
            }
            else if (!SameArt(track.Art))
            {
                _artBytes = track.Art;
                NowArt.Source = ToImage(track.Art);
                NowArtGlyph.Visibility = NowArt.Source == null ? Visibility.Visible : Visibility.Collapsed;
            }

            PushFullScreenTrack();
        }

        /// <summary>
        /// Many stations publish the whole tag in one string — "Artist - Title" in the title, with
        /// no artist at all, or the player's own name filled in for one. The two are separated
        /// there, so the bar reads the way the station meant and LRCLIB is handed a track name and
        /// an artist it can actually find. Anything else is left exactly as the station sent it.
        /// </summary>
        private static (string Title, string Artist) SplitStreamTag(string title, string artist, string app)
        {
            title ??= string.Empty;
            artist ??= string.Empty;

            string appArtist = string.IsNullOrEmpty(app)
                ? string.Empty
                : System.IO.Path.GetFileNameWithoutExtension(app);

            bool noArtist = artist.Length == 0
                || artist.Equals(appArtist, StringComparison.OrdinalIgnoreCase);
            if (!noArtist) return (title, artist);

            int dash = title.IndexOf(" - ", StringComparison.Ordinal);
            if (dash <= 0 || dash + 3 >= title.Length) return (title, artist);

            string left = title.Substring(0, dash).Trim();
            string right = title.Substring(dash + 3).Trim();
            if (left.Length == 0 || right.Length == 0) return (title, artist);

            return (right, left);
        }

        // ---------- the full-screen wall's own copy of the track and the lyrics ----------

        private void PushFullScreenTrack()
        {
            if (_fullSpectrum == null) return;
            // title and artist only: the wall's bar carries no clock
            _fullSpectrum.SetTrack(_trackTitle, _trackArtist);
            // the wall compares the bytes itself, so this only decodes on a new sleeve
            _fullSpectrum.SetArt(_artBytes);
        }

        private void PushFullScreenLyrics()
        {
            if (_fullSpectrum == null) return;

            // the wall only ever shows real lines: with nothing to sing it stays blank, so no
            // "instrumental" or "no synced lyrics" message is printed over it
            if (_sheet != null && _sheet.Lines.Count > 0)
            {
                // read the clock here rather than trusting _lyricIndex: that field is only kept
                // up to date while the panel's timer runs, so a wall opened after the panel had
                // been folded away used to be handed the line the song had reached back then
                TimeSpan position = TrackPosition();
                int now = LyricIndexAt(position);
                if (now >= 0) _lyricIndex = now;

                // the wall rides the new line up into the middle over LyricGlideMs, so the words
                // are centred only once that move is over: begin the move that much early and the
                // line takes the middle exactly as it is sung, with no manual offset to tune
                int live = LyricIndexAt(position + TimeSpan.FromMilliseconds(FullSpectrumWindow.LyricGlideMs));
                if (live < 0) live = now;

                // how much room the song leaves before the next line: the wall fades the line it
                // has just sung away inside that, so fast verses are not left showing old words
                TimeSpan nextIn = TimeSpan.Zero;
                if (live >= 0 && live + 1 < _sheet.Lines.Count)
                    nextIn = _sheet.Lines[live + 1].Time - _sheet.Lines[live].Time;

                _fullSpectrum.SetLyrics(_lyricTexts, live, nextIn);
                return;
            }

            _fullSpectrum.SetLyrics(null, -1, TimeSpan.Zero);
        }

        private void UpdateCompactTrack(PlayerWatcher.Track track)
        {
            string title = track?.Title ?? string.Empty;
            string artist = track?.Artist ?? string.Empty;
            bool playing = track != null && track.Playing;

            UpdatePlayGlyph(playing);

            if (string.IsNullOrWhiteSpace(title))
            {
                CompactTitleRun.Text = string.IsNullOrWhiteSpace(artist) ? "Nothing playing" : artist;
                CompactArtistRun.Text = string.Empty;
            }
            else
            {
                CompactTitleRun.Text = title;
                CompactArtistRun.Text = string.IsNullOrWhiteSpace(artist) ? string.Empty : "   \u00b7   " + artist;
            }

            // the line being sung is the fallback when a track has nothing to show
            UpdateCompactLyric();
        }

        private void UpdatePlayGlyph(bool playing)
        {
            CompactPlayIcon.Data = (Geometry)Application.Current.Resources[playing ? "IconPause" : "IconPlay"];
        }

        private bool SameArt(byte[] art)
        {
            if (_artBytes == null || _artBytes.Length != art.Length) return false;
            return _artBytes.AsSpan().SequenceEqual(art);
        }

        private static ImageSource ToImage(byte[] bytes)
        {
            try
            {
                var image = new BitmapImage();
                image.BeginInit();
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.StreamSource = new MemoryStream(bytes);
                image.EndInit();
                image.Freeze();
                return image;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Advances the clock once a second from the last known position, so the time
        /// moves smoothly instead of jumping when the media session is polled.
        /// </summary>
        private void UpdateTime()
        {
            if (_trackDuration <= TimeSpan.Zero)
            {
                NowTime.Text = string.Empty;
                return;
            }

            TimeSpan position = TrackPosition();

            string text = $"{(int)position.TotalMinutes}:{position.Seconds:00}"
                + $" / {(int)_trackDuration.TotalMinutes}:{_trackDuration.Seconds:00}";

            // read ten times a second, so the line only changes once a second: writing the same
            // text again every tick would lay it out ten times for nothing
            if (NowTime.Text != text) NowTime.Text = text;
        }

        /// <summary>
        /// Asks the player for its playhead four times a second. A browser reports it about once
        /// a second, in whole-second steps, so the moment a new value appears is the moment the
        /// audio reached it, give or take this poll — and that is what keeps the clock, and the
        /// line the lyrics are on, level with the music instead of a second or more behind it.
        /// </summary>
        private async Task RefreshTimeline()
        {
            if (_readingTimeline) return;
            _readingTimeline = true;
            try
            {
                (bool playing, TimeSpan position, DateTimeOffset updated, TimeSpan duration) =
                    await _player.TimelineAsync();

                AlignTimeline(position, updated, playing, duration);
            }
            finally
            {
                _readingTimeline = false;
            }
        }

        /// <summary>
        /// Sets the clock on the playhead the player reports. A player like a browser does not
        /// tick a clock: it publishes a timeline when the video starts (or is seeked, paused or
        /// resumed) and then leaves the position where it was. That position is where the audio
        /// stood at the publish time, so the playhead now is the position plus everything since
        /// the publish — which is what keeps the clock, and the line the lyrics are on, level
        /// with the music while the reported value itself never moves. A player that carries no
        /// publish time falls back to anchoring on each new value and running the watch between.
        /// </summary>
        private void AlignTimeline(TimeSpan position, DateTimeOffset updated, bool playing, TimeSpan duration)
        {
            if (duration > TimeSpan.Zero) _trackDuration = duration;

            if (_trackDuration <= TimeSpan.Zero)
            {
                UpdateTime();
                return;
            }

            bool fresh = !_hasRawPosition || position != _lastRawPosition;
            _lastRawPosition = position;
            _hasRawPosition = true;

            DateTimeOffset now = DateTimeOffset.Now;
            bool published = updated.Year > 2000 && now - updated < TimeSpan.FromHours(6);

            if (!published)
            {
                // no publish time: only a value that changed says where the audio is, so anchor
                // there and let the watch run in between
                if (!fresh && playing == _trackPlaying)
                {
                    UpdateTime();
                    return;
                }

                _trackStart = position;
                _trackWatch.Restart();
                _trackPlaying = playing;
                UpdateTime();
                return;
            }

            TimeSpan reported = position;
            if (playing)
            {
                TimeSpan since = now - updated;
                if (since > TimeSpan.Zero) reported += since;
            }

            if (reported < TimeSpan.Zero) reported = TimeSpan.Zero;
            if (reported > _trackDuration) reported = _trackDuration;

            _trackStart = reported;
            _trackWatch.Restart();
            _trackPlaying = playing;
            UpdateTime();
        }

        // ---------- lyrics ----------

        // roomy: the panel covers most of the page, so the reading line is set large — 22 px for
        // the lines around it and 28 px for the sung one, on a 44 px pitch (the maths below uses
        // the pitch, so every line has to be a fixed height)
        private const double LyricLineHeight = 52;
        private const double LyricFontNormal = 26;
        private const double LyricFontCurrent = 33;

        /// <summary>Clear space between the visualiser card and the top of the lyric panel.</summary>
        private const double LyricPanelGap = 10;

        /// <summary>
        /// The clock the lyrics run on: the last position the player reported plus the time
        /// since, measured on a Stopwatch. Players report their playhead in coarse steps and
        /// some freeze it while playing, so this is the only thing that ticks smoothly.
        /// </summary>
        private TimeSpan TrackPosition()
        {
            TimeSpan position = _trackStart;
            if (_trackPlaying) position += _trackWatch.Elapsed;
            if (position < TimeSpan.Zero) position = TimeSpan.Zero;
            if (_trackDuration > TimeSpan.Zero && position > _trackDuration) position = _trackDuration;
            return position;
        }

        private void NowBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ClickCount != 2) return;

            SetLyricsOpen(!_lyricsOpen);
            e.Handled = true;
        }

        /// <summary>The note-and-lines symbol at the end of the bar: opens and closes the panel.</summary>
        private void LyricsToggle_Click(object sender, RoutedEventArgs e)
            => SetLyricsOpen(!_lyricsOpen);

        /// <summary>
        /// Folds the lyric panel out of the now playing bar. It is an overlay: it grows up
        /// over the effects column and the band curve, so the page underneath never moves
        /// and the bar keeps its exact height and contents.
        /// </summary>
        /// <param name="restoreCards">
        /// False when the sheet is being folded away because the visualiser is about to take the
        /// page: the effects card and the band curve stay folded away with it, so they never flash
        /// up in the gap between the sheet going down and the visualiser growing (or, on the way
        /// back, between the visualiser folding away and the sheet coming out again).
        /// </param>
        private void SetLyricsOpen(bool open, bool restoreCards = true)
        {
            if (_lyricsOpen == open) return;

            // the panel lives in the lower half of the page, which the grown visualiser is
            // using: give that space back first, then fold the panel out at its normal height
            if (open && _spectrumExpanded)
            {
                _lyricsAfterSpectrum = true;
                // remembered so closing the sheet hands the page back to the visualiser, which is
                // where the user had it before the words came out
                _spectrumAfterLyrics = true;
                SetSpectrumExpanded(false);
                return;
            }

            _lyricsOpen = open;
            int token = ++_lyricsAnimation;

            // the page goes back to the visualiser on this same frame, not after the sheet has
            // finished folding away, so the two animations run together. The cards are folded out
            // of the way before that, or the visualiser would fade them up as it grows.
            bool handBack = !open && _spectrumAfterLyrics;

            // the sheet fills exactly the band the effects card and the band curve occupy, so those
            // two close while it is out instead of showing through the words. Closing, they are put
            // back first (transparent), so the sheet falls away over them and they fade up behind it.
            if (restoreCards && !open)
            {
                EqLower.Visibility = Visibility.Visible;
                EqLower.Opacity = 0;
                // measured now, while the sheet is still up: the close sets the panel's height from
                // this card's height, and a just-revealed element still reports its collapsed size
                EqLower.UpdateLayout();
            }
            else if (open && EqLower.Visibility != Visibility.Visible)
            {
                // opening while the cards are still folded away (the visualiser just handed the page
                // back): they are needed to size the sheet, but stay invisible so nothing flashes
                EqLower.Visibility = Visibility.Visible;
                EqLower.Opacity = 0;
                EqLower.UpdateLayout();
            }

            // the panel's lower edge sits on the bar's top edge, so while it is out the bar
            // squares off its own top: one card, no seam between them. The bar and the sheet
            // carry no outline in either state (a 1 px border there took the palette's line
            // colour and read as a stray line above the window's bottom corners).
            NowBar.CornerRadius = open ? new CornerRadius(0, 0, 3, 3) : new CornerRadius(3);

            if (open)
            {
                _lyricsWanted = true;
                // an empty sheet is worth asking for again: a sheet that failed to arrive must
                // not leave the panel (or the wall) blank until the next track
                if ((_sheet == null || _sheet.Lines.Count == 0) && _lyricsKey.Length > 0)
                    _ = LoadLyricsAsync(_lyricsKey, _trackTitle, _trackArtist, _trackDuration);

                if (!_lyricTimer.IsEnabled) _lyricTimer.Start();
            }

            double full = Math.Max(220, BodyGrid.ActualHeight - NowBar.Height);
            double target = full;

            // on the Equalizer page the panel stops a small gap below the visualiser, so the
            // spectrum card and the preset row stay in view above it
            if (EqPage.Visibility == Visibility.Visible && !_spectrumExpanded && EqLower.ActualHeight > 240)
                target = Math.Min(full, EqLower.ActualHeight + EqLower.Margin.Top
                    + NowBar.Margin.Top - LyricPanelGap);

            if (handBack)
            {
                _spectrumAfterLyrics = false;
                EqLower.Visibility = Visibility.Collapsed;
                EqLower.Opacity = 0;
                SetSpectrumExpanded(true);
            }

            LyricsPanel.Visibility = Visibility.Visible;

            // The panel is laid out once at its full height and then revealed by a clip that
            // grows from the bottom, with the sheet sliding up behind it. Animating Height
            // instead re-measures the panel (and re-lays out its 33 px lyric lines) on every
            // frame, which is what made the open feel like it was stepping rather than gliding.
            LyricsPanel.Height = target;
            LyricsPanel.UpdateLayout();

            double panelWidth = Math.Max(1, LyricsPanel.ActualWidth);
            double from = open ? 0 : target;
            double to = open ? target : 0;
            // 360 ms in: the sheet is a big surface and the eye follows it, so the open is given
            // a little more room than the close (which should get out of the way)
            TimeSpan span = TimeSpan.FromMilliseconds(open ? 360 : 260);
            var ease = new CubicEase { EasingMode = EasingMode.EaseInOut };

            var clip = new RectangleGeometry(new Rect(0, target - from, panelWidth, from));
            LyricsPanel.Clip = clip;

            var grow = new RectAnimation
            {
                To = new Rect(0, target - to, panelWidth, to),
                Duration = span,
                EasingFunction = ease
            };

            var slide = new DoubleAnimation
            {
                From = target - from,
                To = target - to,
                Duration = span,
                EasingFunction = ease
            };

            grow.Completed += (_, __) =>
            {
                if (token != _lyricsAnimation) return;

                clip.BeginAnimation(RectangleGeometry.RectProperty, null);
                LyricsPanel.Clip = null;          // so a resize while open is never cut off
                LyricsSlide.BeginAnimation(TranslateTransform.YProperty, null);
                LyricsSlide.Y = 0;
                LyricsPanel.Height = target;
                if (open) return;

                LyricsPanel.Visibility = Visibility.Collapsed;
                // the wall and the bar borrow the same clock: keep it running while they are up
                UpdateLyricTimer();
            };

            // the cards fade out as the sheet rises and disappear once the sheet has landed; on the
            // way back they are already in place and only fade up under the falling sheet
            var cards = new DoubleAnimation
            {
                From = EqLower.Opacity,
                To = open || !restoreCards ? 0 : 1,
                Duration = span,
                EasingFunction = ease
            };
            cards.Completed += (_, __) =>
            {
                EqLower.BeginAnimation(OpacityProperty, null);
                EqLower.Opacity = open || !restoreCards ? 0 : 1;
                if (open) EqLower.Visibility = Visibility.Collapsed;
            };

            clip.BeginAnimation(RectangleGeometry.RectProperty, grow);
            LyricsSlide.BeginAnimation(TranslateTransform.YProperty, slide);
            // nothing to fade when the sheet is leaving the page to the visualiser: the cards are
            // already out of sight and must stay that way
            if ((open || restoreCards) && !handBack) EqLower.BeginAnimation(OpacityProperty, cards);

            _lyricsViewport = -1;
            RecentreLyrics(open);
        }

        private void MainWindow_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (!_lyricsOpen || e.Key != Key.Escape) return;

            SetLyricsOpen(false);
            e.Handled = true;
        }

        /// <summary>
        /// Runs a few times a second while the panel is open: one binary search into the
        /// line list, and the UI only changes when the sung line changes.
        /// </summary>
        private void Lyrics_Tick()
        {
            // the full-screen wall and the bar's lyric line borrow the same sheet, so it keeps the
            // clock running even when the panel in the window is folded away
            if (!_lyricsOpen && _fullSpectrum == null && !(_compact && _compactLyric)) return;

            if (_lyricsOpen && Math.Abs(LyricsViewport.ActualHeight - _lyricsViewport) > 0.5)
            {
                _lyricsViewport = LyricsViewport.ActualHeight;
                RecentreLyrics(false);
            }

            if (_sheet != null && _sheet.Lines.Count > 0)
            {
                int index = LyricIndexAt(TrackPosition());
                if (index != _lyricIndex)
                {
                    if (_lyricsOpen) HighlightLyric(_lyricIndex, false);
                    _lyricIndex = index;
                    if (_lyricsOpen)
                    {
                        HighlightLyric(index, true);
                        RecentreLyrics(true);
                    }
                }
            }

            // the wall is given the live line every tick and decides for itself whether
            // anything changed: waiting for a change of index left it sitting on an old line,
            // or on nothing at all, whenever it had been handed the wrong one
            PushFullScreenLyrics();
            UpdateCompactLyric();
        }

        private int LyricIndexAt(TimeSpan position)
        {
            List<LyricLine> lines = _sheet.Lines;
            int low = 0, high = lines.Count - 1, found = -1;

            while (low <= high)
            {
                int mid = (low + high) / 2;
                if (lines[mid].Time <= position)
                {
                    found = mid;
                    low = mid + 1;
                }
                else
                {
                    high = mid - 1;
                }
            }

            return found;
        }

        private void HighlightLyric(int index, bool current)
        {
            if (index < 0 || index >= _lyricLines.Count) return;

            TextBlock line = _lyricLines[index];
            // the live opacity, read before the animation is cleared: a line that had dissolved
            // away has to come back up out of the black rather than switch on
            double shown = line.Opacity;

            line.BeginAnimation(UIElement.OpacityProperty, null);
            line.Foreground = current ? AccentText : MutedText;
            line.FontWeight = current ? FontWeights.SemiBold : FontWeights.Normal;
            line.FontSize = current ? LyricFontCurrent : LyricFontNormal;
            line.Opacity = current ? 1 : 0.55;

            // the first line of a sheet, and any line sung again after a jump back, fades up the
            // way it does on the wall
            if (current && (shown < 0.05 || _lyricFirstLine))
            {
                _lyricFirstLine = false;
                line.BeginAnimation(UIElement.OpacityProperty,
                    new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(FullSpectrumWindow.LyricFadeInMs))
                    {
                        EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                    });
            }
        }

        /// <summary>
        /// Puts the sung line in the middle of the panel, neighbours above and below: the words
        /// travel down past a fixed reading line, even at the start and end of the sheet.
        /// </summary>
        private void RecentreLyrics(bool animate)
        {
            double y = 0;
            double viewport = LyricsViewport.ActualHeight;
            int rows = Math.Max(1, (int)Math.Floor(viewport / LyricLineHeight));

            // whole lines only: the sheet is clipped to its last complete line, so the next one is
            // never sliced in half above the now bar, and the scroll is a whole number of lines
            LyricsViewport.Clip = new RectangleGeometry(
                new Rect(0, 0, Math.Max(1, LyricsViewport.ActualWidth), rows * LyricLineHeight));

            if (_lyricLines.Count > 0)
            {
                int index = Math.Max(0, _lyricIndex);
                int reading = (rows - 1) / 2;
                y = (reading - index) * LyricLineHeight;
            }
            else if (LyricsStack.Children.Count > 0)
            {
                // one-off note (no lyrics, instrumental, looking): the stack sits at the
                // canvas origin now, so the note is centred with the same shift
                y = (rows * LyricLineHeight - LyricLineHeight) / 2;
            }

            if (!animate)
            {
                LyricsShift.BeginAnimation(TranslateTransform.YProperty, null);
                LyricsShift.Y = y;
                return;
            }

            var move = new DoubleAnimation
            {
                To = y,
                Duration = TimeSpan.FromMilliseconds(320),
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut }
            };

            LyricsShift.BeginAnimation(TranslateTransform.YProperty, move);
        }

        private async Task LoadLyricsAsync(string key, string title, string artist, TimeSpan duration)
        {
            ClearLyrics();
            _lyricsKey = key;

            if (_lyricsOpen || _fullSpectrum != null) ShowLyricsNote("Looking for lyrics…");

            LyricSheet sheet;
            try
            {
                sheet = await Lyrics.FetchAsync(title, artist, duration);
            }
            catch (Exception)
            {
                // a failed fetch leaves the sheet empty on purpose: opening the panel or the
                // wall asks again, rather than the lyrics dying for the rest of the track
                return;
            }

            if (key != _lyricsKey)
            {
                return;    // the track moved on while we were asking
            }

            _sheet = sheet;

            if (sheet.Lines.Count > 0)
                BuildLyricLines(sheet);
            else if (sheet.Instrumental)
                ShowLyricsNote("Instrumental — nothing to show");
            else
                ShowLyricsNote("No synced lyrics for this track");
        }

        private void BuildLyricLines(LyricSheet sheet)
        {
            LyricsStack.Children.Clear();
            _lyricLines.Clear();

            _lyricTexts = sheet.Lines.Select(line => line.Text).ToList();

            foreach (LyricLine line in sheet.Lines)
            {
                var text = new TextBlock
                {
                    Text = line.Text,
                    FontSize = LyricFontNormal,
                    Height = LyricLineHeight,
                    LineHeight = LyricLineHeight,
                    Foreground = MutedText,
                    Opacity = 0.55,
                    TextAlignment = TextAlignment.Center,
                    TextWrapping = TextWrapping.NoWrap,
                    TextTrimming = TextTrimming.CharacterEllipsis
                };

                LyricsStack.Children.Add(text);
                _lyricLines.Add(text);
            }

            _lyricIndex = -99;
            _lyricsNote = null;
            _lyricFirstLine = true;
            RecentreLyrics(false);
            FadeLyricsIn();
            PushFullScreenLyrics();
        }

        /// <summary>
        /// Crossfades whatever the sheet is showing. The lyrics arrive a moment after the panel
        /// opens, and swapping "Looking for lyrics…" for the first lines with a hard cut was the
        /// other thing that made the open feel like a jump rather than a glide.
        /// </summary>
        private void FadeLyricsIn()
        {
            var fade = new DoubleAnimation
            {
                From = 0,
                To = 1,
                Duration = TimeSpan.FromMilliseconds(200),
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
            };

            LyricsSheet.BeginAnimation(UIElement.OpacityProperty, fade);
        }

        /// <summary>One centred message instead of lines: no lyrics, or none yet.</summary>
        private void ShowLyricsNote(string text)
        {
            _lyricIndex = -99;
            _lyricsNote = text;
            _lyricLines.Clear();
            _lyricTexts.Clear();
            LyricsStack.Children.Clear();
            LyricsStack.Children.Add(new TextBlock
            {
                Text = text,
                FontSize = LyricFontNormal,
                Height = LyricLineHeight,
                Foreground = MutedText,
                TextAlignment = TextAlignment.Center
            });

            RecentreLyrics(false);
            FadeLyricsIn();
            PushFullScreenLyrics();
        }

        private void ClearLyrics()
        {
            _sheet = null;
            _lyricIndex = -99;
            _lyricsNote = null;
            _lyricLines.Clear();
            _lyricTexts.Clear();
            LyricsStack.Children.Clear();
            LyricsShift.BeginAnimation(TranslateTransform.YProperty, null);
            LyricsShift.Y = 0;
        }

        private void ResetLyrics()
        {
            _trackTitle = string.Empty;
            _trackArtist = string.Empty;
            _lyricsKey = string.Empty;
            _hasRawPosition = false;
            ClearLyrics();
        }

        // ---------- ui events ----------

        private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.LeftButton == MouseButtonState.Pressed)
                DragMove();
        }

        /// <summary>
        /// The wordmark doubles as the compact-bar handle, the same gesture the
        /// slim bar itself uses to come back: one click still drags the window.
        /// </summary>
        private void HeaderWordmark_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ClickCount == 2)
            {
                e.Handled = true;
                SetCompact(true);
                return;
            }

            if (e.LeftButton != MouseButtonState.Pressed) return;

            e.Handled = true;
            try
            {
                DragMove();
            }
            catch (InvalidOperationException)
            {
                // the button came up before the drag started
            }
        }

        private void Tab_Checked(object sender, RoutedEventArgs e)
        {
            if (EqPage == null) return;

            var radio = sender as RadioButton;
            if (radio == null) return;

            EqPage.Visibility = radio == TabEq ? Visibility.Visible : Visibility.Collapsed;
            PresetsPage.Visibility = radio == TabPresets ? Visibility.Visible : Visibility.Collapsed;
            EffectsPage.Visibility = radio == TabEffects ? Visibility.Visible : Visibility.Collapsed;
            SettingsPage.Visibility = radio == TabSettings ? Visibility.Visible : Visibility.Collapsed;

            // the visualiser is drawn above the pages, so the Processing page keeps it in the very
            // place the Equalizer page shows it; the other two pages are flat and want it gone
            SpectrumPanel.Visibility = radio == TabEq || radio == TabEffects
                ? Visibility.Visible
                : Visibility.Collapsed;

            // the panel grows out of the now playing bar on the Equalizer page, so leaving that
            // page folds it away rather than leaving it hanging over another tab
            if (radio != TabEq) SetLyricsOpen(false);

            // Settings has no player: the bar is gone from that page altogether (its space goes to
            // the page, which is what puts the About corner at the bottom of the window), and the
            // lyrics panel it owns must never be reachable from here
            if (NowBar != null)
                NowBar.Visibility = radio == TabSettings ? Visibility.Collapsed : Visibility.Visible;

            // the About line shares the bottom strip with that toast, so it only shows on the page
            // whose corner it is
            if (AboutLine != null)
                AboutLine.Visibility = radio == TabSettings ? Visibility.Visible : Visibility.Collapsed;

            // a confirmation belongs to Settings: leaving the page wipes it at once, so it can
            // never be left fading over another screen
            if (radio != TabSettings && HintLine != null) ClearStatus();

            // the notes have to be measured against a laid-out page, hence the deferred call
            if (radio == TabEffects)
            {
                Dispatcher.BeginInvoke(new Action(AlignProcessingHelp), DispatcherPriority.Loaded);
            }
        }

        /// <summary>
        /// Lines the four processing notes up with their sliders: the first note starts level with
        /// Volume leveling and the rows take the sliders' own pitch, so the two columns read across.
        /// </summary>
        private void AlignProcessingHelp()
        {
            var sliders = new[] { LevelingSlider, MasterGainSlider, FilterQSlider, BalanceSlider };
            var rows = new[] { ProcessingHelpRow1, ProcessingHelpRow2, ProcessingHelpRow3, ProcessingHelpRow4 };

            ProcessingHelpSpacer.Height = 0;
            EffectsPage.UpdateLayout();

            double firstTop = sliders[0].TransformToAncestor(EffectsPage).Transform(new Point(0, 0)).Y;
            double pitch = sliders[1].TransformToAncestor(EffectsPage).Transform(new Point(0, 0)).Y - firstTop;

            if (pitch > 0)
            {
                foreach (var row in rows) row.MinHeight = pitch;
            }

            double spacerTop = ProcessingHelpSpacer.TransformToAncestor(EffectsPage).Transform(new Point(0, 0)).Y;
            double drop = firstTop - spacerTop;
            if (drop > 0) ProcessingHelpSpacer.Height = drop;
        }

        private void Device_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_suppress) return;
            StartEngine();
        }

        private void Preset_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_suppress) return;

            var preset = PresetCombo.SelectedItem as Preset;
            if (preset == null) return;

            SelectPreset(preset);
            ApplyPreset(preset);
        }

        private void PresetList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_suppress) return;

            var preset = PresetList.SelectedItem as Preset;
            if (preset == null) return;

            SelectPreset(preset);
            ApplyPreset(preset);
        }

        private void Tone_ValueChanged(object sender, EventArgs e)
        {
            if (_suppress || Graph == null) return;

            _tone[0] = ClaritySlider.Value;
            _tone[1] = AmbienceSlider.Value;
            _tone[2] = SurroundSlider.Value;
            _tone[3] = DynamicSlider.Value;
            _tone[4] = BassSlider.Value;

            PushTone();
            TouchCustom();
        }

        /// <summary>
        /// Dim Lights: a look-only slider. It pulls the window's filled colours down — the on/off
        /// switch, these effect bars, the band faders and the spectrum — and nothing outside the
        /// window, so the full-screen view keeps its full-brightness colour.
        /// </summary>
        private void DimLights_ValueChanged(object sender, EventArgs e)
            => Theme.DimLights = DimSlider.MaxValue > 0 ? 1 - DimSlider.Value / DimSlider.MaxValue : 0;

        /// <summary>
        /// The few accents the custom controls do not paint themselves: the ⓘ on the effects card,
        /// the lyrics note on the bar and the small "Now playing" caption. The track line beside
        /// that caption keeps its own colours.
        /// </summary>
        private void ApplyDimLights()
        {
            double fade = 1 - Theme.DimLights * 0.6;

            EffectsInfoButton.Opacity = fade;
            LyricsToggle.Opacity = fade;
            // the mark is a rendered bitmap in the palette's colour, so it steps back with the ⓘ
            // rather than through the resource the wordmark beside it uses
            HeaderLogo.Opacity = fade;
            CompactLogo.Opacity = fade;

            if (Application.Current.Resources["ThemeAccentStrong"] is SolidColorBrush accent)
            {
                var ink = new SolidColorBrush(Theme.Dim(accent.Color));
                ink.Freeze();
                NowCaptionRun.Foreground = ink;
            }
        }

        private void Graph_GainsChanged(object sender, EventArgs e)
        {
            if (_suppress || Graph == null) return;
            _engine.Processor.SetBandGains(Graph.Gains);
            TouchCustom();
        }

        private void Leveling_ValueChanged(object sender, EventArgs e)
        {
            if (_suppress || LevelingSlider == null) return;
            _engine.Processor.SetVolumeLeveling(LevelingSlider.Value);
            TouchCustom();
        }

        private void Master_Changed(object sender, EventArgs e)
        {
            if (_suppress || MasterGainSlider == null) return;
            _engine.Processor.SetMasterGainDb(MasterGainSlider.Value);
        }

        // The compact bar's slider is the Windows volume of the default output, so it
        // agrees with the flyout and the volume keys. True until the constructor has
        // put the real level in, which also swallows the value parsed from the XAML.
        private bool _syncingVolume = true;

        private void CompactVolume_Changed(object sender, RoutedEventArgs e)
        {
            if (_suppress || _syncingVolume) return;

            UpdateVolumeColour();
            _engine.SetVolume((float)(CompactVolume.Value / 100.0));
        }

        private void SyncCompactVolume(double percent)
        {
            if (CompactVolume == null) return;

            _syncingVolume = true;
            CompactVolume.Value = Math.Clamp(percent, 0.0, 100.0);
            _syncingVolume = false;

            UpdateVolumeColour();
        }

        /// <summary>
        /// Colours the bar's volume fill by band, the whole bar at a time: green to 70 %, yellow from
        /// 71 to 90 %, red past that — the same thresholds the ladder uses, but one flat colour so the
        /// filled part never shows two.
        /// </summary>
        private void UpdateVolumeColour()
        {
            if (CompactVolume == null) return;

            double level = CompactVolume.Value;
            int band = level <= 70 ? 0 : level <= 90 ? 1 : 2;

            var brush = new SolidColorBrush(Theme.BandColor(band));
            brush.Freeze();
            CompactVolume.Foreground = brush;
        }

        private static string VolumeText(double percent)
            => "Volume " + Math.Round(percent).ToString("F0") + "%";

        /// <summary>
        /// The header power switch bypasses the whole chain: the processor returns the input
        /// untouched while its Enabled flag is false, so this is a true off. It also takes the
        /// equaliser out of the Windows audio path — the speakers are made the default device
        /// again while it is off, and the cable is put back when it is switched on — so a switched
        /// off app is not still standing between Windows and the speakers.
        /// </summary>
        private void Power_Toggled(object sender, EventArgs e)
        {
            bool on = PowerToggle.IsOn;
            _engine.Processor.Enabled = on;
            _settings.Enabled = on;
            _settings.Save();
            UpdatePowerTip();

            if (!on)
            {
                _routingBeforePowerOff = _routing;
                if (!_routing) return;

                string speakers = _engine.GetRenderName(_physicalDefaultId);
                StopRouting();

                // StopRouting says the routing stopped; switching the whole app off deserves its
                // own line, and the device Windows is playing to is the useful half of it
                ShowStatus(string.IsNullOrEmpty(speakers)
                    ? "Equaliser off \u2014 Windows has its own output back."
                    : "Equaliser off \u2014 Windows is playing straight to \u201c" + speakers + "\u201d.");
                return;
            }

            // back on: the cable goes back in if that is how the app was set up
            if (!_routingBeforePowerOff) return;
            _routingBeforePowerOff = false;
            RouteThroughCable();
        }

        private void UpdatePowerTip()
            => PowerToggle.ToolTip = PowerToggle.IsOn ? "Equaliser on" : "Equaliser bypassed";

        // ---------- start with Windows ----------

        // the installer writes this same entry; the checkbox reads and rewrites it
        private const string RunKeyPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
        private const string RunValueName = "Aviqualizer";

        private void StartWithWindows_Changed(object sender, RoutedEventArgs e)
        {
            if (_suppress) return;
            ApplyStartWithWindows(StartWithWindowsCheck.IsChecked == true);
        }

        private static bool StartsWithWindows()
        {
            try
            {
                using RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath);
                return key?.GetValue(RunValueName) is string entry && entry.Length > 0;
            }
            catch
            {
                return false;
            }
        }

        private void ApplyStartWithWindows(bool on)
        {
            try
            {
                using RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, true);
                if (key == null) return;

                if (on)
                {
                    string exe = Environment.ProcessPath;
                    if (string.IsNullOrEmpty(exe)) return;

                    // --tray: come up in the notification area instead of the window
                    key.SetValue(RunValueName, "\"" + exe + "\" --tray");
                    ShowStatus("Aviqualizer will start with Windows, in the tray.");
                }
                else
                {
                    key.DeleteValue(RunValueName, false);
                    ShowStatus("Aviqualizer will no longer start with Windows.");
                }
            }
            catch
            {
                ShowStatus("Could not change the Windows startup entry.");
            }
        }

        private void FilterQ_Changed(object sender, EventArgs e)
        {
            if (_suppress || FilterQSlider == null) return;
            _engine.Processor.SetFilterQ(FilterQSlider.Value);
        }

        private void Balance_Changed(object sender, EventArgs e)
        {
            if (_suppress || BalanceSlider == null) return;
            _engine.Processor.SetBalanceDb(BalanceSlider.Value);
        }

        private void Reset_Click(object sender, RoutedEventArgs e)
        {
            _suppress = true;
            Graph.SetGains(new double[AudioProcessor.BandCount]);
            for (int i = 0; i < _tone.Length; i++) _tone[i] = 0;
            SyncToneSliders();
            _suppress = false;

            PushTone();
            TouchCustom();
            ShowStatus("All bands and effects reset.");
        }

        /// <summary>
        /// Slides the slider help over the band curve and back out again. The sheet sits in the
        /// curve's column (which clips it) and starts off that column's left edge, so it reads as
        /// a wide panel riding out from behind the effects card while the sliders stay put.
        /// </summary>
        private void EffectsInfo_Click(object sender, RoutedEventArgs e)
        {
            _effectsHelpOpen = !_effectsHelpOpen;

            if (_effectsHelpOpen)
            {
                // square the card's right side so card and sheet read as one panel while open. The
                // dropped right border would hand the content one extra pixel, so the right padding
                // takes it back: the sliders and their values must not move when the sheet opens.
                EffectsCard.CornerRadius = new CornerRadius(3, 0, 0, 3);
                EffectsCard.BorderThickness = new Thickness(1, 1, 0, 1);
                EffectsCard.Padding = new Thickness(16, 12, 17, 10);
                EffectsCard.SetResourceReference(Border.BackgroundProperty, "ThemePanel");

                EffectsHelpPanel.Visibility = Visibility.Visible;
                EffectsHelpPanel.UpdateLayout();
                AlignEffectsHelp();
                EffectsHelpScroll.ScrollToTop();
                EffectsHelpShift.X = -EffectsHelpPanel.ActualWidth;

                EffectsHelpScroll.BeginAnimation(OpacityProperty, null);
                EffectsHelpScroll.Opacity = 0;
            }

            var slide = new DoubleAnimation
            {
                To = _effectsHelpOpen ? 0 : -EffectsHelpPanel.ActualWidth,
                Duration = TimeSpan.FromMilliseconds(_effectsHelpOpen ? 210 : 190),
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut }
            };

            // the words ride with the sheet, so while it is moving the clip slices letters off at
            // its edge. Fade them in only after the panel has landed (and out before it leaves),
            // so nothing is ever read half-cut.
            var fade = new DoubleAnimation
            {
                To = _effectsHelpOpen ? 1 : 0,
                BeginTime = TimeSpan.FromMilliseconds(_effectsHelpOpen ? 200 : 0),
                Duration = TimeSpan.FromMilliseconds(_effectsHelpOpen ? 150 : 90),
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
            };

            EffectsHelpScroll.BeginAnimation(OpacityProperty, fade);

            bool closing = !_effectsHelpOpen;
            slide.Completed += (_, __) =>
            {
                if (!closing || _effectsHelpOpen) return;

                EffectsCard.CornerRadius = new CornerRadius(3);
                EffectsCard.BorderThickness = new Thickness(1);
                EffectsCard.Padding = new Thickness(16, 12, 16, 10);
                EffectsCard.SetResourceReference(Border.BackgroundProperty, "ThemePanelSoft");

                EffectsHelpPanel.Visibility = Visibility.Collapsed;
                EffectsHelpShift.BeginAnimation(TranslateTransform.XProperty, null);
                EffectsHelpShift.X = 0;
                EffectsHelpScroll.BeginAnimation(OpacityProperty, null);
                EffectsHelpScroll.Opacity = 1;
            };

            EffectsHelpShift.BeginAnimation(TranslateTransform.XProperty, slide);
        }

        /// <summary>
        /// Puts each explanation on its slider's row: the first heading starts level with the
        /// Clarity slider and the rows take the sliders' own pitch, so the two columns read across.
        /// Measured at open time, so it holds whatever height the window has.
        /// </summary>
        private void AlignEffectsHelp()
        {
            var sliders = new[]
            {
                ClaritySlider, AmbienceSlider, SurroundSlider, DynamicSlider, BassSlider, DimSlider
            };
            var rows = new[]
            {
                EffectsHelpRow1, EffectsHelpRow2, EffectsHelpRow3, EffectsHelpRow4, EffectsHelpRow5,
                EffectsHelpRow6
            };

            EffectsHelpSpacer.Height = 0;
            EffectsHelpPanel.UpdateLayout();

            // both columns hang off EqLower; the sheet is not an ancestor of the sliders
            double firstRow = sliders[0].TransformToAncestor(EqLower).Transform(new Point(0, 0)).Y;
            double secondRow = sliders[1].TransformToAncestor(EqLower).Transform(new Point(0, 0)).Y;

            // the label sits a few pixels down inside its row, so the first explanation hangs off
            // that same line rather than the row's top edge. The pitch is the sliders' own spacing,
            // measured without that offset, or every row would sit a little higher than its label.
            double firstTop = firstRow + Controls.ToneSlider.LabelTop;
            double pitch = secondRow - firstRow;

            if (pitch > 0)
            {
                foreach (var row in rows) row.MinHeight = pitch;
            }

            double spacerTop = EffectsHelpSpacer.TransformToAncestor(EqLower).Transform(new Point(0, 0)).Y;
            double drop = firstTop - spacerTop;
            if (drop > 0) EffectsHelpSpacer.Height = drop;
        }

        /// <summary>
        /// The effects card's mark: the five effects and the curve go back to the General preset,
        /// and the preset list follows it, so the app is left on General rather than on Custom. The
        /// processing sliders are the other mark's to reset and are not touched here.
        /// </summary>
        private void ResetEffects_Click(object sender, RoutedEventArgs e)
        {
            Preset general = _presets.FirstOrDefault(p => p.Name == "General");

            _suppress = true;

            if (general != null)
            {
                Graph.SetGains(general.Gains ?? new double[AudioProcessor.BandCount]);
                _tone[0] = general.Clarity;
                _tone[1] = general.Ambience;
                _tone[2] = general.Surround;
                _tone[3] = general.DynamicBoost;
                _tone[4] = general.BassBoost;
            }
            else
            {
                Graph.SetGains(new double[AudioProcessor.BandCount]);
                for (int i = 0; i < _tone.Length; i++) _tone[i] = 0;
            }

            SyncToneSliders();
            _suppress = false;

            PushTone();

            if (general != null)
            {
                SelectPreset(general);
                CurrentPresetText.Text = "Current: " + general.Name;
            }

            ShowNotice("Reset Effects & Preset back to General");
        }

        /// <summary>
        /// The processing card's mark: these four sliders and nothing else. The effects, the curve
        /// and the preset the app is on are left exactly as they are.
        /// </summary>
        private void ResetProcessing_Click(object sender, RoutedEventArgs e)
        {
            _suppress = true;
            LevelingSlider.SetValueSilent(0);
            MasterGainSlider.SetValueSilent(0);
            FilterQSlider.SetValueSilent(1);
            BalanceSlider.SetValueSilent(0);
            _suppress = false;

            PushTone();
            ShowNotice("Processing sliders reset");
        }

        private void SavePreset_Click(object sender, RoutedEventArgs e)
        {
            var current = PresetCombo.SelectedItem as Preset;
            var dialog = new Controls.NameDialog("Save preset",
                current != null && !current.Name.Equals(CustomPresetName, StringComparison.OrdinalIgnoreCase)
                    ? current.Name
                    : "My preset") { Owner = this };
            if (dialog.ShowDialog() != true) return;

            string name = dialog.Value;
            if (string.IsNullOrWhiteSpace(name)) return;

            Preset target = _presets.FirstOrDefault(p => p.IsUser &&
                p.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

            if (target == null)
            {
                target = new Preset { IsUser = true };
                _presets.Add(target);
            }

            target.Name = name;
            target.Description = "Custom preset";
            target.Gains = (double[])Graph.Gains.Clone();
            target.Clarity = _tone[0];
            target.Ambience = _tone[1];
            target.Surround = _tone[2];
            target.DynamicBoost = _tone[3];
            target.BassBoost = _tone[4];
            target.VolumeLeveling = LevelingSlider.Value;

            try
            {
                PresetStore.Save(_presets.Where(p => p.IsUser));
            }
            catch (Exception ex)
            {
                ShowStatus("Could not save preset: " + ex.Message);
                return;
            }

            _suppress = true;
            RebuildPresetLists();
            _suppress = false;

            SelectPreset(target);
            CurrentPresetText.Text = "Current: " + name;
            ShowStatus("Saved preset \u201c" + name + "\u201d.");
        }

        private void LoadPreset_Click(object sender, RoutedEventArgs e)
        {
            var preset = (PresetList.SelectedItem as Preset) ?? (PresetCombo.SelectedItem as Preset);
            if (preset == null) return;

            SelectPreset(preset);
            ApplyPreset(preset);
            ShowStatus("Loaded preset \u201c" + preset.Name + "\u201d.");
        }

        private void DeletePreset_Click(object sender, RoutedEventArgs e)
        {
            var preset = (PresetList.SelectedItem as Preset) ?? (PresetCombo.SelectedItem as Preset);
            if (preset == null) return;

            if (!preset.IsUser)
            {
                ShowStatus("Built-in presets cannot be deleted.");
                return;
            }

            _presets.Remove(preset);
            if (ReferenceEquals(preset, _customPreset)) _customPreset = null;

            try
            {
                PresetStore.Save(_presets.Where(p => p.IsUser));
            }
            catch (Exception ex)
            {
                ShowStatus("Could not update presets: " + ex.Message);
                return;
            }

            _suppress = true;
            RebuildPresetLists();
            _suppress = false;

            ApplyPreset(_presets[0]);
            SelectPreset(_presets[0]);
            ShowStatus("Deleted preset \u201c" + preset.Name + "\u201d.");
        }

        /// <summary>
        /// The routing switch: ticking the box hands Windows to the cable, unticking it gives the
        /// speakers back. A tick that cannot be honoured is put back, so the box never claims a
        /// routing that is not there.
        /// </summary>
        private void RouteCheck_Changed(object sender, RoutedEventArgs e)
        {
            if (_updatingRoute) return;

            if (RouteCheck.IsChecked == true) RouteThroughCable();
            else StopRouting();
        }

        private void RouteThroughCable()
        {
            (string Id, string Name)? cable = _engine.FindRoutableCable();

            if (cable == null)
            {
                MessageBox.Show(this,
                    "No virtual audio cable was found on this PC.\n\n"
                    + "Windows will not let a normal application intercept the output of every "
                    + "other app, so the equaliser needs a cable to sit in the path:\n\n"
                    + "1. Install VB-CABLE (free) from vb-audio.com/Cable.\n"
                    + "2. Come back here and press \u201cRoute through cable\u201d.\n\n"
                    + "Aviqualizer then makes \u201cCABLE Input\u201d the Windows default, "
                    + "captures \u201cCABLE Output\u201d, equalises it and plays the result to "
                    + "your speakers.",
                    "Route system audio", MessageBoxButton.OK, MessageBoxImage.Information);
                CancelRouteTick();
                return;
            }

            // Keep rendering to the device already selected. The VB-CABLE installer
            // can leave a cable as the Windows default, so the default is no guide here.
            string physical = null;
            if (DeviceCombo.SelectedItem is DeviceItem selected && !VirtualCable.IsVirtual(selected.Name))
                physical = selected.Id;

            if (physical == null)
            {
                string defaultId = _engine.GetDefaultRenderId();
                foreach ((string id, string name) in _engine.GetRenderDevices())
                {
                    if (VirtualCable.IsVirtual(name)) continue;
                    if (id == defaultId)
                    {
                        physical = id;
                        break;
                    }

                    physical ??= id;
                }
            }

            if (physical == null)
            {
                MessageBox.Show(this,
                    "No physical output device is available to play through.",
                    "Route system audio", MessageBoxButton.OK, MessageBoxImage.Warning);
                CancelRouteTick();
                return;
            }

            if (!DefaultDevice.Set(cable.Value.Id))
            {
                MessageBox.Show(this,
                    "Windows refused the default device change. Set \u201c" + cable.Value.Name
                    + "\u201d as the default playback device in the Windows sound settings instead.",
                    "Route system audio", MessageBoxButton.OK, MessageBoxImage.Warning);
                CancelRouteTick();
                return;
            }

            _routing = true;
            _physicalDefaultId = physical;
            _pendingTargetId = physical;
            RefreshDevices();
            ShowStatus("System audio is routed through \u201c" + cable.Value.Name + "\u201d.");
        }

        /// <summary>
        /// Puts the tick back after a routing attempt that could not be carried out. The guard
        /// stops the undoing from being read as a fresh "stop routing" click.
        /// </summary>
        private void CancelRouteTick()
        {
            _updatingRoute = true;
            RouteCheck.IsChecked = false;
            _updatingRoute = false;
        }

        private void StopRouting()
        {
            RestoreDefaultDevice();
            _pendingTargetId = _engine.GetDefaultRenderId();
            RefreshDevices();
            ShowStatus("System audio routing stopped.");
        }

        /// <summary>Hands Windows back the device that was default before routing.</summary>
        private void RestoreDefaultDevice()
        {
            if (!_routing) return;

            _routing = false;

            // the device that was default before routing took over. If that spot was never
            // recorded, the one the output box points at is the same thing: the speakers the user
            // chose to listen through.
            string restore = _physicalDefaultId;
            if (string.IsNullOrEmpty(restore)
                && DeviceCombo.SelectedItem is DeviceItem item
                && !VirtualCable.IsVirtual(item.Name))
            {
                restore = item.Id;
            }

            if (!string.IsNullOrEmpty(restore))
                DefaultDevice.Set(restore);

            _physicalDefaultId = null;
        }

        private void UpdateRoutingUi()
        {
            if (RoutingText == null || RouteCheck == null) return;

            // the tick follows whatever the routing is doing, including the auto-route at start and
            // a cable that Windows was already pointing at
            _updatingRoute = true;
            RouteCheck.IsChecked = _routing;
            _updatingRoute = false;

            // A routed app needs no sentence here: the Source and Output lines underneath say it.
            if (_engine.IsVirtualRoute)
            {
                RoutingText.Text = string.Empty;
                RoutingText.Visibility = Visibility.Collapsed;
            }
            else if (_routing)
            {
                RoutingText.Text = "\u26a0 The cable is the Windows default, but its recording side "
                    + "was not found. Reinstall VB-CABLE, then press Stop routing and "
                    + "Route through cable again.";
                RoutingText.Foreground = MutedText;
                RoutingText.Visibility = Visibility.Visible;
            }
            else
            {
                RoutingText.Text = "Not routed: Aviqualizer taps \u201c" + _engine.SourceName
                    + "\u201d with WASAPI loopback while the original audio keeps playing, so the "
                    + "processed copy is layered on top of the untouched signal.";
                RoutingText.Foreground = MutedText;
                RoutingText.Visibility = Visibility.Visible;
            }
        }

        // where the update check looks: the public release list of this very repository
        private const string UpdateApi = "https://api.github.com/repos/Weravi/Aviqualizer/releases/latest";

        // set once a newer release is known; the button then installs instead of re-checking
        private string _updateUrl;

        private string _updateVersion;

        private async void Update_Click(object sender, RoutedEventArgs e)
        {
            if (!string.IsNullOrEmpty(_updateUrl))
            {
                await InstallUpdateAsync();
                return;
            }

            UpdateButton.IsEnabled = false;
            UpdateButton.Content = "Checking\u2026";
            ShowStatus("Asking GitHub for the newest release\u2026");
            try
            {
                using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(12) };
                http.DefaultRequestHeaders.UserAgent.ParseAdd("Aviqualizer/1.0 (Windows desktop equaliser)");
                http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");

                string json = await http.GetStringAsync(UpdateApi);
                using var doc = JsonDocument.Parse(json);
                var release = doc.RootElement;

                string tag = release.TryGetProperty("tag_name", out var tagValue) ? tagValue.GetString() : null;
                string bare = (tag ?? string.Empty).TrimStart('v', 'V');
                Version current = typeof(MainWindow).Assembly.GetName().Version ?? new Version(1, 0);

                if (!Version.TryParse(bare, out var latest))
                {
                    ShowStatus("Could not read the newest version from GitHub.");
                    return;
                }

                // a tag is two parts ("v1.1"), the assembly version three, so line them up
                latest = new Version(latest.Major, latest.Minor, Math.Max(latest.Build, 0));

                if (latest <= current)
                {
                    ShowStatus("You are up to date \u2014 " + current.ToString(3) + " is the newest version.");
                    return;
                }

                // prefer the setup EXE attached to the release, fall back to the release page
                string url = null;
                if (release.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
                {
                    foreach (var asset in assets.EnumerateArray())
                    {
                        string name = asset.TryGetProperty("name", out var assetName) ? assetName.GetString() : null;
                        if (name != null && name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
                            && asset.TryGetProperty("browser_download_url", out var download))
                        {
                            url = download.GetString();
                            break;
                        }
                    }
                }

                if (string.IsNullOrEmpty(url) && release.TryGetProperty("html_url", out var page))
                    url = page.GetString();

                _updateUrl = url;
                _updateVersion = latest.ToString(3);

                // the check button turns into the offer itself: green like the Equalizer tab, and
                // the button keeps its one fixed size, so nothing on the page moves
                UpdateButton.Content = "Install new update";
                UpdateButton.Style = (Style)FindResource("InstallButton");
                ShowStatus("Version " + _updateVersion + " is available \u2014 press Install new update when you want it.");
            }
            catch (Exception ex)
            {
                ShowStatus("Could not check for updates: " + ex.Message);
            }
            finally
            {
                UpdateButton.IsEnabled = true;
                if (Equals(UpdateButton.Content, "Checking\u2026"))
                    UpdateButton.Content = "Check for updates";
            }
        }

        /// <summary>
        /// The green Install button: asks first, then fetches the release's own setup and lets it do
        /// the work. Saying no leaves the app exactly as it is; saying yes closes the window because
        /// the installer replaces the files this process has open, and reopens it when it is done.
        /// </summary>
        private async Task InstallUpdateAsync()
        {
            string current = typeof(MainWindow).Assembly.GetName().Version?.ToString(3) ?? "1.0.0";
            bool isSetup = _updateUrl.EndsWith(".exe", StringComparison.OrdinalIgnoreCase);

            // the app's own question rather than a Windows box: same plate, heading and buttons
            // as the save-preset dialog, so it belongs to the window it is asked over
            var question = new Controls.ConfirmDialog("Install update",
                "Install Aviqualizer " + _updateVersion + " now?",
                "Aviqualizer closes while the setup runs, then opens again on the new version. "
                + "Cancel keeps you on " + current + ".",
                "Install") { Owner = this };

            if (question.ShowDialog() != true) return;

            if (!isSetup)
            {
                try
                {
                    Process.Start(new ProcessStartInfo(_updateUrl) { UseShellExecute = true });
                    ShowStatus("Opened the release page in your browser.");
                }
                catch (Exception ex)
                {
                    ShowStatus("Could not open the browser: " + ex.Message);
                }
                return;
            }

            UpdateButton.IsEnabled = false;
            ShowStatus(DownloadLine(null));

            try
            {
                string file = Path.Combine(Path.GetTempPath(),
                    "AviqualizerSetup-" + _updateVersion + ".exe");

                using (var http = new HttpClient { Timeout = TimeSpan.FromMinutes(5) })
                {
                    http.DefaultRequestHeaders.UserAgent.ParseAdd("Aviqualizer/1.0 (Windows desktop equaliser)");

                    // read the body as it arrives, so the line can count it out; the byte
                    // array the old call returned only existed once the download was over
                    using HttpResponseMessage response = await http.GetAsync(
                        _updateUrl, HttpCompletionOption.ResponseHeadersRead);
                    response.EnsureSuccessStatusCode();

                    long total = response.Content.Headers.ContentLength ?? 0;

                    using Stream source = await response.Content.ReadAsStreamAsync();
                    using (FileStream target = new FileStream(file, FileMode.Create,
                        FileAccess.Write, FileShare.None, 81920, useAsync: true))
                    {
                        byte[] buffer = new byte[81920];
                        long received = 0;
                        DateTime next = DateTime.UtcNow;
                        int read;

                        while ((read = await source.ReadAsync(buffer, 0, buffer.Length)) > 0)
                        {
                            await target.WriteAsync(buffer, 0, read);
                            received += read;

                            // a few repaints a second read as smooth; one per chunk is wasteful
                            if (DateTime.UtcNow < next) continue;
                            next = DateTime.UtcNow.AddMilliseconds(120);

                            ShowStatus(DownloadLine(total > 0
                                ? (int)(received * 100 / total)
                                : (int?)null));
                        }
                    }
                }

                // the setup stops a running copy itself, but this one has to let go of its own DLLs
                ShowStatus("Starting the setup \u2014 Aviqualizer closes for a moment.");

                // say which way the start-with-Windows entry should end up, rather than leaving it
                // to the setup's default: an update keeps what the user chose, and a fresh install
                // (no entry yet) writes the one the setup ticks by default
                string autoStart = StartsWithWindows() ? " /autostart" : " /noautostart";

                Process.Start(new ProcessStartInfo(file)
                {
                    Arguments = "/install \"" + AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar)
                        + "\" /silent /launch" + autoStart,
                    UseShellExecute = true
                });

                Application.Current.Shutdown();
            }
            catch (Exception ex)
            {
                UpdateButton.IsEnabled = true;
                ShowStatus("Could not install the update: " + ex.Message);
            }
        }

        /// <summary>
        /// The line under the window while the setup is on its way: which release, where from,
        /// and — once the server says how big it is — how much of it has landed.
        /// </summary>
        private string DownloadLine(int? percent)
        {
            string line = "Downloading newest version " + _updateVersion + " from GitHub\u2026";

            return percent is int p
                ? line + " " + Math.Clamp(p, 0, 100) + "%"
                : line;
        }

        /// <summary>The tip jar's address, opened by the Donate button on the Settings page.</summary>
        private const string KofiPage = "https://ko-fi.com/javi8";

        private void Kofi_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                Process.Start(new ProcessStartInfo(KofiPage)
                {
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                ShowStatus("Could not open the browser: " + ex.Message);
            }
        }

        private void GetCable_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                Process.Start(new ProcessStartInfo("https://vb-audio.com/Cable/")
                {
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                ShowStatus("Could not open the browser: " + ex.Message);
            }
        }

        /// <summary>
        /// The ⓘ beside the Audio routing heading folds the help sheet open under that heading and
        /// folds it away again: the text lives in the page (RoutingHelpPanel), so nothing pops up
        /// over the UI and the page's own colours paint it.
        /// </summary>
        private void RoutingHelp_Click(object sender, RoutedEventArgs e)
        {
            RoutingHelpPanel.Visibility = RoutingHelpPanel.Visibility == Visibility.Visible
                ? Visibility.Collapsed
                : Visibility.Visible;
        }

        /// <summary>
        /// A click anywhere but the routing help sheet folds it away, so the settings come back
        /// without hunting for the ⓘ. Clicks on the ⓘ itself are left to the button, which is what
        /// keeps it a toggle; the sheet's own clicks are left alone so its text can be selected.
        /// </summary>
        private void MainWindow_PreviewMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (RoutingHelpPanel.Visibility != Visibility.Visible) return;
            if (e.OriginalSource is not DependencyObject source) return;

            for (DependencyObject node = source; node != null && node is not Window; node = ParentNode(node))
            {
                if (node == RoutingHelpPanel || node == RoutingInfoButton) return;
            }

            RoutingHelpPanel.Visibility = Visibility.Collapsed;
        }

        /// <summary>
        /// Double-click the visualiser to spread it over the effects column and the
        /// faders; double-click again to bring them back.
        /// </summary>
        private void SpectrumPanel_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ClickCount != 2) return;

            // the spread gesture belongs to the Equalizer page: it grows over the cards there, and
            // the Processing page has nothing underneath to hand back
            if (EqPage.Visibility != Visibility.Visible) return;

            SetSpectrumExpanded(!_spectrumExpanded);
            e.Handled = true;
        }

        /// <summary>
        /// Right-click the visualiser for the full-screen spectrum: the bars across the top
        /// half of the screen, mirrored and faded in the bottom half, with no stereo dots,
        /// no labels and no unlit blocks.
        /// </summary>
        private void SpectrumPanel_MouseRightButtonDown(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;

            if (_fullSpectrum != null)
            {
                _fullSpectrum.Activate();
                return;
            }

            var full = new FullSpectrumWindow(Spectrum.Retro,
                _settings.FullScreenNowPlaying, _settings.FullScreenLyrics);
            // the wall keeps the lyric clock running by itself: folded away, the panel stops the
            // timer, and the wall would then sit on the line it opened with
            full.Closed += (_, __) =>
            {
                _fullSpectrum = null;
                UpdateLyricTimer();
            };
            _fullSpectrum = full;
            UpdateLyricTimer();

            // the first frame is drawn from the live bars, so the window opens already full
            if (_engine.Spectrum != null)
                full.SetStereo(_engine.Spectrum.SnapshotLeft(), _engine.Spectrum.SnapshotRight());

            // the wall shows the words too, so lyrics are fetched from now on even if the
            // panel in the window was never opened this session
            _lyricsWanted = true;
            if ((_sheet == null || _sheet.Lines.Count == 0) && _lyricsKey.Length > 0)
                _ = LoadLyricsAsync(_lyricsKey, _trackTitle, _trackArtist, _trackDuration);

            PushFullScreenTrack();
            PushFullScreenLyrics();

            full.Show();
            full.Activate();
        }

        private void SetSpectrumExpanded(bool expanded)
        {
            // the grown visualiser is the point of the gesture: fold the lyrics panel back
            // into the bar first, so the spectrum takes the page instead of sitting behind it.
            // Its state is remembered so the collapse can put the panel back out again.
            // the lyric sheet already folds the two cards away, so they must stay folded: bringing
            // them back for a moment only to hide them again is what showed them during the gap
            bool cardsWereUp = EqLower.Visibility == Visibility.Visible;
            if (expanded)
            {
                _lyricsBeforeSpectrum = _lyricsOpen;
                _lyricsAfterSpectrum = false;
                // it is the visualiser's turn now, so a closed sheet must not ask for the page back
                _spectrumAfterLyrics = false;
                if (_lyricsOpen) SetLyricsOpen(false, restoreCards: false);
            }

            _spectrumExpanded = expanded;
            int token = ++_spectrumAnimation;

            // the sheet comes back as the visualiser folds away, not after it: both run on the same
            // clock, so the page is never left with neither of them on it. The cards are laid out
            // here - invisible - because their height is what sizes the fold-out.
            bool lyricsBack = !expanded && (_lyricsBeforeSpectrum || _lyricsAfterSpectrum);
            if (lyricsBack)
            {
                _lyricsBeforeSpectrum = false;
                _lyricsAfterSpectrum = false;
                EqLower.Visibility = Visibility.Visible;
                EqLower.Opacity = 0;
                EqLower.UpdateLayout();
            }

            // the frequency scale belongs to the spread view, where the faders and their
            // labels are covered. It is dropped only once the card has folded back, so the
            // bars do not jump while their ground is still the whole page.
            if (expanded)
            {
                Spectrum.ShowAxis = true;
            }

            // The card is a child of the body now, above the pages, so its resting height is its
            // own 100 px rather than the visualiser row minus a margin; the page area is the
            // body's first row. Growing the real height (instead of scaling) lets the bars
            // re-render at the right block size.
            const double normal = 100;
            double top = SpectrumPanel.TranslatePoint(new Point(0, 0), BodyGrid).Y;
            double full = Math.Max(normal, BodyGrid.RowDefinitions[0].ActualHeight - top);

            Panel.SetZIndex(SpectrumPanel, 2);
            EqLower.Visibility = Visibility.Visible;
            EqLower.BeginAnimation(UIElement.OpacityProperty, null);
            // growing over cards that the sheet had already folded away: they stay invisible
            EqLower.Opacity = expanded && cardsWereUp ? 1 : 0;

            var grow = new DoubleAnimation
            {
                To = expanded ? full : normal,
                Duration = TimeSpan.FromMilliseconds(260),
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut }
            };

            var fade = new DoubleAnimation
            {
                // cards stay out of sight while the sheet is rising over them
                To = expanded || lyricsBack ? 0 : 1,
                BeginTime = expanded ? TimeSpan.Zero : TimeSpan.FromMilliseconds(40),
                Duration = TimeSpan.FromMilliseconds(expanded ? 180 : 220),
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut }
            };

            grow.Completed += (_, __) =>
            {
                if (token != _spectrumAnimation) return;

                SpectrumPanel.BeginAnimation(FrameworkElement.HeightProperty, null);
                SpectrumPanel.Height = expanded ? full : normal;

                // with the sheet rising over them the cards are left to its own animation, which
                // folds them away when the sheet lands
                if (!lyricsBack)
                {
                    EqLower.BeginAnimation(UIElement.OpacityProperty, null);
                    EqLower.Opacity = expanded ? 0 : 1;
                    EqLower.Visibility = expanded ? Visibility.Collapsed : Visibility.Visible;
                }

                if (!expanded)
                {
                    Spectrum.ShowAxis = false;
                }
                Panel.SetZIndex(SpectrumPanel, expanded ? 2 : 0);

            };

            SpectrumPanel.BeginAnimation(FrameworkElement.HeightProperty, grow);
            if (!lyricsBack) EqLower.BeginAnimation(UIElement.OpacityProperty, fade);

            // started last, and on the same frame as the visualiser's fold, so the two animations
            // run together rather than one after the other
            if (lyricsBack) SetLyricsOpen(true);
        }

        /// <summary>
        /// Steps the Equalizer page's accent-coloured parts back while either bar has its menu down,
        /// so the open list and the chrome around it are the bright things on screen.
        /// </summary>
        private void ComboMenu_Opened(object sender, EventArgs e) => FadeMenuDim(true);

        private void ComboMenu_Closed(object sender, EventArgs e) => FadeMenuDim(false);

        private void FadeMenuDim(bool dim)
        {
            // only the accent-coloured furniture of the Equalizer page steps back while a bar's
            // menu is down: the spectrum blocks, the band curve's bars, the effects sliders and
            // their info mark. Plates, rims, labels and every other page stay exactly as they are,
            // and it is the same list in every palette (each one draws these in its own accent).
            UIElement[] targets =
            {
                Spectrum, Graph, EffectsInfoButton,
                ClaritySlider, AmbienceSlider, SurroundSlider, DynamicSlider, BassSlider
            };

            foreach (UIElement target in targets)
            {
                if (target == null) continue;

                var fade = new DoubleAnimation
                {
                    To = dim ? 0.55 : 1,
                    Duration = TimeSpan.FromMilliseconds(dim ? 110 : 170),
                    EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
                };

                UIElement local = target;
                if (!dim)
                {
                    fade.Completed += (_, __) =>
                    {
                        local.BeginAnimation(OpacityProperty, null);
                        local.Opacity = 1;
                    };
                }

                target.BeginAnimation(OpacityProperty, fade);
            }
        }

        private void Min_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

        // ---------- compact bar ----------

        private void Collapse_Click(object sender, RoutedEventArgs e) => SetCompact(true);


        /// <summary>
        /// Shrinks to the slim bar. It parks against the top edge of the work area
        /// and stays above other windows, so the equaliser is reachable without the
        /// full window; the expanded size and position are restored on the way back.
        /// </summary>
        private void SetCompact(bool compact)
        {
            if (_compact == compact) return;

            if (compact)
            {
                if (WindowState != WindowState.Normal) WindowState = WindowState.Normal;

                _expandedBounds = new Rect(Left, Top, ActualWidth, ActualHeight);
                _expandedTopmost = Topmost;

                _compact = true;
                FullLayout.Visibility = Visibility.Collapsed;
                CornerLip.Visibility = Visibility.Collapsed;
                CompactLayout.Visibility = Visibility.Visible;

                // the bar opens on the screen the window is on, wearing that screen's own length
                // and spot; started straight into the tray, it reopens on the screen it was left on
                CompactSpot spot = FindCompactSpot(MonitorKey());
                if (spot == null && _reopeningCompact) spot = LastCompactSpot();

                // started straight into the tray, the window was never laid out, so fall back
                // to the width the XAML asked for rather than collapsing to nothing
                double expandedWidth = _expandedBounds.Width > 1 ? _expandedBounds.Width : Width;
                if (expandedWidth < 1) expandedWidth = 1180;

                Rect work = MonitorWorkArea();
                Height = CompactHeight;

                if (spot != null)
                {
                    // a little longer than the full window, so a long track title fits whole - that
                    // length was worked out on this screen and kept with it, but a length from a
                    // screen that has since been resized still has to fit the one it lands on
                    Width = spot.Width > 1
                        ? Math.Min(spot.Width, work.Width - 16)
                        : Math.Min(expandedWidth + 160, work.Width - 16);
                    Left = spot.Left;
                    Top = spot.Top;
                }
                else if (_settings.CompactLeft is double savedLeft && _settings.CompactTop is double savedTop
                    && !double.IsNaN(savedLeft) && !double.IsNaN(savedTop)
                    && work.Contains(savedLeft, savedTop))
                {
                    // a spot from a build that kept one for the whole desktop: still good on this
                    // screen, and filed under it from here on
                    Width = Math.Min(expandedWidth + 160, work.Width - 16);
                    Left = savedLeft;
                    Top = savedTop;
                }
                else
                {
                    // first time on this screen: centred on its top edge
                    Width = Math.Min(expandedWidth + 160, work.Width - 16);
                    Left = work.Left + (work.Width - Width) / 2;
                    Top = work.Top;
                }

                // a spot filed under a screen that has since been unplugged cannot be reached, so the
                // bar comes back to this screen's edge instead of sitting off the desktop
                var desktop = new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop,
                    SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);

                if (!desktop.IntersectsWith(new Rect(Left, Top, Width, CompactHeight)))
                {
                    Left = work.Left + (work.Width - Width) / 2;
                    Top = work.Top;
                }

                Topmost = true;
                SetWindowRounding(false);

                // the bar is pulled wider by its left and right edges, never by its ends: the strip
                // is only 23 px tall, and a top or bottom grab would leave nothing to drag it by. The
                // words take the extra room; the spectrum keeps its length.
                MinWidth = 1000;
                ResizeMode = ResizeMode.CanResize;
                if (WindowChrome.GetWindowChrome(this) is WindowChrome chrome)
                    chrome.ResizeBorderThickness = new Thickness(7, 0, 7, 0);

                _settings.Compact = true;

                // the same clamp a drag gets: a spot from a screen that is no longer there - or a
                // resolution that has changed under it - cannot leave the bar hanging off the edge
                SnapCompactBar();

                // the bar's lyric line is only kept up to date while the bar is out
                if (_compactLyric)
                {
                    if (_sheet == null && _lyricsKey.Length > 0)
                        _ = LoadLyricsAsync(_lyricsKey, _trackTitle, _trackArtist, _trackDuration);

                    _compactLyricSheet = null;
                    _compactLyricSung = -99;
                    UpdateCompactLyric();
                }

                // the bar reads the clock from the same timer the panel and the wall use
                UpdateLyricTimer();
            }
            else
            {
                _compact = false;
                UpdateLyricTimer();

                // the full window is a fixed size again, resize handle and all
                _compactSave.Stop();
                ResizeMode = ResizeMode.NoResize;
                MinWidth = 0;
                if (WindowChrome.GetWindowChrome(this) is WindowChrome chrome)
                    chrome.ResizeBorderThickness = new Thickness(0);

                CompactLayout.Visibility = Visibility.Collapsed;
                FullLayout.Visibility = Visibility.Visible;
                CornerLip.Visibility = _settings.MetalFrame ? Visibility.Visible : Visibility.Collapsed;
                _settings.Compact = false;
                _settings.Save();
                Topmost = _expandedTopmost;
                SetWindowRounding(true);

                if (!_expandedBounds.IsEmpty)
                {
                    Width = _expandedBounds.Width;
                    Height = _expandedBounds.Height;
                    Left = _expandedBounds.Left;
                    Top = _expandedBounds.Top;
                }
            }
        }

        /// <summary>
        /// One click on the track text swaps it for the line being sung and back. The click is taken
        /// here rather than left to the bar, so it can neither start a drag nor turn into the
        /// double-click that reopens the full window: clicking that text never expands the app.
        /// </summary>
        private void CompactNowPlaying_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;

            if (e.ClickCount == 1) SetCompactLyric(!_compactLyric);
        }

        private void SetCompactLyric(bool lyric)
        {
            _compactLyric = lyric;
            _settings.CompactLyric = lyric;
            _settings.Save();

            SetCompactLyricShown(lyric);
            UpdateLyricTimer();

            // a track that was only ever asked for its title wants its lines now
            if (lyric && _sheet == null && _lyricsKey.Length > 0)
                _ = LoadLyricsAsync(_lyricsKey, _trackTitle, _trackArtist, _trackDuration);

            _compactLyricSheet = null;
            _compactLyricSung = -99;
            UpdateCompactLyric();
        }

        private void SetCompactLyricShown(bool lyric)
        {
            CompactLyricHost.Visibility = lyric ? Visibility.Visible : Visibility.Collapsed;
            CompactTrack.Visibility = lyric ? Visibility.Collapsed : Visibility.Visible;
        }

        /// <summary>
        /// The lyric clock runs while something is showing the words - the panel, the full-screen
        /// wall, or the bar - and stops once nothing is.
        /// </summary>
        private void UpdateLyricTimer()
        {
            bool wanted = _lyricsOpen || _fullSpectrum != null || (_compact && _compactLyric);

            if (wanted && !_lyricTimer.IsEnabled) _lyricTimer.Start();
            else if (!wanted && _lyricTimer.IsEnabled) _lyricTimer.Stop();
        }

        /// <summary>
        /// The words in the bar: the whole sheet on one row, every line of it, running leftwards at the
        /// pace the song gives them. The line being sung is the one in the middle, lit in the theme's
        /// accent and set a touch larger than its neighbours. A track with nothing to sing leaves the
        /// track text up rather than an empty strip.
        /// </summary>
        private void UpdateCompactLyric()
        {
            if (!_compactLyric) return;

            // a stop takes the clock back to the very start, which is no line at all: the bar keeps
            // the line it sang last rather than going back to the track text, so the words are not
            // cut off as the music stops. A seek while playing still shows the track, as before,
            // and a new track clears the sheet, so this only ever holds this track's own words.
            int index = _lyricIndex;
            if (!_trackPlaying && _compactLyricSung >= 0 && _compactLyricSung < _lyricTexts.Count
                && (index < 0 || index >= _lyricTexts.Count))
            {
                index = _compactLyricSung;
            }

            if (index < 0 || index >= _lyricTexts.Count)
            {
                CompactLyricHost.Visibility = Visibility.Collapsed;
                CompactTrack.Visibility = Visibility.Visible;
                _compactLyricSung = -99;
                _compactLyricHeld = false;
                return;
            }

            CompactTrack.Visibility = Visibility.Collapsed;
            CompactLyricHost.Visibility = Visibility.Visible;
            UpdateCompactLyricFade();

            // a new sheet, or the first one, or every line the cache held at the time
            if (!ReferenceEquals(_compactLyricSheet, _lyricTexts)) LayCompactLyricSheet();

            // one step back is the clock settling on a boundary as the player's position is polled
            // again, not a move back through the song: the bar keeps the line it is on rather than
            // flickering between two of them. A jump of more than a line is a seek and is taken.
            if (_compactLyricSung >= 1 && _lyricIndex == _compactLyricSung - 1) return;

            if (index != _compactLyricSung)
            {
                // a line the row is already on is walked to; a jump - a seek, a new sheet - is taken
                // as it lies, because there is nothing to walk from
                int previous = _compactLyricSung;
                _compactLyricSung = index;

                PaintCompactLyricRow(index, previous);
                CentreCompactLyricRow(previous >= 0);
                return;
            }

            // the music stopped on the line it was singing: that line is held in the middle,
            // whole, rather than left half-way to the next one where the bar's edge cut it off
            if (!_trackPlaying)
            {
                if (!_compactLyricHeld) CentreCompactLyricRow(false);
                return;
            }

            // the music started again on the line that was being held: it drifts on from the middle
            if (_compactLyricHeld) CentreCompactLyricRow(true);
        }

        /// <summary>
        /// Lays the whole sheet out on one row, one line after another, every line at the same size.
        /// Which one is being sung is told by its colour alone, so nothing along the row shifts or
        /// resizes as the song moves on.
        /// </summary>
        private void LayCompactLyricSheet()
        {
            _compactLyricSheet = _lyricTexts;
            _compactLyricSung = -99;

            CompactLyricShift.BeginAnimation(TranslateTransform.XProperty, null);
            CompactLyricShift.X = 0;

            CompactLyricRows.Children.Clear();
            _compactLyricLines.Clear();

            foreach (string words in _lyricTexts)
            {
                var line = new TextBlock
                {
                    Text = words,
                    FontSize = CompactLyricFont,
                    VerticalAlignment = VerticalAlignment.Center,
                    TextWrapping = TextWrapping.NoWrap,
                    Margin = new Thickness(0, 0, CompactLyricGap, 0)
                };

                // a brush of its own, so the accent can cross-fade in and out of it
                line.Foreground = new SolidColorBrush(BrushColor("ThemeTextBright"));
                line.Opacity = CompactLyricDim;

                CompactLyricRows.Children.Add(line);
                _compactLyricLines.Add(line);
            }
        }

        /// <summary>
        /// The highlight moves gently: the line taking over eases into the accent, the one it takes
        /// over from eases back out to the plain colour. Only the colour changes, so the words neither
        /// shift nor grow as the highlight travels along the row.
        /// </summary>
        private void PaintCompactLyricRow(int index, int previous)
        {
            FadeCompactLyric(previous, false);
            FadeCompactLyric(index, true);
        }

        private void FadeCompactLyric(int index, bool singing)
        {
            if (index < 0 || index >= _compactLyricLines.Count) return;

            TextBlock line = _compactLyricLines[index];
            Color target = BrushColor(singing ? "ThemeAccentStrong" : "ThemeTextBright");

            // every line is read at full strength: the accent marks the sung one (see CompactLyricDim)
            line.Opacity = 1;

            if (line.Foreground is not SolidColorBrush brush || brush.IsFrozen)
            {
                line.Foreground = new SolidColorBrush(target);
                return;
            }

            brush.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(
                target, TimeSpan.FromMilliseconds(CompactLyricGlowMs))
            {
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseInOut }
            });
        }

        /// <summary>One of the theme's colours as a colour, so a brush of its own can be animated to it.</summary>
        private static Color BrushColor(string key)
            => Application.Current.Resources[key] is SolidColorBrush brush ? brush.Color : Colors.White;

        /// <summary>Repaints the row from the current theme, instantly: used when the palette changes.</summary>
        private void RefreshCompactLyricColors()
        {
            for (int i = 0; i < _compactLyricLines.Count; i++)
            {
                bool singing = i == _compactLyricSung;

                _compactLyricLines[i].Foreground = new SolidColorBrush(
                    BrushColor(singing ? "ThemeAccentStrong" : "ThemeTextBright"));
                _compactLyricLines[i].Opacity = 1;
            }
        }

        /// <summary>
        /// Puts the line being sung in the middle of the bar as its turn begins, then lets the row drift
        /// left for exactly as long as the song gives that line, so the words move at the pace they are
        /// sung and the next line reaches the middle just as it starts. The tune quickens, the strip
        /// quickens with it.
        /// </summary>
        private void CentreCompactLyricRow(bool animate)
        {
            int index = _compactLyricSung;
            if (index < 0 || index >= _compactLyricLines.Count) return;

            CompactLyricRows.UpdateLayout();
            UpdateCompactLyricFade();

            double here = CompactLyricTarget(index);
            double next = index + 1 < _compactLyricLines.Count ? CompactLyricTarget(index + 1) : here;


            CompactLyricShift.BeginAnimation(TranslateTransform.XProperty, null);
            CompactLyricShift.X = here;

            // the music stopped on this line: it is held in the middle, whole, instead of being
            // left half-way to the next one, where the bar's edge would cut it off
            if (!_trackPlaying)
            {
                _compactLyricHeld = true;
                return;
            }

            _compactLyricHeld = false;

            // the last line of a sheet has nothing following it to pace by, so it is simply held
            double seconds = NextLyricIn(index) / 1000;
            if (!animate || seconds <= 0 || Math.Abs(next - here) < 0.5) return;

            // a long gap between lines would leave the strip all but stalled for a minute
            seconds = Math.Min(Math.Max(seconds, 0.06), 10);

            // no easing at all: the words hold one speed from the first pixel to the last, and land on
            // the next line's middle precisely as it comes due
            CompactLyricShift.BeginAnimation(TranslateTransform.XProperty,
                new DoubleAnimation(here, next, TimeSpan.FromSeconds(seconds)));
        }

        /// <summary>
        /// Only the two edges of the bar fade, the bar being the strip from the spectrum panel to
        /// the volume panel: the words already sung go out on the left, the ones to come arrive
        /// on the right. The fades stop at the letters of the line being sung, so neither of its
        /// ends is ever dimmed — it is read whole even when it is wider than the bar or sitting
        /// still — and the fade is a fixed number of pixels, so it stays where it is however
        /// long the bar is pulled out.
        /// </summary>
        private void UpdateCompactLyricFade()
        {
            double width = CompactLyricHost.ActualWidth;
            if (width < 1) return;

            double fade = Math.Min(CompactLyricFade, width / 3);

            // where the sung line's own letters end on the bar; with no line yet the whole bar
            // is left alone
            int index = _compactLyricSung;
            if (index < 0 || index >= _compactLyricLines.Count)
            {
                CompactLyricHost.OpacityMask = null;
                return;
            }

            double before = 0;
            for (int i = 0; i < index; i++) before += LineWidth(_compactLyricLines[i]) + CompactLyricGap;

            double right = CompactLyricShift.X + before + LineWidth(_compactLyricLines[index]);

            // the left edge always fades: a line already sung drifts out through it, so the words
            // go out with the bar's edge instead of being cut off there. The right edge gives way
            // to the line, so the last word of the line being sung is never dimmed.
            double leftEnd = Math.Min(fade, width) / width;
            double rightEnd = Math.Clamp(Math.Max(right, width - fade), 0, width) / width;

            if (leftEnd <= 0.0001 && rightEnd >= 0.9999)
            {
                CompactLyricHost.OpacityMask = null;
                return;
            }

            // the fade is drawn in the bar's own pixels: a relative brush follows whatever box the
            // border's rendering bounds turn out to be, and the row, wider than the bar on purpose,
            // stretched that box along with itself and pulled the fade in over the words
            var mask = new LinearGradientBrush
            {
                MappingMode = BrushMappingMode.Absolute,
                StartPoint = new Point(0, 0),
                EndPoint = new Point(width, 0)
            };
            mask.GradientStops.Add(new GradientStop(Colors.Transparent, 0));
            mask.GradientStops.Add(new GradientStop(Colors.White, leftEnd));
            mask.GradientStops.Add(new GradientStop(Colors.White, rightEnd));
            mask.GradientStops.Add(new GradientStop(Colors.Transparent, 1));

            CompactLyricHost.OpacityMask = mask;
        }

        /// <summary>The row offset that puts one line's middle at the middle of the bar.</summary>
        private double CompactLyricTarget(int index)
        {
            double before = 0;
            for (int i = 0; i < index; i++) before += LineWidth(_compactLyricLines[i]) + CompactLyricGap;

            double width = LineWidth(_compactLyricLines[index]);
            return Math.Max(0, (CompactLyricHost.ActualWidth - width) / 2) - before;
        }

        /// <summary>How long until the next line is due, in milliseconds; 0 when nothing follows.</summary>
        private double NextLyricIn(int index)
        {
            if (_sheet == null || index + 1 >= _sheet.Lines.Count) return 0;

            return (_sheet.Lines[index + 1].Time - TrackPosition()).TotalMilliseconds;
        }

        /// <summary>A line's width on the row, laid out or not.</summary>
        private static double LineWidth(TextBlock line)
        {
            if (line.ActualWidth > 1) return line.ActualWidth;

            line.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            return line.DesiredSize.Width;
        }

        /// <summary>
        /// The bar was pulled wider or narrower by its sides. The words are read whole before the
        /// spectrum is given its length: a bar too narrow for both lends the spectrum less, and the
        /// words keep the room their line needs with the fades clear of it. The new length belongs
        /// to this screen, as the spot does.
        /// </summary>
        private void CompactBar_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (!_compact || !e.WidthChanged) return;

            // the logo, the bar's own margins, the volume and the transport keep their lengths
            double room = e.NewSize.Width - CompactChrome - CompactWordsMin;
            CompactMeterPanel.Width = Math.Clamp(room, CompactMeterMin, CompactSpectrum);

            // the reading point is the middle of the words, and both fades, have just moved
            UpdateCompactLyricFade();
            CentreCompactLyricRow(false);

            _compactSave.Stop();
            _compactSave.Start();
        }

        private void CompactBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ClickCount == 2)
            {
                SetCompact(false);
                return;
            }

            if (e.LeftButton != MouseButtonState.Pressed) return;

            try
            {
                DragMove();
            }
            catch (InvalidOperationException)
            {
                return; // the button came up before the drag began
            }

            SnapCompactBar();
        }

        /// <summary>
        /// Keeps the bar on screen and lets it stick to the top edge of the monitor it was dropped
        /// on. The clamp runs in device pixels against that monitor's own work area: the WPF work
        /// area is always the primary screen's, which is what used to drag the bar back to the main
        /// monitor whenever it was placed on another one.
        /// </summary>
        private void SnapCompactBar()
        {
            // dropped on another screen, the bar takes the length that screen remembers
            CompactSpot known = FindCompactSpot(MonitorKey());
            if (known != null && known.Width > 1 && Math.Abs(known.Width - Width) > 0.5)
            {
                Width = known.Width;
                RememberCompactSpot();
            }

            IntPtr handle = new WindowInteropHelper(this).Handle;

            if (handle != IntPtr.Zero && GetWindowRect(handle, out NativeRect rect)
                && WindowMonitorWorkArea(out NativeRect work))
            {
                int width = rect.Right - rect.Left;
                int height = rect.Bottom - rect.Top;

                int left = Math.Max(work.Left, Math.Min(rect.Left, work.Right - width));
                int top = rect.Top <= work.Top + 24
                    ? work.Top
                    : Math.Max(work.Top, Math.Min(rect.Top, work.Bottom - height));

                if (left != rect.Left || top != rect.Top)
                    SetWindowPos(handle, IntPtr.Zero, left, top, 0, 0,
                        SwpNoSize | SwpNoZOrder | SwpNoActivate);
            }

            RememberCompactSpot();
        }

        /// <summary>
        /// Reopens the window on the monitor it was last used on. The XAML centres it on screen; a
        /// remembered spot takes over instead, clamped to the desktop so a monitor that has since
        /// been unplugged, or a resolution change, can never leave the window out of reach.
        /// </summary>
        private void RestoreWindowSpot()
        {
            if (_settings.WindowLeft is not double left || _settings.WindowTop is not double top) return;
            if (double.IsNaN(left) || double.IsNaN(top)) return;

            double width = Width > 1 ? Width : 1180;
            double height = Height > 1 ? Height : 706;
            var screen = new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop,
                SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);

            if (!screen.IntersectsWith(new Rect(left, top, width, height))) return;

            WindowStartupLocation = WindowStartupLocation.Manual;
            Left = Math.Clamp(left, screen.Left, Math.Max(screen.Left, screen.Right - width));
            Top = Math.Clamp(top, screen.Top, Math.Max(screen.Top, screen.Bottom - height));
        }

        /// <summary>Remembers the full window's spot, so the next start lands on the same monitor.</summary>
        private void RememberWindowSpot()
        {
            if (_compact) return;
            if (!IsLoaded || ActualWidth <= 1) return;
            if (double.IsNaN(Left) || double.IsNaN(Top)) return;

            _settings.WindowLeft = Left;
            _settings.WindowTop = Top;
            _settings.Save();
        }

        /// <summary>
        /// The work area of the monitor the window is standing on, in device pixels — the screen
        /// the bar has to stay inside. SystemParameters.WorkArea only ever describes the primary
        /// monitor, which is why the bar could not be parked on a second one.
        /// </summary>
        private bool WindowMonitorWorkArea(out NativeRect work)
        {
            work = default;

            IntPtr handle = new WindowInteropHelper(this).Handle;
            if (handle == IntPtr.Zero) return false;

            IntPtr monitor = MonitorFromWindow(handle, MonitorDefaultToNearest);
            if (monitor == IntPtr.Zero) return false;

            var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
            if (!GetMonitorInfo(monitor, ref info)) return false;

            work = info.Work;
            return true;
        }

        private const uint MonitorDefaultToNearest = 2;
        private const uint SwpNoSize = 0x0001;
        private const uint SwpNoZOrder = 0x0004;
        private const uint SwpNoActivate = 0x0010;

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromWindow(IntPtr handle, uint flags);

        [DllImport("user32.dll")]
        private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "GetMonitorInfoW")]
        private static extern bool GetMonitorInfoEx(IntPtr monitor, ref MonitorInfoEx info);

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr handle, out NativeRect rect);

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

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct MonitorInfoEx
        {
            public int Size;
            public NativeRect Monitor;
            public NativeRect Work;
            public uint Flags;

            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string Device;
        }

        /// <summary>Remembers where the slim bar sits, so it reopens in the same place.</summary>
        private void RememberCompactSpot()
        {
            if (!_compact) return;

            // started straight into the tray the window was never laid out, so Left/Top are
            // placeholders; writing them would clobber the spot the bar should come back to
            if (!IsLoaded || ActualWidth <= 1) return;
            if (double.IsNaN(Left) || double.IsNaN(Top)) return;

            _settings.CompactLeft = Left;
            _settings.CompactTop = Top;

            // and file it under this screen, so each monitor keeps its own spot and length
            string monitor = MonitorKey();
            if (monitor.Length > 0)
            {
                CompactSpot spot = FindCompactSpot(monitor);
                if (spot == null)
                {
                    spot = new CompactSpot { Monitor = monitor };
                    _settings.CompactSpots.Add(spot);
                }

                spot.Left = Left;
                spot.Top = Top;
                spot.Width = Width;
            }

            _settings.Save();
        }

        /// <summary>The spot filed under one monitor, or null when the bar has never been there.</summary>
        private CompactSpot FindCompactSpot(string monitor)
        {
            if (string.IsNullOrEmpty(monitor)) return null;

            return _settings.CompactSpots.FirstOrDefault(
                spot => string.Equals(spot.Monitor, monitor, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// The spot the bar was last left in, whichever screen that was - what it reopens on when the
        /// app starts straight into the bar, since the full window's screen is a different question.
        /// </summary>
        private CompactSpot LastCompactSpot()
        {
            if (_settings.CompactLeft is not double left || _settings.CompactTop is not double top) return null;

            return _settings.CompactSpots.FirstOrDefault(spot =>
                Math.Abs(spot.Left - left) < 0.5 && Math.Abs(spot.Top - top) < 0.5);
        }

        /// <summary>The name Windows gives the monitor the window is on, e.g. <c>\\.\DISPLAY1</c>.</summary>
        private string MonitorKey()
        {
            IntPtr handle = new WindowInteropHelper(this).Handle;
            if (handle == IntPtr.Zero) return string.Empty;

            IntPtr monitor = MonitorFromWindow(handle, MonitorDefaultToNearest);
            if (monitor == IntPtr.Zero) return string.Empty;

            var info = new MonitorInfoEx { Size = Marshal.SizeOf<MonitorInfoEx>() };
            return GetMonitorInfoEx(monitor, ref info) ? info.Device ?? string.Empty : string.Empty;
        }

        /// <summary>The work area of the monitor the window is on, in the units the window draws in.</summary>
        private Rect MonitorWorkArea()
        {
            if (!WindowMonitorWorkArea(out NativeRect work)) return SystemParameters.WorkArea;

            (double scale, double offsetX, double offsetY) = DeviceMapping();

            return new Rect(
                (work.Left - offsetX) / scale,
                (work.Top - offsetY) / scale,
                (work.Right - work.Left) / scale,
                (work.Bottom - work.Top) / scale);
        }

        /// <summary>
        /// How this monitor turns the window's units into screen pixels, measured from the live
        /// window: the scale between the two, and where the desktop's origin falls. A 3440 px screen
        /// standing next to a 1920 px one does not share the primary monitor's numbers.
        /// </summary>
        private (double Scale, double OffsetX, double OffsetY) DeviceMapping()
        {
            IntPtr handle = new WindowInteropHelper(this).Handle;

            if (handle != IntPtr.Zero && GetWindowRect(handle, out NativeRect rect)
                && ActualWidth > 1 && ActualHeight > 1)
            {
                double scale = (rect.Right - rect.Left) / ActualWidth;
                if (scale > 0) return (scale, rect.Left - Left * scale, rect.Top - Top * scale);
            }

            return (1, 0, 0);
        }

        // ---------- compact transport ----------

        private async void CompactPrevious_Click(object sender, RoutedEventArgs e)
            => await RunTransportAsync(() => _player.PreviousAsync());

        private async void CompactPlay_Click(object sender, RoutedEventArgs e)
        {
            // show the new state straight away, then let the poll confirm it
            bool playing = await _player.ToggleAsync();
            _playIntent = playing;
            _playIntentUntil = DateTime.UtcNow.AddSeconds(3);
            UpdatePlayGlyph(playing);
            await Task.Delay(250);
            await RefreshNowPlaying();
        }

        private async void CompactStop_Click(object sender, RoutedEventArgs e)
            => await RunTransportAsync(() => _player.StopAsync());

        private async void CompactNext_Click(object sender, RoutedEventArgs e)
            => await RunTransportAsync(() => _player.NextAsync());

        private async Task RunTransportAsync(Func<Task<bool>> action)
        {
            await action();
            await Task.Delay(200);
            await RefreshNowPlaying();
        }

        private void Close_Click(object sender, RoutedEventArgs e)
        {
            // a move made in the last few hundred milliseconds has not been flushed yet
            _spotTimer.Stop();
            RememberWindowSpot();

            // the close button parks the app in the notification area
            if (_tray == null || !_tray.IsAttached)
            {
                _exiting = true;
                Close();
                return;
            }

            HideToTray();
        }

        private void OnClosing(object sender, CancelEventArgs e)
        {
            RememberCompactSpot();

            // it is a separate top-level window: left open, the app would stay alive behind it
            _fullSpectrum?.Close();

            if (_exiting || _tray == null || !_tray.IsAttached) return;

            e.Cancel = true;
            HideToTray();
        }

        private void HideToTray()
        {
            // the full-screen view belongs to the window it was opened from
            _fullSpectrum?.Close();

            // closes straight to the notification area, no balloon tip
            Hide();
        }

        private void ShowFromTray()
        {
            ShowInTaskbar = true;
            Show();
            WindowState = WindowState.Normal;
            Activate();
            Topmost = true;
            Topmost = false;
        }

        private void QuitFromTray()
        {
            _exiting = true;
            Close();
        }

        // ---------- rounded corners on Windows 11 ----------

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        private void Window_SourceInitialized(object sender, EventArgs e)
        {
            try
            {
                _hwnd = new WindowInteropHelper(this).Handle;
                SetWindowRounding(true);
                SetSystemBorder(false);

                _tray = new TrayIcon();
                _tray.OpenRequested += ShowFromTray;
                _tray.ExitRequested += QuitFromTray;
                _tray.Attach(this);
                ApplyThemeIcon();
            }
            catch
            {
                // older Windows: square corners are fine
            }
        }

        /// <summary>
        /// The full window is rounded; the slim bar hugs the screen edge and looks
        /// cleaner with square corners, so the DWM preference flips with the mode.
        /// </summary>
        private void SetWindowRounding(bool rounded)
        {
            if (_hwnd == IntPtr.Zero) return;

            try
            {
                int preference = rounded ? 2 : 1; // DWMWCP_ROUND / DWMWCP_DONOTROUND
                DwmSetWindowAttribute(_hwnd, 33, ref preference, sizeof(int));
            }
            catch
            {
                // older Windows: the corners stay square
            }
        }

        /// <summary>
        /// Windows 11 draws its own one-pixel frame round every window, in the system border
        /// colour. The app paints its outline itself (the metal bezel, or nothing), so that
        /// frame only ever showed as a stray line in the outermost pixel - outside the bezel
        /// band, which is why the bezel could not cover it. DWMWA_BORDER_COLOR = NONE turns it
        /// off; older Windows ignores the attribute.
        /// </summary>
        private void SetSystemBorder(bool visible)
        {
            if (_hwnd == IntPtr.Zero) return;

            try
            {
                int colour = visible ? 0 : unchecked((int)0xFFFFFFFE); // DWMWA_COLOR_DEFAULT / _NONE
                DwmSetWindowAttribute(_hwnd, 34, ref colour, sizeof(int));
            }
            catch
            {
                // older Windows: the system frame stays, the bezel still covers it
            }
        }

        private static readonly Dictionary<string, BitmapSource> GlassTiles = new();

        /// <summary>
        /// The glass tile shipped for a palette in Assets/Reference/glass, loaded once and kept.
        /// The Settings theme row and the window's own header both show that exact picture; the
        /// taskbar and tray icons stay on the drawn AppIcon.
        /// </summary>
        private static BitmapSource GlassTile(Palette palette)
        {
            string key = palette?.Key ?? Theme.Current.Key;
            if (GlassTiles.TryGetValue(key, out BitmapSource cached)) return cached;

            var image = new BitmapImage();
            image.BeginInit();
            image.UriSource = new Uri(
                "pack://application:,,,/Assets/Reference/glass/glass-" + key + ".png", UriKind.Absolute);
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.EndInit();
            image.Freeze();

            GlassTiles[key] = image;
            return image;
        }

        /// <summary>
        /// Tray and taskbar icons are drawn in the active colour, so they follow the
        /// theme swatches instead of staying orange.
        /// </summary>
        private void ApplyThemeIcon()
        {
            // the taskbar and title bar keep the original dark tile; the glass housing is an
            // in-app treatment only, for the header and the compact bar
            BitmapSource windowIcon = AppIcon.CreateImageSource(32, glass: false);
            if (windowIcon != null) Icon = windowIcon;

            // the header and the compact bar wear the shipped glass tile of the active palette
            // (Assets/Reference/glass), the same picture the Settings theme row offers
            BitmapSource mark = GlassTile(Theme.Current);
            if (mark != null)
            {
                HeaderLogo.Source = mark;
                CompactLogo.Source = mark;
            }

            if (_tray != null && _tray.IsAttached)
                _tray.ApplyIcon(AppIcon.CreateHandle(16, glass: false));
        }

        private static Brush Frozen(byte r, byte g, byte b)
        {
            var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
            brush.Freeze();
            return brush;
        }
    }
}
