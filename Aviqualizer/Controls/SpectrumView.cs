using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using Aviqualizer.Audio;

namespace Aviqualizer.Controls
{
    /// <summary>
    /// Dense bar spectrum drawn as chunky LED pillars: each column is a stack of wide
    /// rounded blocks in three height bands, dim below the level and lit above it.
    /// Two palettes: the app theme (accent, pale accent, near-white) and the retro
    /// green/yellow/red of the reference clip, toggled by clicking the visualiser.
    /// </summary>
    public sealed class SpectrumView : FrameworkElement
    {
        private const double GreenTop = 0.60;   // the low band ends here, as a fraction of height
        private const double YellowTop = 0.88;  // and the middle band ends here

        private const double DefaultBlockGap = 4.5;
        private const double DefaultBlockHeight = 7.2;

        // 96 bands are too thin to read as LED pillars; the same data is shown as 24
        // wide columns (the peak of each group), like the reference clip. The full-screen
        // view asks for 48: still an even share of the 96 bands, but a denser wall.
        private const int DefaultColumns = 24;
        private const int MaxColumns = 96;
        private int _columns = DefaultColumns;

        // the frequency axis under the bars, shown when the visualiser is spread. Its
        // height matches the stereo meters' caption row + margin, so the bars' foot sits
        // on the same line as the dot columns' foot.
        private const double AxisHeight = 22;

        // The lagging peak cap: it waits at the top for a beat, then steps down one
        // block at a time. Values are in 40 ms timer ticks.
        private const int CapHoldTicks = 3;   // ~120 ms at rest
        private const int CapDropTicks = 1;   // one block every ~40 ms

        private float[] _bars = Array.Empty<float>();
        private float[] _barsLeft = Array.Empty<float>();
        private float[] _barsRight = Array.Empty<float>();

        // Lit blocks per column, plus the cap block that trails behind a fall. The second
        // half of each array is the right channel's ladder.
        private readonly int[] _lit = new int[MaxColumns * 2];
        private readonly int[] _cap = new int[MaxColumns * 2];
        private readonly int[] _wait = new int[MaxColumns * 2];
        private int _steps;

        // [palette][band] — band 0 is the foot, band 2 the peak
        private static readonly SolidColorBrush[][] Lit =
        {
            new SolidColorBrush[3],
            new SolidColorBrush[3]
        };

        private static readonly SolidColorBrush[][] Dim =
        {
            new SolidColorBrush[3],
            new SolidColorBrush[3]
        };

        // one shade darker than Dim[0]: what the window's own visualiser draws above the lit
        // blocks, so the unlit ladder recedes a little. The full-screen wall never uses these,
        // and neither does Retro, which keeps its own green / yellow / red steps exactly.
        private static readonly SolidColorBrush[] DimSoft = new SolidColorBrush[3];

        // the lit colours after the Dim Lights slider has pulled them down, per palette and band
        private readonly SolidColorBrush[][] _litDim =
        {
            new SolidColorBrush[3],
            new SolidColorBrush[3]
        };

        private static Brush AxisBrush;

        private static readonly Typeface AxisFace = new Typeface(UiFont.Family,
            FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);

        private static event EventHandler PaletteChanged;

        private bool _retro;
        private bool _showAxis;
        private bool _mirror;
        private bool _hideUnlit;

        // the tile pitch of the ladder, and how much of the width the bars keep clear at each end
        private double _blockHeight = DefaultBlockHeight;
        private double _blockGap = DefaultBlockGap;
        private double _sidePad;
        private double _barShare = 0.86;
        private double _centerPad;
        private double _mirrorGap;
        private double _topPad;
        private double _verticalShift;
        private int _mirrorRows;
        private int _dropTicks = CapDropTicks;
        private bool _stereo;
        private bool _fadedGradient;
        private bool _hzScale;
        private bool _softUnlit;
        private bool _followDim;
        private double _litDimBuilt = -1;

        /// <summary>False: the app's palette. True: the retro green/yellow/red ladder.</summary>
        public bool Retro
        {
            get => _retro;
            set
            {
                if (_retro == value) return;
                _retro = value;
                InvalidateVisual();
            }
        }

