using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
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
        private readonly List<(Palette Palette, Button Button, Border Swatch)> _themeSwatches = new();

        private readonly AudioEngine _engine = new();
        private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(40) };
        private readonly List<Preset> _presets = new();
        private readonly DispatcherTimer _customSave = new() { Interval = TimeSpan.FromMilliseconds(600) };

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
        private LyricSheet _sheet;
        private readonly List<TextBlock> _lyricLines = new();
        private int _lyricIndex = -99;
        private double _lyricsViewport = -1;
        private string _trackTitle = string.Empty;
        private string _trackArtist = string.Empty;

        // the position/time line ticks locally between media polls
        private readonly DispatcherTimer _clockTimer = new() { Interval = TimeSpan.FromSeconds(1) };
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

        private const string CustomPresetName = "Custom";

        // the "Custom" row that always mirrors what is dialled in
        private Preset _customPreset;

        // clarity, ambience, surround, dynamic boost, bass boost
        private readonly double[] _tone = { 3, 3, 3, 2, 4 };

        private bool _suppress;
        private int _statusTicks;

        // virtual-cable routing: the device Windows gets back when routing stops
        private bool _routing;
        private string _physicalDefaultId;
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

        // the Effects card's help sheet, slid in over the sliders from its left edge
        private bool _effectsHelpOpen;

        // closing hides to the notification area so the equaliser keeps running
        private TrayIcon _tray;
        private bool _exiting;
        private bool _started;

        // collapsed bar: wordmark, spectrum, presets, expand, close
        private bool _compact;
        private Rect _expandedBounds;
        private bool _expandedTopmost;
        private const double CompactHeight = 23;
        private IntPtr _hwnd;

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

            _suppress = true;
            RebuildPresetLists();
            LevelingSlider.Value = 0;
            MasterGainSlider.Value = 0;
            FilterQSlider.Value = 1;
            BalanceSlider.Value = 0;
            StartWithWindowsCheck.IsChecked = StartsWithWindows();
            MetalFrameCheck.IsChecked = _settings.MetalFrame;
            _suppress = false;
            ApplyFrame();

            // the bar's slider follows the Windows volume, not master gain
            SyncCompactVolume(_engine.GetVolume() * 100.0);
            _syncingVolume = false;   // set true above the constructor, see the field

            UpdateVolumeColour();

            Spectrum.Retro = Theme.IsRetro;
            PowerToggle.IsOn = _settings.Enabled;
            UpdatePowerTip();

            _timer.Tick += OnTick;
            _nowTimer.Tick += async (_, __) => await RefreshNowPlaying();
            _clockTimer.Tick += (_, __) => UpdateTime();
            _lyricTimer.Tick += (_, __) => Lyrics_Tick();
            PreviewKeyDown += MainWindow_PreviewKeyDown;
            Loaded += OnLoaded;

            Closing += OnClosing;
            Closed += (_, __) =>
            {
                if (_customSave.IsEnabled)
                {
                    _customSave.Stop();
                    SaveUserPresets();
                }

                _lyricTimer.Stop();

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

            VersionText.Text = "Version " + (typeof(MainWindow).Assembly.GetName().Version?.ToString(3) ?? "1.0.0")
                + " ten-band octave equaliser.";
            ApplyPreset(_presets[0]);
        }

        /// <summary>Five colour families plus the current orange, shown as round swatches.</summary>
        private void BuildThemeSwatches()
        {
            ThemeRow.Children.Clear();
            _themeSwatches.Clear();

            foreach (Palette palette in Theme.Palettes)
            {
                var swatch = new Border
                {
                    Width = 34,
                    Height = 34,
                    CornerRadius = new CornerRadius(17),
                    Background = Theme.GradientFor(palette),
                    BorderThickness = new Thickness(2),
                    BorderBrush = Brushes.Transparent
                };

                var button = new Button
                {
                    Style = (Style)FindResource("ThemeSwatchButton"),
                    Content = swatch,
                    Margin = new Thickness(0, 0, 12, 0),
                    Padding = new Thickness(0),
                    ToolTip = palette.Name
                };

                Palette chosen = palette;
                button.Click += (_, __) => ChooseTheme(chosen);

                ThemeRow.Children.Add(button);
                _themeSwatches.Add((palette, button, swatch));
            }

            UpdateThemeSelection();
        }

        private void ChooseTheme(Palette palette)
        {
            Theme.Apply(palette.Key);
            _settings.Theme = palette.Key;
            _settings.Save();
            UpdateThemeSelection();
        }

        private void UpdateThemeSelection()
        {
            foreach ((Palette palette, Button _, Border swatch) in _themeSwatches)
            {
                bool active = palette.Key == Theme.Current.Key;
                swatch.BorderBrush = active
                    ? (Brush)FindResource("ThemeAccentPale")
                    : Brushes.Transparent;
                swatch.Opacity = active ? 1.0 : 0.7;
            }

            if (ThemeHint != null) ThemeHint.Text = "Active theme: " + Theme.Current.Name;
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
            FullLayout.BorderThickness = new Thickness(metal ? 3 : 0);
            FullLayout.CornerRadius = new CornerRadius(metal ? 14 : 0);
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
            if (sender is not Button button || button.Tag is not string key) return;

            _settings.Bezel = key;
            _settings.Save();
            ApplyFrame();
        }

        /// <summary>Fills the chip of the metal in use, so the row doubles as the current reading.</summary>
        private void UpdateBezelSelection()
        {
            if (BezelRow == null) return;

            string active = (_settings.Bezel ?? "").ToLowerInvariant();
            foreach (UIElement child in BezelRow.Children)
            {
                if (child is not Button button || button.Tag is not string key) continue;
                button.Style = (Style)FindResource(key == active ? "AccentButton" : "GhostButton");
            }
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
            _ = RefreshNowPlaying();

            // the slim bar comes back where it was left, not back in the header centre
            if (_settings.Compact)
                Dispatcher.BeginInvoke(new Action(() => SetCompact(true)), DispatcherPriority.Loaded);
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
        /// The footer is the now-playing bar; the status line only appears when
        /// something is wrong, plus a few seconds for one-off confirmations.
        /// </summary>
        private void UpdateStatus()
        {
            SettingsDeviceText.Text =
                $"Source: {_engine.SourceName}\nOutput: {_engine.TargetName}";

            if (!_engine.IsRunning)
            {
                if (string.IsNullOrEmpty(StatusText.Text))
                {
                    ShowStatus("Audio engine is stopped.");
                    StatusText.Visibility = Visibility.Visible;
                }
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
                StatusText.Text = problem;
                StatusText.Visibility = Visibility.Visible;
                _statusSticky = true;
            }
            else if (StatusText.Visibility == Visibility.Visible
                && (_statusSticky || DateTime.UtcNow >= _statusUntil))
            {
                StatusText.Text = string.Empty;
                StatusText.Visibility = Visibility.Collapsed;
                _statusSticky = false;
            }
        }

        private void ShowStatus(string text)
        {
            StatusText.Text = text;
            StatusText.Visibility = Visibility.Visible;
            _statusSticky = false;
            _statusUntil = DateTime.UtcNow.AddSeconds(6);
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

            NowTitleRun.Text = string.IsNullOrWhiteSpace(track.Title) ? track.Artist : track.Title;
            NowArtistRun.Text = string.IsNullOrWhiteSpace(track.Title) || string.IsNullOrWhiteSpace(track.Artist)
                ? string.Empty
                : "   \u00b7   " + track.Artist;
            // a click we just made wins over a stale playback status
            if (DateTime.UtcNow < _playIntentUntil) track.Playing = _playIntent;

            // Players report their playhead in coarse steps, and some (browsers) freeze it
            // outright while playing. Only a value that actually changed is news: re-anchor
            // on that, and let the local clock run in between — a frozen playhead would
            // otherwise drag the time back every few seconds and restart the lyrics.
            TimeSpan shown = TrackPosition();
            string key = (track.Title ?? string.Empty) + "|" + (track.Artist ?? string.Empty)
                + "|" + track.Duration.TotalSeconds;

            bool fresh = !_hasRawPosition || track.Position != _lastRawPosition;
            _lastRawPosition = track.Position;
            _hasRawPosition = true;

            bool playingChanged = _trackPlaying != track.Playing;
            bool jump = key != _trackKey
                || (fresh && Math.Abs((track.Position - shown).TotalSeconds) > 1.5);
            bool changed = key != _trackKey;

            if (playingChanged && !jump)
            {
                // freeze or resume the clock exactly where it stood
                _trackStart = shown;
                _trackWatch.Restart();
            }

            if (jump)
            {
                _trackStart = track.Position;
                _trackWatch.Restart();
            }

            _trackKey = key;
            _trackDuration = track.Duration;
            _trackPlaying = track.Playing;
            UpdateTime();
            UpdateCompactTrack(track);

            if (changed)
            {
                _trackTitle = track.Title ?? string.Empty;
                _trackArtist = track.Artist ?? string.Empty;
                _lyricsKey = key;

                if (_lyricsWanted)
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

            NowTime.Text = $"{(int)position.TotalMinutes}:{position.Seconds:00}"
                + $" / {(int)_trackDuration.TotalMinutes}:{_trackDuration.Seconds:00}";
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
        private void SetLyricsOpen(bool open)
        {
            if (_lyricsOpen == open) return;

            // the panel lives in the lower half of the page, which the grown visualiser is
            // using: give that space back first, then fold the panel out at its normal height
            if (open && _spectrumExpanded)
            {
                _lyricsAfterSpectrum = true;
                SetSpectrumExpanded(false);
                return;
            }

            _lyricsOpen = open;
            int token = ++_lyricsAnimation;

            // the panel's lower edge sits on the bar's top edge, so while it is out the bar
            // squares off its own top: one card, no seam between them. The bar and the sheet
            // carry no outline in either state (a 1 px border there took the palette's line
            // colour and read as a stray line above the window's bottom corners).
            NowBar.CornerRadius = open ? new CornerRadius(0, 0, 10, 10) : new CornerRadius(10);

            if (open)
            {
                _lyricsWanted = true;
                if (_sheet == null && _lyricsKey.Length > 0)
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
                _lyricTimer.Stop();
            };

            clip.BeginAnimation(RectangleGeometry.RectProperty, grow);
            LyricsSlide.BeginAnimation(TranslateTransform.YProperty, slide);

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
            if (!_lyricsOpen) return;

            if (Math.Abs(LyricsViewport.ActualHeight - _lyricsViewport) > 0.5)
            {
                _lyricsViewport = LyricsViewport.ActualHeight;
                RecentreLyrics(false);
            }

            if (_sheet == null || _sheet.Lines.Count == 0) return;

            int index = LyricIndexAt(TrackPosition());
            if (index == _lyricIndex) return;

            HighlightLyric(_lyricIndex, false);
            _lyricIndex = index;
            HighlightLyric(index, true);
            RecentreLyrics(true);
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
            line.Foreground = current ? AccentText : MutedText;
            line.FontWeight = current ? FontWeights.SemiBold : FontWeights.Normal;
            line.FontSize = current ? LyricFontCurrent : LyricFontNormal;
            line.Opacity = current ? 1 : 0.55;
        }

        /// <summary>
        /// Puts the sung line in the middle of the panel, neighbours above and below: the words
        /// travel down past a fixed reading line, even at the start and end of the sheet.
        /// </summary>
        private void RecentreLyrics(bool animate)
        {
            double y = 0;
            double viewport = LyricsViewport.ActualHeight;

            if (_lyricLines.Count > 0)
            {
                int index = Math.Max(0, _lyricIndex);
                y = viewport / 2 - (index * LyricLineHeight + LyricLineHeight / 2.0);
            }
            else if (LyricsStack.Children.Count > 0)
            {
                // one-off note (no lyrics, instrumental, looking): the stack sits at the
                // canvas origin now, so the note is centred with the same shift
                y = (viewport - LyricLineHeight) / 2;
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

            if (_lyricsOpen) ShowLyricsNote("Looking for lyrics…");

            LyricSheet sheet = await Lyrics.FetchAsync(title, artist, duration);
            if (key != _lyricsKey) return;    // the track moved on while we were asking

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
            RecentreLyrics(false);
            FadeLyricsIn();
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
            _lyricLines.Clear();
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
        }

        private void ClearLyrics()
        {
            _sheet = null;
            _lyricIndex = -99;
            _lyricLines.Clear();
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

            // the panel grows out of the now playing bar on the Equalizer page, so leaving that
            // page folds it away rather than leaving it hanging over another tab
            if (radio != TabEq) SetLyricsOpen(false);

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
        /// The header power switch bypasses the whole chain: the processor returns the
        /// input untouched while its Enabled flag is false, so this is a true off.
        /// </summary>
        private void Power_Toggled(object sender, EventArgs e)
        {
            bool on = PowerToggle.IsOn;
            _engine.Processor.Enabled = on;
            _settings.Enabled = on;
            _settings.Save();
            UpdatePowerTip();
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
                EffectsCard.CornerRadius = new CornerRadius(12, 0, 0, 12);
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

                EffectsCard.CornerRadius = new CornerRadius(12);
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
            var sliders = new[] { ClaritySlider, AmbienceSlider, SurroundSlider, DynamicSlider, BassSlider };
            var rows = new[] { EffectsHelpRow1, EffectsHelpRow2, EffectsHelpRow3, EffectsHelpRow4, EffectsHelpRow5 };

            EffectsHelpSpacer.Height = 0;
            EffectsHelpPanel.UpdateLayout();

            // both columns hang off EqLower; the sheet is not an ancestor of the sliders
            double firstTop = sliders[0].TransformToAncestor(EqLower).Transform(new Point(0, 0)).Y;
            double pitch = sliders[1].TransformToAncestor(EqLower).Transform(new Point(0, 0)).Y - firstTop;

            if (pitch > 0)
            {
                foreach (var row in rows) row.MinHeight = pitch;
            }

            double spacerTop = EffectsHelpSpacer.TransformToAncestor(EqLower).Transform(new Point(0, 0)).Y;
            double drop = firstTop - spacerTop;
            if (drop > 0) EffectsHelpSpacer.Height = drop;
        }

        private void ResetEffects_Click(object sender, RoutedEventArgs e)
        {
            _suppress = true;
            for (int i = 0; i < _tone.Length; i++) _tone[i] = 0;
            SyncToneSliders();
            LevelingSlider.SetValueSilent(0);
            MasterGainSlider.SetValueSilent(0);
            FilterQSlider.SetValueSilent(1);
            BalanceSlider.SetValueSilent(0);
            _suppress = false;

            PushTone();
            TouchCustom();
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

        private void Route_Click(object sender, RoutedEventArgs e)
        {
            if (_routing)
            {
                StopRouting();
                return;
            }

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
                return;
            }

            if (!DefaultDevice.Set(cable.Value.Id))
            {
                MessageBox.Show(this,
                    "Windows refused the default device change. Set \u201c" + cable.Value.Name
                    + "\u201d as the default playback device in the Windows sound settings instead.",
                    "Route system audio", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            _routing = true;
            _physicalDefaultId = physical;
            _pendingTargetId = physical;
            RefreshDevices();
            ShowStatus("System audio is routed through \u201c" + cable.Value.Name + "\u201d.");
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
            if (!string.IsNullOrEmpty(_physicalDefaultId))
                DefaultDevice.Set(_physicalDefaultId);

            _physicalDefaultId = null;
        }

        private void UpdateRoutingUi()
        {
            if (RoutingText == null || RouteButton == null) return;

            RouteButton.Content = _routing ? "Stop routing" : "Route through cable";

            if (_engine.IsVirtualRoute)
            {
                RoutingText.Text = "\u2713 Routed: Windows plays into \u201c" + _engine.SourceName
                    + "\u201d, Aviqualizer equalises it and sends the result to \u201c"
                    + _engine.TargetName + "\u201d. Every app on the default device is processed.";
                RoutingText.Foreground = AccentText;
            }
            else if (_routing)
            {
                RoutingText.Text = "\u26a0 The cable is the Windows default, but its recording side "
                    + "was not found. Reinstall VB-CABLE, then press Stop routing and "
                    + "Route through cable again.";
                RoutingText.Foreground = MutedText;
            }
            else
            {
                RoutingText.Text = "Not routed: Aviqualizer taps \u201c" + _engine.SourceName
                    + "\u201d with WASAPI loopback while the original audio keeps playing, so the "
                    + "processed copy is layered on top of the untouched signal.";
                RoutingText.Foreground = MutedText;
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

        private void RoutingHelp_Click(object sender, RoutedEventArgs e)
        {
            MessageBox.Show(this,
                "How the equaliser reaches every app\n\n"
                + "Windows plays everything into the default playback device. Aviqualizer puts "
                + "a virtual cable in that slot so it can catch the mix:\n\n"
                + "1. Install VB-CABLE (free) from vb-audio.com/Cable; reboot if the installer "
                + "asks you to.\n"
                + "2. Press \u201cRoute through cable\u201d. The app sets \u201cCABLE Input\u201d as "
                + "the Windows default, captures \u201cCABLE Output\u201d, equalises it and plays "
                + "the result to the OUTPUT DEVICE you picked.\n"
                + "3. Press \u201cStop routing\u201d, or close the app, to hand Windows back to "
                + "your speakers.\n\n"
                + "Without the cable the app can only tap the default output with WASAPI "
                + "loopback. The original audio still plays, which is why every adjustment "
                + "sounds like it does nothing: you are hearing the untouched signal with a "
                + "processed copy on top.\n\n"
                + "Apps that pick an output device explicitly, such as some games and voice "
                + "chat, bypass the cable. Point them at the default device instead.",
                "Audio routing", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        /// <summary>
        /// Double-click the visualiser to spread it over the effects column and the
        /// faders; double-click again to bring them back.
        /// </summary>
        private void SpectrumPanel_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ClickCount != 2) return;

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

            var full = new FullSpectrumWindow(Spectrum.Retro);
            full.Closed += (_, __) => _fullSpectrum = null;
            _fullSpectrum = full;

            // the first frame is drawn from the live bars, so the window opens already full
            if (_engine.Spectrum != null)
                full.SetStereo(_engine.Spectrum.SnapshotLeft(), _engine.Spectrum.SnapshotRight());

            full.Show();
            full.Activate();
        }

        private void SetSpectrumExpanded(bool expanded)
        {
            // the grown visualiser is the point of the gesture: fold the lyrics panel back
            // into the bar first, so the spectrum takes the page instead of sitting behind it.
            // Its state is remembered so the collapse can put the panel back out again.
            if (expanded)
            {
                _lyricsBeforeSpectrum = _lyricsOpen;
                _lyricsAfterSpectrum = false;
                if (_lyricsOpen) SetLyricsOpen(false);
            }

            _spectrumExpanded = expanded;
            int token = ++_spectrumAnimation;

            // the frequency scale belongs to the spread view, where the faders and their
            // labels are covered. It is dropped only once the card has folded back, so the
            // bars do not jump while their ground is still the whole page.
            if (expanded)
            {
                Spectrum.ShowAxis = true;
            }

            // The card spans both rows so it has room to grow, but its height keeps it
            // inside the 112 px row until the animation runs. Growing the real height
            // (instead of scaling) lets the bars re-render at the right block size.
            double normal = Math.Max(20, EqVisualRow.Height.Value - SpectrumPanel.Margin.Top);
            double top = SpectrumPanel.TranslatePoint(new Point(0, 0), EqPage).Y;
            double full = Math.Max(normal, EqPage.ActualHeight - top);

            Panel.SetZIndex(SpectrumPanel, 2);
            EqLower.Visibility = Visibility.Visible;
            EqLower.BeginAnimation(UIElement.OpacityProperty, null);
            EqLower.Opacity = expanded ? 1 : 0;

            var grow = new DoubleAnimation
            {
                To = expanded ? full : normal,
                Duration = TimeSpan.FromMilliseconds(260),
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut }
            };

            var fade = new DoubleAnimation
            {
                To = expanded ? 0 : 1,
                BeginTime = expanded ? TimeSpan.Zero : TimeSpan.FromMilliseconds(40),
                Duration = TimeSpan.FromMilliseconds(expanded ? 180 : 220),
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut }
            };

            grow.Completed += (_, __) =>
            {
                if (token != _spectrumAnimation) return;

                SpectrumPanel.BeginAnimation(FrameworkElement.HeightProperty, null);
                SpectrumPanel.Height = expanded ? full : normal;

                EqLower.BeginAnimation(UIElement.OpacityProperty, null);
                EqLower.Opacity = 1;
                EqLower.Visibility = expanded ? Visibility.Collapsed : Visibility.Visible;

                if (!expanded)
                {
                    Spectrum.ShowAxis = false;
                }
                Panel.SetZIndex(SpectrumPanel, expanded ? 2 : 0);

                if (!expanded && (_lyricsBeforeSpectrum || _lyricsAfterSpectrum))
                {
                    // either the panel was out before the visualiser grew, or it was asked for
                    // while the visualiser was full: it comes back once the effects column is
                    // laid out again, because that height sizes the fold-out
                    _lyricsBeforeSpectrum = false;
                    _lyricsAfterSpectrum = false;
                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        UpdateLayout();
                        SetLyricsOpen(true);
                    }), DispatcherPriority.Loaded);
                }
            };

            SpectrumPanel.BeginAnimation(FrameworkElement.HeightProperty, grow);
            EqLower.BeginAnimation(UIElement.OpacityProperty, fade);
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

                // a short taskbar-height strip: back to the spot it was left in, otherwise
                // centred on the top edge the first time
                Rect work = SystemParameters.WorkArea;
                // started straight into the tray, the window was never laid out, so fall back
                // to the width the XAML asked for rather than collapsing to nothing
                double expandedWidth = _expandedBounds.Width > 1 ? _expandedBounds.Width : Width;
                if (expandedWidth < 1) expandedWidth = 1180;

                // a little longer than the full window, so a long track title fits whole
                Width = Math.Min(expandedWidth + 160, work.Width - 16);
                Height = CompactHeight;

                if (_settings.CompactLeft is double savedLeft && _settings.CompactTop is double savedTop)
                {
                    Left = Math.Max(work.Left, Math.Min(savedLeft, work.Right - Width));
                    Top = Math.Max(work.Top, Math.Min(savedTop, work.Bottom - CompactHeight));
                }
                else
                {
                    Left = work.Left + (work.Width - Width) / 2;
                    Top = work.Top;
                }

                Topmost = true;
                SetWindowRounding(false);
                _settings.Compact = true;
                RememberCompactSpot();
            }
            else
            {
                _compact = false;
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

        /// <summary>Keeps the bar on screen and lets it stick to the top edge.</summary>
        private void SnapCompactBar()
        {
            Rect work = SystemParameters.WorkArea;

            Left = Math.Max(work.Left, Math.Min(Left, work.Right - ActualWidth));
            Top = Top <= work.Top + 24
                ? work.Top
                : Math.Max(work.Top, Math.Min(Top, work.Bottom - ActualHeight));

            RememberCompactSpot();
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
            _settings.Save();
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

        /// <summary>
        /// Tray and taskbar icons are drawn in the active colour, so they follow the
        /// theme swatches instead of staying orange.
        /// </summary>
        private void ApplyThemeIcon()
        {
            // the taskbar and title bar keep the original dark tile; the glass housing is an
            // in-app treatment only, for the header and the compact bar
            BitmapSource windowIcon = AppIcon.CreateImageSource(32, glass: false);
            if (windowIcon != null)
            {
                Icon = windowIcon;

                // the header and the compact bar show the same mark, so they follow the theme too
                BitmapSource mark = AppIcon.CreateImageSource(64) ?? windowIcon;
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