        /// <summary>Draws the frequency scale under the bars, for the spread visualiser.</summary>
        public bool ShowAxis
        {
            get => _showAxis;
            set
            {
                if (_showAxis == value) return;
                _showAxis = value;
                InvalidateVisual();
            }
        }

        /// <summary>
        /// Bars fill only the top half and a faded copy of them hangs below that line: the
        /// full-screen view, where the lower half of the screen is the reflection.
        /// </summary>
        public bool Mirror
        {
            get => _mirror;
            set
            {
                if (_mirror == value) return;
                _mirror = value;
                InvalidateVisual();
            }
        }

        /// <summary>
        /// Draws the unlit steps a shade darker than the palette's own. Only the window's
        /// visualiser asks for this: the full-screen wall and every Retro palette keep their steps.
        /// </summary>
        public bool SoftUnlit
        {
            get => _softUnlit;
            set
            {
                if (_softUnlit == value) return;
                _softUnlit = value;
                InvalidateVisual();
            }
        }

        /// <summary>
        /// Follows the window's Dim Lights slider: the lit blocks are pulled towards the panel's
        /// near-black. The full-screen wall leaves this off, so it keeps its full-brightness colour.
        /// </summary>
        public bool DimLights
        {
            get => _followDim;
            set
            {
                if (_followDim == value) return;
                _followDim = value;
                _litDimBuilt = -1;
                InvalidateVisual();
            }
        }

        /// <summary>Draws the lit blocks alone, with no dark ladder above the working level.</summary>
        public bool HideUnlit
        {
            get => _hideUnlit;
            set
            {
                if (_hideUnlit == value) return;
                _hideUnlit = value;
                InvalidateVisual();
            }
        }

        /// <summary>How many pillars the 96 bands are grouped into.</summary>
        public int ColumnCount
        {
            get => _columns;
            set
            {
                int columns = Math.Clamp(value, 6, MaxColumns);
                if (_columns == columns) return;
                _columns = columns;
                Array.Clear(_lit, 0, _lit.Length);
                Array.Clear(_cap, 0, _cap.Length);
                InvalidateVisual();
            }
        }

        /// <summary>
        /// Height of one LED block. The compact views keep the default pitch; the full-screen
        /// view drops to smaller, tighter tiles so the wall reads as a fine grid.
        /// </summary>
        public double TileHeight
        {
            get => _blockHeight;
            set
            {
                if (Math.Abs(_blockHeight - value) < 0.01) return;
                _blockHeight = Math.Max(1, value);
                InvalidateVisual();
            }
        }

        /// <summary>The air between two blocks.</summary>
        public double TileGap
        {
            get => _blockGap;
            set
            {
                if (Math.Abs(_blockGap - value) < 0.01) return;
                _blockGap = Math.Max(0, value);
                InvalidateVisual();
            }
        }

        /// <summary>
        /// How much of its slot a pillar fills: 1 is solid with no air, the default 0.86 leaves
        /// a thin gap, and the full-screen view goes thinner so the pillars read as separate.
        /// </summary>
        public double BarShare
        {
            get => _barShare;
            set
            {
                if (Math.Abs(_barShare - value) < 0.001) return;
                _barShare = Math.Clamp(value, 0.2, 1);
                InvalidateVisual();
            }
        }

        /// <summary>Share of the width left black at each end, so the bars sit in a frame.</summary>
        public double SidePad
        {
            get => _sidePad;
            set
            {
                if (Math.Abs(_sidePad - value) < 0.001) return;
                _sidePad = Math.Clamp(value, 0, 0.2);
                InvalidateVisual();
            }
        }

        /// <summary>Share of the width left black down the middle, between the two channels.</summary>
        public double CenterPad
        {
            get => _centerPad;
            set
            {
                if (Math.Abs(_centerPad - value) < 0.001) return;
                _centerPad = Math.Clamp(value, 0, 0.2);
                InvalidateVisual();
            }
        }

        /// <summary>
        /// The blank band, in pixels, between the foot of the bars and the first row of the
        /// reflection: the black line under the bars in the reference clip.
        /// </summary>
        public double MirrorGap
        {
            get => _mirrorGap;
            set
            {
                if (Math.Abs(_mirrorGap - value) < 0.5) return;
                _mirrorGap = Math.Max(0, value);
                InvalidateVisual();
            }
        }

        /// <summary>
        /// How long the peak cap waits on a block before stepping down one, in 40 ms ticks.
        /// The full-screen view drops it slowly so the faded rows under it read as a trail.
        /// </summary>
        public int DropTicks
        {
            get => _dropTicks;
            set
            {
                int ticks = Math.Clamp(value, 1, 20);
                if (_dropTicks == ticks) return;
                _dropTicks = ticks;
                InvalidateVisual();
            }
        }

        /// <summary>
        /// How many rows of the reflection to keep, counted from the mirror line: 0 hangs the
        /// whole mirrored ladder, a small number leaves only a short shadow under the bars.
        /// </summary>
        public int MirrorRows
        {
            get => _mirrorRows;
            set
            {
                if (_mirrorRows == value) return;
                _mirrorRows = Math.Max(0, value);
                InvalidateVisual();
            }
        }

        /// <summary>
        /// Pushes the whole wall down by this many pixels, reflection and all: the bars and
        /// their mirror sit a little below the middle of the screen rather than straddling it.
        /// </summary>
        public double VerticalShift
        {
            get => _verticalShift;
            set
            {
                if (Math.Abs(_verticalShift - value) < 0.5) return;
                _verticalShift = Math.Clamp(value, -400, 400);
                InvalidateVisual();
            }
        }

        /// <summary>
        /// Share of the height left black above the tallest possible bar: it shrinks the whole
        /// ladder without moving its foot, so the wall sits smaller on the screen.
        /// </summary>
        public double TopPad
        {
            get => _topPad;
            set
            {
                if (Math.Abs(_topPad - value) < 0.001) return;
                _topPad = Math.Clamp(value, 0, 0.45);
                InvalidateVisual();
            }
        }

        /// <summary>
        /// Left channel in the left half and right channel in the right half, both ladders
        /// complete spectra of their own, meeting at a black seam.
        /// </summary>
        public bool Stereo
        {
            get => _stereo;
            set
            {
                if (_stereo == value) return;
                _stereo = value;
                InvalidateVisual();
            }
        }

        /// <summary>
        /// Colours every pillar across its own height, green at the foot through yellow and
        /// orange to a red tip, in the faded retro hues of the reference clip: all three
        /// colours read on every bar, however short it is.
        /// </summary>
        public bool FadedGradient
        {
            get => _fadedGradient;
            set
            {
                if (_fadedGradient == value) return;
                _fadedGradient = value;
                InvalidateVisual();
            }
        }

        /// <summary>
        /// One pillar per equaliser band, on the app's own Hz scale instead of an even share
        /// of the 96 analysis bars. With <see cref="Stereo"/> the halves mirror each other
        /// about the middle, so the bass meets at the centre and 16 kHz sits at both edges.
        /// </summary>
        public bool HzScale
        {
            get => _hzScale;
            set
            {
                if (_hzScale == value) return;
                _hzScale = value;
                Array.Clear(_lit, 0, _lit.Length);
                Array.Clear(_cap, 0, _cap.Length);
                InvalidateVisual();
            }
        }

        /// <summary>The height the pillars may use, i.e. everything but the axis strip.</summary>
        private double LadderHeight => Math.Max(0, ActualHeight - (_showAxis ? AxisHeight : 0));

        /// <summary>
        /// The ladder's own height: the mirror takes the lower half for the reflection, so the
        /// bars only get the top half there, less the blank band under their foot.
        /// </summary>
        private double Ladder => _mirror
            ? Math.Max(0, (ActualHeight - _mirrorGap) / 2)
            : LadderHeight;

        /// <summary>The height the bars may actually reach: the ladder, less the black above it.</summary>
        private double LadderSpan => Math.Max(0, Ladder - ActualHeight * _topPad);

        static SpectrumView()
        {
            RebuildBrushes();
            Theme.Changed += (_, __) =>
            {
                RebuildBrushes();
                PaletteChanged?.Invoke(null, EventArgs.Empty);
            };
        }

        private static void RebuildBrushes()
        {
            RebuildFaded();

            // theme palette: orange-referenced so every palette rotates with the UI
            Lit[0][0] = Frozen(Theme.Shift(Color.FromRgb(0xFF, 0x8A, 0x22)));
            Lit[0][1] = Frozen(Theme.Shift(Color.FromRgb(0xFF, 0xC4, 0x6A)));
            Lit[0][2] = Frozen(Theme.Shift(Color.FromRgb(0xFF, 0xF6, 0xEA)));

            // the blocks behind each band keep that band's own tone, as the slim bar's ladder
            // does: a dark foot, a muted middle and a pale tip, so an unlit panel still reads in
            // the three colours the bars light up in. Retro is untouched: it draws its own steps.
            for (int band = 0; band < 3; band++) Dim[0][band] = Frozen(Behind(Lit[0][band].Color));

            // the same steps, a shade darker: the window's unlit ladder above the lit blocks
            for (int band = 0; band < DimSoft.Length; band++)
            {
                Color step = Dim[0][band].Color;
                DimSoft[band] = Frozen(Color.FromRgb(
                    (byte)Math.Round(step.R * 0.82),
                    (byte)Math.Round(step.G * 0.82),
                    (byte)Math.Round(step.B * 0.82)));
            }

            // retro palette: the clip's green / yellow / red with its dark unlit steps
            Lit[1][0] = Frozen(Color.FromRgb(0x22, 0xD4, 0x0F));
            Lit[1][1] = Frozen(Color.FromRgb(0xFF, 0xD4, 0x00));
            Lit[1][2] = Frozen(Color.FromRgb(0xFF, 0x2A, 0x14));

            Dim[1][0] = Frozen(Color.FromRgb(0x0A, 0x2E, 0x06));
            Dim[1][1] = Frozen(Color.FromRgb(0x3C, 0x32, 0x00));
            Dim[1][2] = Frozen(Color.FromRgb(0x3A, 0x08, 0x06));

            // the axis labels read as secondary text, exactly like the ten Hz labels
            // under the faders
            AxisBrush = Theme.IsRetro
                ? Frozen(Color.FromArgb(0xB0, Theme.RetroRed.R, Theme.RetroRed.G, Theme.RetroRed.B))
                : Frozen(Theme.Shift(Color.FromRgb(0x8E, 0x6C, 0x55)));
        }

        public SpectrumView()
        {
            SizeChanged += (_, __) => InvalidateVisual();
            PaletteChanged += (_, __) =>
            {
                // the dimmed lit brushes are built from the palette's brushes: drop them here
                _litDimBuilt = -1;
                InvalidateVisual();
            };
            Theme.DimChanged += (_, __) =>
            {
                if (!_followDim) return;
                _litDimBuilt = -1;
                InvalidateVisual();
            };
            IsHitTestVisible = false;   // the border around it takes the clicks
        }

        public void SetBars(float[] bars)
        {
            if (bars == null || bars.Length == 0) return;
            _bars = bars;
            Follow(0, bars);
            InvalidateVisual();
        }

        /// <summary>Both channels at once, for the full-screen stereo ladder.</summary>
        public void SetStereo(float[] left, float[] right)
        {
            if (left == null || right == null || left.Length == 0 || right.Length == 0) return;
            _barsLeft = left;
            _barsRight = right;
            Follow(0, left);
            Follow(1, right);
            InvalidateVisual();
        }

        /// <summary>Advances the lit height and the lagging peak cap of one ladder.</summary>
        private void Follow(int group, float[] bars)
        {
            SyncSteps(StepsFor(LadderSpan));

            int head = group * MaxColumns;

            if (_hzScale)
            {
                // one pillar per band, the left half running 16 kHz down to 63 Hz so the two
                // channels meet at the bass in the middle of the screen
                int columns = Math.Min(HzColumns(), bars.Length);
                for (int i = 0; i < columns; i++)
                {
                    int band = BandFor(i, columns, group);
                    (int lo, int hi) = BandRange(band, bars.Length);
                    float peak = 0f;
                    for (int b = lo; b < hi; b++) peak = Math.Max(peak, bars[b]);
                    FollowStep(head + i, peak);
                }

                return;
            }

            int grouped = Math.Min(_columns, bars.Length);
            int perColumn = Math.Max(1, bars.Length / grouped);

            for (int i = 0; i < grouped; i++)
            {
                float peak = 0f;
                int from = i * perColumn;
                int to = i == grouped - 1 ? bars.Length : from + perColumn;
                for (int b = from; b < to; b++) peak = Math.Max(peak, bars[b]);

                FollowStep(head + i, peak);
            }
        }

        /// <summary>
        /// How many pillars the Hz scale asks for: one per band in each channel half, or a
        /// mirrored pair of them when the view shows a single spectrum.
        /// </summary>
        private int HzColumns()
        {
            int bands = AudioProcessor.BandFreqs.Length;
            return Math.Min(_columns, _stereo ? bands : bands * 2);
        }

        /// <summary>
        /// The band a pillar shows. The left half counts down from 16 kHz to 63 Hz and the
        /// right half counts back up, so the bass meets in the middle of the screen — the same
        /// order in the app's own visualiser as in the full-screen view.
        /// </summary>
        private int BandFor(int i, int columns, int group)
        {
            if (_stereo) return group == 0 ? columns - 1 - i : i;

            int half = columns / 2;
            return i < half ? half - 1 - i : i - half;
        }

        /// <summary>
        /// The slice of the 96 log-spaced bars that belongs to one equaliser band: from the
        /// midpoint to its lower neighbour round to the midpoint to its upper one.
        /// </summary>
        private static (int Lo, int Hi) BandRange(int band, int bars)
        {
            double[] freq = AudioProcessor.BandFreqs;
            double span = Math.Log(16000.0 / 32.0);

            int Index(double hz) => (int)Math.Round(bars * Math.Log(hz / 32.0) / span);

            int lo = band <= 0 ? 0 : Index(Math.Sqrt(freq[band - 1] * freq[band]));
            int hi = band >= freq.Length - 1 ? bars : Index(Math.Sqrt(freq[band] * freq[band + 1]));
            lo = Math.Clamp(lo, 0, bars - 1);
            hi = Math.Clamp(hi, lo + 1, bars);
            return (lo, hi);
        }

        /// <summary>Advances the lit height and the lagging peak cap of one pillar.</summary>
        private void FollowStep(int at, float peak)
        {
            int lit = LitFor(peak, _steps);
            _lit[at] = lit;

            if (lit >= _cap[at])
            {
                // the cap rides up with the bar and starts its wait again
                _cap[at] = lit;
                _wait[at] = CapHoldTicks;
            }
            else if (_wait[at] > 0)
            {
                _wait[at]--;
            }
            else
            {
                // hold is over: peel off one block (never below the bar)
                _cap[at] = Math.Max(lit, _cap[at] - 1);
                _wait[at] = _dropTicks;
            }
        }

        private int StepsFor(double h)
            => Math.Clamp((int)Math.Round((h + _blockGap) / (_blockHeight + _blockGap)), 6, 96);

        private static int LitFor(float value, int steps)
        {
            int lit = (int)Math.Round(Math.Clamp(value, 0, 1) * steps);
            return lit <= 0 && value > 0.01f ? 1 : lit;
        }

        /// <summary>Re-maps the held levels when the ladder gains or loses rows.</summary>
        private void SyncSteps(int steps)
        {
            if (steps == _steps) return;

            if (_steps > 0)
            {
                for (int i = 0; i < _lit.Length; i++)
                {
                    _lit[i] = (int)Math.Round(_lit[i] * (double)steps / _steps);
                    _cap[i] = (int)Math.Round(_cap[i] * (double)steps / _steps);
                }
            }

            _steps = steps;
        }

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth;

            // the mirror needs the lower half for the reflection, so the ladder itself only
            // gets the top half of the element
            double h = Ladder;
            float[] first = _stereo ? _barsLeft : _bars;
            float[] second = _stereo ? _barsRight : _bars;
            if (w <= 4 || h <= 8 || first.Length == 0 || second.Length == 0) return;

            // Keep the compact viewer's block proportions at any height: a fixed block
            // and gap, with the ladder simply gaining more steps when the visualiser
            // is expanded. Scaling the blocks with the height turned them into squares.
            // the bars reach only as high as the span allows: the rest of the ladder is the
            // black band above them
            double span = LadderSpan;
            int steps = StepsFor(span);
            SyncSteps(steps);
            double gap = _blockGap;
            double stepHeight = (span - gap * (steps - 1)) / steps;
            if (stepHeight < 1) return;

            int columns = _hzScale
                ? Math.Min(HzColumns(), first.Length)
                : Math.Min(_columns, first.Length);
            int groups = _stereo ? 2 : 1;

            // the frame the bars sit in: black at both ends, as in the reference clip, and
            // the seam where the two channels meet
            double pad = w * _sidePad;
            double centre = w * _centerPad * (groups - 1);
            double groupWidth = (w - pad * 2 - centre) / groups;
            double slot = groupWidth / columns;
            // 0.86 leaves half the air between columns the old 0.72 did (6 px instead of
            // 12 px at this width): the pillars read as one LED wall rather than pendants
            // the ceiling is for the compact views (where a column is ~35 px); the full-screen
            // view asks for a much wider tile and must not be cut back to a ribbon
            double barWidth = Math.Clamp(slot * _barShare, 1.5, 160.0);
            double inset = (slot - barWidth) / 2;

            int palette = _retro ? 1 : 0;

            void DrawLadder(bool reflected)
            {
                for (int g = 0; g < groups; g++)
                {
                    double groupX = pad + g * (groupWidth + centre);
                    int head = g * MaxColumns;

                    for (int i = 0; i < columns; i++)
                    {
                        int lit = Math.Min(_lit[head + i], steps);
                        int cap = Math.Min(_cap[head + i], steps - 1);
                        double x = groupX + i * slot + inset;

                        for (int s = 0; s < steps; s++)
                        {
                            // only the first few rows of the reflection are kept: a short
                            // shadow of the bars rather than a second ladder
                            if (reflected && _mirrorRows > 0 && s >= _mirrorRows) continue;

                            // the cap block sits above the bar — attached to its top at rest,
                            // alone in the air while it falls
                            bool on = s < lit || s == cap;

                            // the full-screen view keeps the faded steps only under the dropped
                            // cap; everything above that stays black
                            if (!on && _hideUnlit && s > cap) continue;

                            double y = h - (s + 1) * stepHeight - s * gap;
                            // reflected: the same block, flipped about the foot of the bars,
                            // one blank band lower
                            if (reflected) y = h * 2 - y - stepHeight + _mirrorGap;

                            dc.DrawRectangle(BlockBrush(palette, s, lit, cap, on), null,
                                new Rect(x, y, barWidth, stepHeight));
                        }
                    }
                }
            }

            bool shifted = _verticalShift != 0;
            if (shifted) dc.PushTransform(new TranslateTransform(0, _verticalShift));

            DrawLadder(false);

            if (_mirror)
            {
                // the bars' foot is the mirror line: the same pillars hang under it, fading to
                // the black as they fall, so the lit top half stays the one that reads
                // the fade has to end where the reflection ends — spread over the whole ladder it
                // barely dimmed across the rows that are actually drawn, and the brighter blocks
                // deep in the mirror then outshone the green ones at the waterline
                int deepest = 0;
                for (int g = 0; g < groups; g++)
                {
                    int head = g * MaxColumns;
                    for (int i = 0; i < columns; i++)
                    {
                        int rows = Math.Max(
                            Math.Min(_lit[head + i], steps),
                            Math.Min(_cap[head + i], steps - 1) + 1);
                        if (rows > deepest) deepest = rows;
                    }
                }
                if (_mirrorRows > 0) deepest = Math.Min(deepest, _mirrorRows);

                double tail = deepest > 0
                    ? deepest * (stepHeight + gap) - gap
                    : stepHeight;

                var fade = new LinearGradientBrush
                {
                    MappingMode = BrushMappingMode.Absolute,
                    StartPoint = new Point(0, h + _mirrorGap),
                    EndPoint = new Point(0, h + _mirrorGap + tail)
                };
                // like water: the clearest mirror is the one touching the bars, and every row
                // below it is a step duller, so the surface reads bright and the depth goes black
                fade.GradientStops.Add(new GradientStop(Color.FromArgb(0x43, 0, 0, 0), 0));
                fade.GradientStops.Add(new GradientStop(Color.FromArgb(0x25, 0, 0, 0), 0.2));
                fade.GradientStops.Add(new GradientStop(Color.FromArgb(0x12, 0, 0, 0), 0.4));
                fade.GradientStops.Add(new GradientStop(Color.FromArgb(0x08, 0, 0, 0), 0.6));
                fade.GradientStops.Add(new GradientStop(Color.FromArgb(0x03, 0, 0, 0), 0.78));
                fade.GradientStops.Add(new GradientStop(Color.FromArgb(0x01, 0, 0, 0), 0.9));
                fade.GradientStops.Add(new GradientStop(Color.FromArgb(0x00, 0, 0, 0), 1));
                fade.Freeze();

                dc.PushOpacityMask(fade);
                DrawLadder(true);
                dc.Pop();
            }

            if (shifted) dc.Pop();

            if (_showAxis) DrawAxis(dc, w, h);
        }

        /// <summary>
        /// The block's colour: the app's three bands in the compact views, or the reference
        /// clip's faded ramp spread across the pillar's own height in the full-screen view.
        /// </summary>
        private Brush BlockBrush(int palette, int s, int lit, int cap, bool on)
        {
            if (!_fadedGradient)
            {
                // s counts up from the foot, so the palette bands match the picture:
                // green at the bottom, yellow in the middle, red at the peak
                float height = _steps > 1 ? s / (float)(_steps - 1) : 0f;
                int band = height < GreenTop ? 0 : height < YellowTop ? 1 : 2;
                return on
                    ? LitBrush(palette, band)
                    : _softUnlit && palette == 0 ? DimSoft[band] : Dim[palette][band];
            }

            // how far up its own pillar the block sits: 0 at the foot, 1 at the tip, so the
            // green, the yellow and the red are all on screen even on a short bar
            float lift = lit > 1 ? s / (float)(lit - 1) : 1f;

            // the faded steps left behind by a dropping cap run the ramp over their own
            // length: red up at the cap, green down where they meet the working top
            if (!on)
            {
                float steps = Math.Max(1, cap - lit);
                float drop = Math.Clamp((s - lit) / steps, 0, 1);
                return FadedDim[(int)Math.Round(drop * (FadedDim.Length - 1))];
            }

            int stop = (int)Math.Round(Math.Clamp(lift, 0, 1) * (Faded.Length - 1));
            return Faded[stop];
        }

        /// <summary>
        /// The lit colour of a band, pulled down by the Dim Lights slider when this view follows it.
        /// Rebuilt only when the level moves, so drawing a frame never allocates brushes.
        /// </summary>
        private Brush LitBrush(int palette, int band)
        {
            if (!_followDim || Theme.DimLights <= 0) return Lit[palette][band];

            double level = Theme.DimLights;
            if (Math.Abs(level - _litDimBuilt) > 0.0005)
            {
                _litDimBuilt = level;
                for (int p = 0; p < _litDim.Length; p++)
                {
                    for (int b = 0; b < _litDim[p].Length; b++)
                        _litDim[p][b] = Frozen(Theme.Dim(Lit[p][b].Color));
                }
            }

            return _litDim[palette][band];
        }

        /// <summary>
        /// The band labels, under the pillars they belong to: each label sits in the middle of
        /// its pillar's slot, so the mirrored order reads straight off the scale.
        /// </summary>
        private void DrawAxis(DrawingContext dc, double w, double top)
        {
            double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
            int bands = AudioProcessor.BandFreqs.Length;
            int columns = _hzScale ? HzColumns() : bands;
            int groups = _stereo ? 2 : 1;

            double pad = w * _sidePad;
            double centre = w * _centerPad * (groups - 1);
            double groupWidth = (w - pad * 2 - centre) / groups;
            double slot = groupWidth / columns;

            for (int g = 0; g < groups; g++)
            {
                double groupX = pad + g * (groupWidth + centre);

                for (int i = 0; i < columns; i++)
                {
                    int band = _hzScale ? BandFor(i, columns, g) : i;

                    var text = new FormattedText(FormatHz(AudioProcessor.BandFreqs[band]),
                        CultureInfo.InvariantCulture, FlowDirection.LeftToRight, AxisFace, 10.5, AxisBrush, dpi);

                    double x = groupX + slot * (i + 0.5);

                    // sat on the foot of the strip, on the bars' own line
                    dc.DrawText(text, new Point(x - text.Width / 2, top + AxisHeight - text.Height + 3));
                }
            }
        }

        private static string FormatHz(double hz)
            => hz >= 1000
                ? (hz / 1000.0).ToString("0.00", CultureInfo.InvariantCulture) + " kHz"
                : hz.ToString("0", CultureInfo.InvariantCulture) + " Hz";

        /// <summary>
        /// The faded retro ramp of the reference clip, sampled off it: a dark green foot, a
        /// yellow waist, an orange shoulder and a red tip.
        /// </summary>
        private static readonly (double At, byte R, byte G, byte B)[] FadedRetroStops =
        {
            (0.00, 0x22, 0xA5, 0x00),
            (0.20, 0x57, 0xB8, 0x02),
            (0.36, 0x94, 0xC8, 0x0A),
            (0.50, 0xCE, 0xD1, 0x09),
            (0.58, 0xE9, 0xD6, 0x03),
            (0.72, 0xEA, 0x98, 0x05),
            (0.84, 0xEF, 0x60, 0x04),
            (0.93, 0xEF, 0x30, 0x05),
            (1.00, 0xFF, 0x05, 0x05)
        };

        /// <summary>
        /// The same ramp for the hue themes, written in the orange reference palette so the
        /// palette rotation turns it into that theme's own colour: a dark ember foot, the
        /// accent, then the pale and near-white tops the compact spectrum already uses.
        /// </summary>
        private static readonly (double At, byte R, byte G, byte B)[] FadedTintedStops =
        {
            (0.00, 0x4A, 0x1C, 0x04),
            (0.16, 0x8A, 0x36, 0x06),
            (0.34, 0xC2, 0x58, 0x0E),
            (0.52, 0xEF, 0x7C, 0x1C),
            (0.66, 0xFF, 0x8A, 0x22),
            (0.84, 0xFF, 0xAC, 0x50),
            (1.00, 0xFF, 0xD9, 0xA0)
        };

        private static SolidColorBrush[] Faded = Array.Empty<SolidColorBrush>();

        /// <summary>The same ramp, dimmed: the unlit steps that sit under a dropped cap.</summary>
        private static SolidColorBrush[] FadedDim = Array.Empty<SolidColorBrush>();

        /// <summary>
        /// Builds the ramp for the live palette: the clip's own colours in Retro, the palette's
        /// rotation of the ember ramp everywhere else, so the full-screen wall is never retro
        /// green on a blue or pink app.
        /// </summary>
        private static void RebuildFaded()
        {
            bool retro = Theme.IsRetro;
            var stops = retro ? FadedRetroStops : FadedTintedStops;

            const int count = 64;
            var ramp = new SolidColorBrush[count];
            var dim = new SolidColorBrush[count];

            for (int i = 0; i < count; i++)
            {
                double at = i / (double)(count - 1);
                var hi = stops[stops.Length - 1];
                var lo = stops[0];

                for (int k = 0; k < stops.Length - 1; k++)
                {
                    if (at < stops[k + 1].At) { lo = stops[k]; hi = stops[k + 1]; break; }
                }

                double span = Math.Max(1e-6, hi.At - lo.At);
                double f = Math.Clamp((at - lo.At) / span, 0, 1);

                var mixed = Color.FromRgb(
                    (byte)Math.Round(lo.R + (hi.R - lo.R) * f),
                    (byte)Math.Round(lo.G + (hi.G - lo.G) * f),
                    (byte)Math.Round(lo.B + (hi.B - lo.B) * f));

                Color colour = retro ? mixed : Theme.Shift(mixed);
                ramp[i] = Frozen(colour);
                dim[i] = Frozen(Color.FromRgb(
                    (byte)(colour.R * 0.22), (byte)(colour.G * 0.22), (byte)(colour.B * 0.22)));
            }

            Faded = ramp;
            FadedDim = dim;
        }

        /// <summary>A lit tone as the block behind it is drawn: dark, but keeping the tone's hue.</summary>
        private static Color Behind(Color tone) => Color.FromRgb(
            (byte)Math.Round(tone.R * 0.22 + 4),
            (byte)Math.Round(tone.G * 0.22 + 4),
            (byte)Math.Round(tone.B * 0.22 + 4));

        private static SolidColorBrush Frozen(Color c)
        {
            var brush = new SolidColorBrush(c);
            brush.Freeze();
            return brush;
        }
    }
}
