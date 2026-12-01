using System;

namespace Aviqualizer.Audio
{
    // =====================================================================================
    //  FxSound DSP engine, ported to C# from the AGPL-3.0 FxSound source
    //  (github.com/fxsound2/fxsound-app, dsp/ and the DSP tutorial's line-by-line JS port).
    //
    //  Chain, in engine order:
    //    EQ stage   : 10 peaking bands -> master gain x balance -> (normalisation, fixed off)
    //                 -> volume leveling
    //    effects    : clarity (aural exciter) -> ambience (plate reverb) -> surround (mid/side)
    //                 -> bass boost (90 Hz bell) -> dynamic boost (look-ahead limiter, always on)
    // =====================================================================================

    /// <summary>One biquad in transposed direct form II, state for both channels.</summary>
    internal sealed class SosSection
    {
        public bool On;
        public double B0 = 1, B1, B2, A1, A2;
        public double L1, L2, R1, R2;

        public void Reset()
        {
            L1 = L2 = R1 = R2 = 0;
        }

        public double ProcessL(double x)
        {
            double y = L1 + B0 * x;
            L1 = (x - y) * B1 + L2;
            L2 = B2 * x - A2 * y;
            return y;
        }

        public double ProcessR(double x)
        {
            double y = R1 + B0 * x;
            R1 = (x - y) * B1 + R2;
            R2 = B2 * x - A2 * y;
            return y;
        }
    }

    /// <summary>FxSound's parametric peaking design (FiltCalcBiqd.cpp).</summary>
    internal static class FxFilterDesign
    {
        /// <summary>Band centres for a 10-band layout.</summary>
        public static readonly double[] BandFreqs =
        {
            62.5, 115.734, 214.311, 396.85, 734.867, 1360.79, 2519.84, 4666.12, 8640.48, 16000.0
        };

        /// <summary>Q shared by every band: derived from the band spacing, times the user's filter Q.</summary>
        public static double BandQ(double qMultiplier)
        {
            double r = Math.Pow(16000.0 / 62.5, 1.0 / (BandFreqs.Length - 1));
            double q = Math.Sqrt(r) / (r - 1.0) * qMultiplier;
            return Math.Max(1.0, q);
        }

        private static double Bw2Angle(double a, double bandwidth)
        {
            double twoPi = 2 * Math.PI;
            double t = Math.Tan(twoPi * bandwidth);
            double a2 = a * a;
            double a4 = a2 * a2;

            double d = 2 * a2 * t;
            double sn = (1 + a4) * t;
            double cs = 1 - a4;
            double mag = Math.Sqrt(sn * sn + cs * cs);
            d /= mag;

            double delta = Math.Atan2(sn, cs);
            double asnd = Math.Asin(Math.Clamp(d, -1.0, 1.0));
            double theta = 0.5 * ((Math.PI - asnd) - delta);
            double tmp = 0.5 * (asnd - delta);
            if (tmp > 0 && tmp < theta) theta = tmp;
            if (bandwidth >= 0.5) theta = 0.005;

            return theta / twoPi;
        }

        public static SosSection Peaking(double fs, double centerFreq, double boostDb, double q)
        {
            var section = new SosSection { On = false };
            if (Math.Abs(boostDb) < 1e-9) return section;

            // the engine narrows Q for very low bands and for small boosts/cuts
            if (centerFreq < 60)
            {
                double maxQ = (centerFreq - 20) * (19.0 / 40.0) + 1;
                if (q > maxQ) q = maxQ;
            }

            double absBoost = Math.Abs(boostDb);
            if (absBoost < 6)
            {
                double maxQ = absBoost * ((20.0 - 0.2) / 6.0) + 0.2;
                if (q > maxQ) q = maxQ;
            }

            double center = centerFreq / fs;
            double bandwidth = center / q;

            double a = Math.Tan(Math.PI * (center - 0.25));
            double asq = a * a;
            double amp = Math.Pow(10.0, boostDb / 20.0);

            double f;
            if (boostDb < 6 && boostDb > -6) f = Math.Sqrt(amp);
            else if (amp > 1) f = amp / Math.Sqrt(2.0);
            else f = amp * Math.Sqrt(2.0);

            double xfmbw = Bw2Angle(a, bandwidth);
            double c = 1 / Math.Tan(2 * Math.PI * xfmbw);
            double f2 = f * f;
            double tmp = amp * amp - f2;
            double alphad = Math.Abs(tmp) <= 1.65436e-24
                ? c
                : Math.Sqrt(c * c * (f2 - 1) / tmp);
            double alphan = amp * alphad;

            double a2Plus1 = 1 + asq;
            double minusA2Plus1 = 1 - asq;

            double b0 = a2Plus1 + alphan * minusA2Plus1;
            double b1 = 4 * a;
            double b2 = a2Plus1 - alphan * minusA2Plus1;
            double a0 = a2Plus1 + alphad * minusA2Plus1;
            double a2 = a2Plus1 - alphad * minusA2Plus1;

            double recip = 1 / a0;
            section.On = true;
            section.B0 = b0 * recip;
            section.B1 = b1 * recip;
            section.B2 = b2 * recip;
            section.A1 = b1 * recip; // the design shares b1 with a1
            section.A2 = a2 * recip;
            return section;
        }
    }

    /// <summary>Volume Leveling (SosProcess.cpp): steers loudness toward a target RMS.</summary>
    internal sealed class FxVolumeLeveler
    {
        private const int HistorySize = 6;
        private const int PeakWindowSize = 30;

        private const double Ceiling = 1.0;
        private const double AttackAlpha = 0.10;
        private const double ReleaseAlphaFast = 0.05;
        private const double ReleaseAlphaSlow = 0.02;
        private const double ReleaseGapThreshold = 0.15;
        private const double PredictionStrength = 0.35;
        private const double PredictionClamp = 0.15;
        private const double PredictionMissRatio = 0.35;
        private const double SidechainHpfHz = 120.0;
        private const double ToneLowHz = 180.0;
        private const double ToneBodyHz = 1200.0;
        private const double TonePresenceHz = 4500.0;
        private const double MinRatioPerBuffer = 0.8912509381337456;
        private const double TonalityDbRange = 7.0;
        private const double TonalitySmoothing = 0.08;
        private const double MuffledTargetBoost = 0.12;
        private const double ClearTargetReduction = 0.18;
        private const double ClearCeilingReduction = 0.08;
        private const double HeadroomTimeSeconds = 60.0;
        private const double HeadroomTargetBoost = 0.08;
        private const double HeadroomTargetReduction = 0.14;
        private const double HeadroomComfortThreshold = 0.18;
        private const double HeadroomNearCeilingThreshold = 0.985;
        private const double HeadroomHitThreshold = 0.002;
        private const double VeryQuietRmsThreshold = 0.035;
        private const double QuietAudiblePeakThreshold = 0.0035;
        private const double QuietFullBoostPeak = 0.02;
        private const double QuietMaxGain = 10.0;
        private const double QuietReleaseAlpha = 0.18;
        private const double QuietActivationSeconds = 10.0;
        private const double QuietActivationRampSeconds = 2.0;
        private const double QuietFloorReleaseRmsThreshold = 0.06;
        private const double QuietFloorReleaseAlpha = 0.02;
        private const double QuietFloorSilenceDecayAlpha = 0.08;
        private const double QuietPeakBucketSeconds = 1.0;
        private const double QuietPeakTargetRatio = 0.98;
        private const double QuietPeakFloorRaiseTimeSeconds = 6.0;

        private double _fs = 48000;
        private bool _coefReady;

        private double _gain = 1;
        private readonly double[] _powerHistory = new double[HistorySize];
        private double _powerSum;
        private int _powerIndex, _powerCount;
        private double _prevAvg, _prevPred;

        private double _scAlpha, _lowA, _bodyA, _presA;
        private readonly double[] _scPrevIn = new double[2];
        private readonly double[] _scPrevOut = new double[2];
        private readonly double[,] _tone = new double[2, 3];

        private double _tonality, _headroom, _quietDuration, _quietFloor = 1;
        private readonly double[] _peakHistory = new double[PeakWindowSize];
        private int _peakIndex, _peakCount;
        private double _bucketMax, _bucketSeconds;

        public double Gain => _gain;

        public void Configure(double sampleRate)
        {
            _fs = sampleRate;
            _coefReady = false;
            Reset();
        }

        public void Reset()
        {
            _gain = 1;
            Array.Clear(_powerHistory, 0, _powerHistory.Length);
            _powerSum = 0;
            _powerIndex = _powerCount = 0;
            _prevAvg = _prevPred = 0;
            Array.Clear(_scPrevIn, 0, 2);
            Array.Clear(_scPrevOut, 0, 2);
            Array.Clear(_tone, 0, _tone.Length);
            _tonality = _headroom = _quietDuration = 0;
            _quietFloor = 1;
            Array.Clear(_peakHistory, 0, _peakHistory.Length);
            _peakIndex = _peakCount = 0;
            _bucketMax = _bucketSeconds = 0;
        }

        private static double OnePoleAlpha(double cutoff, double fs)
        {
            double dt = 1 / fs;
            double rc = 1 / (2 * Math.PI * cutoff);
            return dt / (rc + dt);
        }

        private static double Clamp(double v, double lo, double hi) => Math.Max(lo, Math.Min(v, hi));

        private void UpdateCoefficients()
        {
            double dt = 1 / _fs;
            double rc = 1 / (2 * Math.PI * SidechainHpfHz);
            _scAlpha = rc / (rc + dt);
            _lowA = OnePoleAlpha(ToneLowHz, _fs);
            _bodyA = OnePoleAlpha(ToneBodyHz, _fs);
            _presA = OnePoleAlpha(TonePresenceHz, _fs);
            _coefReady = true;
        }

        /// <summary>Applies the leveling gain to an interleaved stereo buffer, in place.</summary>
        public void Process(float[] buf, int n, int ch, double targetRms)
        {
            if (targetRms <= 0 || n <= 0 || ch <= 0)
            {
                _gain = 1;
                return;
            }

            if (!_coefReady) UpdateCoefficients();

            double sumSquares = 0, peak = 0, low = 0, body = 0, pres = 0, air = 0;
            int idx = 0;

            for (int s = 0; s < n; s++, idx += ch)
            {
                for (int c = 0; c < ch && c < 2; c++)
                {
                    double value = buf[idx + c];
                    double sc = _scAlpha * ((_scPrevOut[c] + value) - _scPrevIn[c]);
                    _scPrevIn[c] = value;
                    _scPrevOut[c] = sc;

                    sumSquares += sc * sc;
                    double av = Math.Abs(sc);
                    if (av > peak) peak = av;

                    _tone[c, 0] += _lowA * (value - _tone[c, 0]);
                    _tone[c, 1] += _bodyA * (value - _tone[c, 1]);
                    _tone[c, 2] += _presA * (value - _tone[c, 2]);

                    double lb = _tone[c, 0];
                    double bb = _tone[c, 1] - _tone[c, 0];
                    double pb = _tone[c, 2] - _tone[c, 1];
                    double ab = value - _tone[c, 2];

                    low += lb * lb;
                    body += bb * bb;
                    pres += pb * pb;
                    air += ab * ab;
                }
            }

            int analyzed = Math.Min(ch, 2);
            double currentPower = sumSquares / (n * analyzed);
            double currentRms = Math.Sqrt(currentPower);

            double gainStart = _gain;
            double gainEnd = gainStart;
            double hReduce = Math.Max(_headroom, 0);
            double hBoost = Math.Max(-_headroom, 0);
            double floor = Math.Max(_quietFloor, 1);
            double quietBefore = _quietDuration;

            double num = pres + air * 0.75 + 1e-12;
            double den = body * 1.15 + low * 0.85 + 1e-12;
            double tonalityDb = 10.0 * Math.Log10(num / den);
            double targetTonality = Clamp(tonalityDb / TonalityDbRange, -1, 1);
            _tonality = _tonality * (1 - TonalitySmoothing) + targetTonality * TonalitySmoothing;

            double clear = Math.Max(_tonality, 0);
            double muffled = Math.Max(-_tonality, 0);
            double dur = n / _fs;

            double upAuth = Clamp((1 - hReduce * 1.5) + hBoost * 0.25, 0, 1);
            double downAuth = Clamp(0.35 + upAuth * 0.65, 0.35, 1);
            double gMuffled = muffled * upAuth;
            double gClear = clear * downAuth;

            double effTarget = targetRms * ((1 + gMuffled * MuffledTargetBoost)
                - gClear * ClearTargetReduction
                + hBoost * HeadroomTargetBoost
                - hReduce * HeadroomTargetReduction);
            double ceiling = Clamp(Ceiling * (1 - gClear * ClearCeilingReduction), 0.92, Ceiling);
            double maxGainCap = Math.Max(effTarget / 0.125, floor);

            if (_powerCount == HistorySize)
                _powerSum -= _powerHistory[_powerIndex];
            else
                _powerCount++;

            _powerHistory[_powerIndex] = currentPower;
            _powerSum += currentPower;
            _powerIndex = (_powerIndex + 1) % HistorySize;

            double averaged = currentRms;
            if (_powerCount > 0) averaged = Math.Sqrt(_powerSum / _powerCount);

            double predicted = averaged;
            bool missed = false;
            if (_prevAvg > 1e-6)
            {
                double pd = _prevPred - _prevAvg;
                double ad = averaged - _prevAvg;
                double missThreshold = Math.Max(_prevAvg * 0.01, 1e-5);
                if (Math.Abs(pd) > missThreshold)
                {
                    bool wrong = pd * ad < 0;
                    bool overshot = Math.Abs(ad) < Math.Abs(pd) * PredictionMissRatio;
                    if (wrong || overshot) missed = true;
                }
            }

            if (_prevAvg > 1e-6)
            {
                double gradient = averaged - _prevAvg;
                predicted += gradient * PredictionStrength;
                predicted = Clamp(predicted, averaged * (1 - PredictionClamp), averaged * (1 + PredictionClamp));
            }

            if (missed) predicted = averaged;
            predicted = Math.Max(predicted, 1e-6);
            _prevAvg = averaged;
            _prevPred = predicted;

            if (currentRms > 1e-6)
            {
                double qActivation = Clamp((_quietDuration - QuietActivationSeconds) / QuietActivationRampSeconds, 0, 1);
                double qRms = Clamp((VeryQuietRmsThreshold - predicted) / VeryQuietRmsThreshold, 0, 1);
                double qPeak = Clamp((peak - QuietAudiblePeakThreshold) / (QuietFullBoostPeak - QuietAudiblePeakThreshold), 0, 1);
                double qBoost = qRms * qPeak * qActivation;

                if (qBoost > 0)
                {
                    double qCap = Math.Max(maxGainCap, QuietMaxGain);
                    maxGainCap = maxGainCap + (qCap - maxGainCap) * qBoost;
                }

                double desired = effTarget / predicted;
                desired = Math.Min(desired, maxGainCap);
                desired = Math.Max(desired, floor);

                double alpha = AttackAlpha;
                if (desired >= _gain)
                {
                    double gap = desired - _gain;
                    double ratio = gap / Math.Max(_gain, 1e-6);
                    alpha = ratio > ReleaseGapThreshold ? ReleaseAlphaSlow : ReleaseAlphaFast;
                    alpha *= Clamp((1 + gMuffled * 0.20) - gClear * 0.35, 0.55, 1.20);
                    alpha = Math.Max(alpha, QuietReleaseAlpha * qBoost);
                }

                gainEnd = _gain * (1 - alpha) + desired * alpha;
            }

            if (gainEnd < gainStart)
            {
                double minEnd = gainStart * MinRatioPerBuffer;
                if (gainEnd < minEnd) gainEnd = minEnd;
            }

            if (peak > 1e-6)
            {
                double safe = ceiling / peak;
                if (gainEnd > safe) gainEnd = safe;
                if (gainStart > safe) gainStart = safe;
            }

            gainStart = Clamp(gainStart, 0, maxGainCap);
            gainEnd = Clamp(gainEnd, 0, maxGainCap);
            _gain = gainEnd;

            idx = 0;
            double postSum = 0, postPeak = 0;
            int hits = 0;

            for (int s = 0; s < n; s++, idx += ch)
            {
                double t = (double)s / n;
                double g = gainStart + t * (gainEnd - gainStart);

                for (int c = 0; c < ch && c < 2; c++)
                {
                    double o = buf[idx + c] * g;
                    double oa = Math.Abs(o);

                    postSum += o * o;
                    if (oa > postPeak) postPeak = oa;
                    if (oa >= ceiling * HeadroomNearCeilingThreshold) hits++;

                    if (o > ceiling) o = ceiling;
                    else if (o < -ceiling) o = -ceiling;
                    buf[idx + c] = (float)o;
                }
            }

            double postRms = Math.Sqrt(postSum / (n * analyzed));

            _bucketMax = Math.Max(_bucketMax, postPeak);
            _bucketSeconds += dur;
            while (_bucketSeconds >= QuietPeakBucketSeconds)
            {
                _peakHistory[_peakIndex] = _bucketMax;
                _peakIndex = (_peakIndex + 1) % PeakWindowSize;
                if (_peakCount < PeakWindowSize) _peakCount++;
                _bucketSeconds -= QuietPeakBucketSeconds;
                _bucketMax = 0;
            }

            double rolling = _bucketMax;
            for (int i = 0; i < _peakCount; i++)
                rolling = Math.Max(rolling, _peakHistory[i]);

            if (peak > QuietAudiblePeakThreshold && postRms < VeryQuietRmsThreshold)
                _quietDuration += dur;
            else
                _quietDuration = 0;

            if (quietBefore >= QuietActivationSeconds && gainEnd > effTarget / 0.125 && gainEnd > floor)
                floor = gainEnd;

            bool windowReady = _peakCount == PeakWindowSize;
            bool floorActive = quietBefore >= QuietActivationSeconds || floor > 1;
            double peakTarget = ceiling * QuietPeakTargetRatio;
            bool headroomAvail = rolling > QuietAudiblePeakThreshold && rolling < peakTarget && hReduce < 0.25;

            if (windowReady && floorActive && headroomAvail)
            {
                double desiredFloor = floor * (peakTarget / Math.Max(rolling, 1e-6));
                desiredFloor = Clamp(desiredFloor, floor, QuietMaxGain);
                double raise = Clamp(dur / QuietPeakFloorRaiseTimeSeconds, 0.0005, 0.05);
                floor = floor * (1 - raise) + desiredFloor * raise;
            }

            if (peak <= QuietAudiblePeakThreshold)
                floor += (1 - floor) * QuietFloorSilenceDecayAlpha;
            else if (postRms > QuietFloorReleaseRmsThreshold)
                floor += (1 - floor) * QuietFloorReleaseAlpha;

            if (floor < 1.0001) floor = 1;
            _quietFloor = floor;

            double hitRatio = hits / (double)(n * analyzed);
            double headroomRatio = Clamp((ceiling - postPeak) / ceiling, 0, 1);
            double targetHs = 0;

            if (hitRatio > HeadroomHitThreshold)
                targetHs = Clamp(hitRatio / 0.02, 0, 1);
            else if (postPeak >= ceiling * HeadroomNearCeilingThreshold)
                targetHs = Clamp((postPeak / ceiling - HeadroomNearCeilingThreshold) / (1 - HeadroomNearCeilingThreshold), 0, 1);
            else if (headroomRatio > HeadroomComfortThreshold)
                targetHs = -Clamp((headroomRatio - HeadroomComfortThreshold) / 0.25, 0, 1);

            double hAlpha = Clamp(dur / HeadroomTimeSeconds, 0.0005, 0.05);
            _headroom = _headroom * (1 - hAlpha) + targetHs * hAlpha;
        }
    }

    /// <summary>The equalizer stage: ten peaking bands, master gain, balance, volume leveling.</summary>
    internal sealed class FxEqualizerStage
    {
        private readonly SosSection[] _sections = new SosSection[FxFilterDesign.BandFreqs.Length];
        private readonly double[] _gains = new double[FxFilterDesign.BandFreqs.Length];
        private readonly FxVolumeLeveler _leveler = new();

        private double _fs = 48000;
        private double _qMultiplier = 1;
        private double _masterDb;
        private double _balanceDb;
        private double _masterGain = 1;
        private double _balanceLeft = 1, _balanceRight = 1;
        private double _leveling;

        public FxEqualizerStage()
        {
            for (int i = 0; i < _sections.Length; i++)
                _sections[i] = new SosSection();
        }

        public double[] Gains => _gains;

        public void Configure(double fs)
        {
            _fs = fs;
            _leveler.Configure(fs);
            Rebuild();
        }

        public void SetGains(double[] gains)
        {
            if (gains == null) return;
            int n = Math.Min(gains.Length, _gains.Length);
            for (int i = 0; i < n; i++)
                _gains[i] = Math.Clamp(gains[i], -12, 12);
            Rebuild();
        }

        public void SetBandGain(int index, double db)
        {
            if (index < 0 || index >= _gains.Length) return;
            _gains[index] = Math.Clamp(db, -12, 12);
            Rebuild();
        }

        public void SetMasterGainDb(double db)
        {
            _masterDb = Math.Clamp(db, -20, 20);
            _masterGain = Math.Pow(10.0, _masterDb / 20.0);
        }

        public void SetBalanceDb(double db)
        {
            _balanceDb = Math.Clamp(db, -20, 20);
            _balanceLeft = _balanceRight = 1;
            if (_balanceDb > 0) _balanceLeft = Math.Pow(10.0, -_balanceDb / 20.0);
            else if (_balanceDb < 0) _balanceRight = Math.Pow(10.0, _balanceDb / 20.0);
        }

        public void SetFilterQ(double multiplier)
        {
            _qMultiplier = Math.Clamp(multiplier, 1, 3);
            Rebuild();
        }

        public void SetLeveling(double value)
        {
            _leveling = Math.Clamp(value, 0, 4);
        }

        private void Rebuild()
        {
            double q = FxFilterDesign.BandQ(_qMultiplier);
            for (int i = 0; i < _sections.Length; i++)
            {
                double gain = _gains[i];
                SosSection section = _sections[i];

                if (Math.Abs(gain) < 1e-9 || FxFilterDesign.BandFreqs[i] * 2 >= _fs)
                {
                    section.On = false;
                    continue;
                }

                SosSection designed = FxFilterDesign.Peaking(_fs, FxFilterDesign.BandFreqs[i], gain, q);
                section.On = designed.On;
                section.B0 = designed.B0;
                section.B1 = designed.B1;
                section.B2 = designed.B2;
                section.A1 = designed.A1;
                section.A2 = designed.A2;
            }
        }

        public void Reset()
        {
            for (int i = 0; i < _sections.Length; i++) _sections[i].Reset();
            _leveler.Reset();
        }

        public void Process(float[] buf, int n, int ch)
        {
            int bands = _sections.Length;

            for (int f = 0, k = 0; f < n; f++, k += ch)
            {
                double l = buf[k];
                double r = ch > 1 ? buf[k + 1] : l;

                for (int b = 0; b < bands; b++)
                {
                    SosSection s = _sections[b];
                    if (!s.On) continue;
                    l = s.ProcessL(l);
                    r = s.ProcessR(r);
                }

                buf[k] = (float)(l * _masterGain * _balanceLeft);
                if (ch > 1) buf[k + 1] = (float)(r * _masterGain * _balanceRight);
            }

            // 1/8 = -18 dBFS target at setting 1, 1/2 = -6 dBFS at setting 4
            _leveler.Process(buf, n, ch, _leveling / 4.0 * 0.5);
        }
    }

    /// <summary>Clarity / Fidelity: aural exciter that drives a treble copy into sin().</summary>
    internal sealed class FxAural
    {
        private double _o1, _o2, _i1, _i2;   // left
        private double _p1, _p2, _j1, _j2;   // right

        private double _gain, _a1, _a0;
        private double _drive, _odd = 1.5, _even = 0, _wet = 0.377953, _dry = 0.622047;
        private bool _on;

        public void Configure(double fs)
        {
            // tune = MIDI 53 on a 500 Hz .. 10 kHz exponential omega grid
            double period = 1 / fs;
            double omegaMin = 2 * Math.PI * 500 * period;
            double omegaMax = 2 * Math.PI * 10000 * period;
            double factor = Math.Pow(omegaMax / omegaMin, 1.0 / 127.0);

            double omega = omegaMin;
            for (int i = 1; i <= 53; i++) omega *= factor;

            double omega2 = omega * omega;
            double twoRoot2Omega = 2 * Math.Sqrt(2.0) * omega;
            double tmp = 1 / ((4 + omega2) + twoRoot2Omega);

            _gain = 4 * tmp;
            _a1 = (8 - 2 * omega2) * tmp;
            _a0 = ((twoRoot2Omega - 4) - omega2) * tmp;

            _o1 = _o2 = _i1 = _i2 = 0;
            _p1 = _p2 = _j1 = _j2 = 0;
        }

        public void Set(double slider)
        {
            _drive = FxControls.DriveTable[FxControls.SliderToMidi(slider)];
            _on = slider > 0.0001;
        }

        public void Process(float[] buf, int n)
        {
            if (!_on || _drive <= 0) return;

            for (int f = 0, k = 0; f < n; f++, k += 2)
            {
                double in1 = buf[k];
                double in2 = buf[k + 1];

                double h = _o1 * _a1 + _o2 * _a0;
                h += ((in1 + 1e-30) - 2 * _i1 + _i2) * _gain;
                _o2 = _o1;
                _o1 = h;
                _i2 = _i1;
                _i1 = in1;

                h *= _drive;
                double odd1 = Math.Sin(h);
                double even1 = h > 0 ? h : 0;
                double out1 = in1 + (_even * even1 + _odd * odd1);

                double h2 = _p1 * _a1 + _p2 * _a0;
                h2 += ((in2 + 1e-30) - 2 * _j1 + _j2) * _gain;
                _p2 = _p1;
                _p1 = h2;
                _j2 = _j1;
                _j1 = in2;

                h2 *= _drive;
                double odd2 = Math.Sin(h2);
                double even2 = h2 > 0 ? h2 : 0;
                double out2 = in2 + (_even * even2 + _odd * odd2);

                buf[k] = (float)(out1 * _wet + _dry * in1);
                buf[k + 1] = (float)(out2 * _wet + _dry * in2);
            }
        }
    }

    /// <summary>Ambience: the Lex plate reverb, one circular buffer walked by one pointer.</summary>
    internal sealed class FxLexReverb
    {
        private const double Pre = 0.100;
        private const double Lat1 = 0.00477;
        private const double Lat2 = 0.003595;
        private const double Lat3 = 0.01273;
        private const double Lat4 = 0.00931;
        private const double Lat5 = 0.0226;
        private const double Mod = 0.002;
        private const double Lat7 = 0.0305;

        private static readonly double[] D1 = { 0.0101, 0.0669, 0.1219, 0.1496 };
        private static readonly double[] Lat6 = { 0.00628, 0.04126, 0.0605 };
        private static readonly double[] D2 = { 0.0358, 0.0898, 0.1250 };
        private static readonly double[] D3 = { 0.0101, 0.0709, 0.0999, 0.1417 };
        private static readonly double[] Lat8 = { 0.01125, 0.0643, 0.0892 };
        private static readonly double[] D4 = { 0.004065, 0.0671, 0.1063 };

        private float[] _mem = Array.Empty<float>();
        private int _len, _ptr;

        private int _pre, _lat1, _lat2, _lat3, _lat4, _lat5, _lat5Max, _lat6, _lat6T1, _lat6T2;
        private int _lat7, _lat7Max, _lat8, _lat8T1, _lat8T2;
        private int[] _d1 = new int[4], _d2 = new int[3], _d3 = new int[4], _d4 = new int[3];

        private double _bw, _damp1, _damp2, _d4Out;
        private double _decay = 0.5, _lat6Coef = 0.35, _wet, _dry;
        private double _bandwidth, _oneMinusBandwidth, _damping, _oneMinusDamping;
        private bool _on;

        public void Configure(double fs)
        {
            const double roomSize = 1.003937; // linear table 0.5..1.5 at MIDI 64

            int Flt(double seconds) => (int)(fs * seconds);
            double scaled = roomSize * fs;
            int Dbl(double seconds) => (int)(seconds * scaled);

            _pre = Flt(Pre);
            _lat1 = Flt(Lat1);
            _lat2 = Flt(Lat2);
            _lat3 = Flt(Lat3);
            _lat4 = Flt(Lat4);
            _lat5 = Dbl(Lat5);
            _lat5Max = _lat5 + Flt(Mod) + 1;
            _d1 = new[] { Dbl(D1[0]), Dbl(D1[1]), Dbl(D1[2]), Dbl(D1[3]) };
            _lat6T1 = Dbl(Lat6[0]);
            _lat6T2 = Dbl(Lat6[1]);
            _lat6 = Dbl(Lat6[2]);
            _d2 = new[] { Dbl(D2[0]), Dbl(D2[1]), Dbl(D2[2]) };
            _lat7 = Dbl(Lat7);
            _lat7Max = _lat7 + Flt(Mod) + 1;
            _d3 = new[] { Dbl(D3[0]), Dbl(D3[1]), Dbl(D3[2]), Dbl(D3[3]) };
            _lat8T1 = Dbl(Lat8[0]);
            _lat8T2 = Dbl(Lat8[1]);
            _lat8 = Dbl(Lat8[2]);
            _d4 = new[] { Dbl(D4[0]), Dbl(D4[1]), Dbl(D4[2]) };

            _len = _pre + _lat1 + _lat2 + _lat3 + _lat4 + _lat5Max + _d1[3]
                + _lat6 + _d2[2] + _lat7Max + _d3[3] + _lat8 + _d4[2];

            _mem = new float[Math.Max(_len, 64)];
            _ptr = 0;
            _bw = _damp1 = _damp2 = _d4Out = 0;

            // one-pole low-pass coefficients for rolloff (MIDI 89) and damping (MIDI 81)
            double[] knob = FxControls.ExpTable(1.0, 20.0);
            _bandwidth = SimpleLowpass(knob[89] * 1000 * 2 * Math.PI / fs);
            _damping = SimpleLowpass(knob[81] * 1000 * 2 * Math.PI / fs);
            _oneMinusBandwidth = 1 - _bandwidth;
            _oneMinusDamping = 1 - _damping;
        }

        private static double SimpleLowpass(double omega)
        {
            double cos = Math.Cos(omega);
            double root = Math.Sqrt(cos * cos - 4 * cos + 3);
            return 2 - cos - root;
        }

        public void Set(double decay, double lat6Coef, double wet, double dry, bool on)
        {
            _decay = decay;
            _lat6Coef = lat6Coef;
            _wet = wet;
            _dry = dry;
            _on = on;
        }

        private void Advance(int step)
        {
            _ptr += step;
            if (_ptr > _len - 1) _ptr -= _len;
        }

        private double Tap(double back)
        {
            double q = _ptr - back;
            if (q < 0) q += _len;
            return _mem[(int)q];
        }

        public void Process(float[] buf, int n)
        {
            if (!_on) return;

            float[] mem = _mem;
            int len = _len;

            for (int f = 0, k = 0; f < n; f++, k += 2)
            {
                double in1 = buf[k] + 1e-36;
                double in2 = buf[k + 1] + 1e-36;

                double out1, out2, ta, tb, t1, t2, t3, t4, next, din, dout, ido;

                Advance(_pre + 1);
                tb = Tap(1);
                next = mem[_ptr];
                mem[_ptr] = (float)(in1 + in2);

                ta = tb * _oneMinusBandwidth + _bandwidth * _bw;
                _bw = ta;

                Advance(_lat1);
                dout = next;
                din = ta - 0.75 * dout;
                next = mem[_ptr];
                mem[_ptr] = (float)din;
                tb = dout + 0.75 * din;

                Advance(_lat2);
                dout = next;
                din = tb - 0.75 * dout;
                next = mem[_ptr];
                mem[_ptr] = (float)din;
                ta = dout + 0.75 * din;

                Advance(_lat3);
                dout = next;
                din = ta - 0.625 * dout;
                next = mem[_ptr];
                mem[_ptr] = (float)din;
                tb = dout + 0.625 * din;

                Advance(_lat4);
                dout = next;
                din = tb - 0.625 * dout;
                mem[_ptr] = (float)din;
                ido = dout + 0.625 * din;

                // decay diffuser (fixed delay: the DFX build has no modulation)
                tb = ido + _decay * _d4Out;
                Advance(_lat5Max);
                dout = Tap(_lat5);
                din = tb + 0.70 * dout;
                next = mem[_ptr];
                mem[_ptr] = (float)din;
                ta = dout - 0.70 * din;

                Advance(_d1[3]);
                t4 = next;
                next = mem[_ptr];
                mem[_ptr] = (float)ta;
                t1 = Tap(_d1[0]);
                t2 = Tap(_d1[1]);
                t3 = Tap(_d1[2]);
                out1 = -t2;
                out2 = t1 + t3;

                ta = t4 * _oneMinusDamping + _damping * _damp1;
                _damp1 = ta;
                ta *= _decay;

                Advance(_lat6);
                dout = next;
                din = ta - _lat6Coef * dout;
                next = mem[_ptr];
                mem[_ptr] = (float)din;
                tb = dout + _lat6Coef * din;
                t1 = Tap(_lat6T1);
                t2 = Tap(_lat6T2);
                out1 -= t1;
                out2 -= t2;

                Advance(_d2[2]);
                t3 = next;
                mem[_ptr] = (float)tb;
                t1 = Tap(_d2[0]);
                t2 = Tap(_d2[1]);
                out1 -= t1;
                out2 += t2;

                tb = ido + _decay * t3;
                Advance(_lat7Max);
                dout = Tap(_lat7);
                din = tb + 0.70 * dout;
                next = mem[_ptr];
                mem[_ptr] = (float)din;
                ta = dout - 0.70 * din;

                Advance(_d3[3]);
                t4 = next;
                next = mem[_ptr];
                mem[_ptr] = (float)ta;
                t1 = Tap(_d3[0]);
                t2 = Tap(_d3[1]);
                t3 = Tap(_d3[2]);
                out1 += t1 + t3;
                out2 -= t2;

                ta = t4 * _oneMinusDamping + _damping * _damp2;
                _damp2 = ta;
                ta *= _decay;

                Advance(_lat8);
                dout = next;
                din = ta - _lat6Coef * dout;
                next = mem[_ptr];
                mem[_ptr] = (float)din;
                tb = dout + _lat6Coef * din;
                t1 = Tap(_lat8T1);
                t2 = Tap(_lat8T2);
                out1 -= t2;
                out2 -= t1;

                Advance(_d4[2]);
                t3 = next;
                mem[_ptr] = (float)tb;
                t1 = Tap(_d4[0]);
                t2 = Tap(_d4[1]);
                out1 += t2;
                out2 -= t1;
                _d4Out = t3;

                out1 *= 0.3;
                out2 *= 0.3;

                buf[k] = (float)(out1 * _wet + _dry * in1);
                buf[k + 1] = (float)(out2 * _wet + _dry * in2);
            }
        }
    }

    /// <summary>Surround Sound: mid/side widening.</summary>
    internal sealed class FxWide
    {
        private double _side = 1, _comp = 1;
        private bool _on;

        public void Set(double slider)
        {
            int midi = FxControls.SliderToMidi(slider);
            double intensity = FxControls.SurroundTable[midi];
            _side = 1 + 3.0 * intensity;
            _comp = 1 - 0.3 * intensity;
            _on = slider > 0.0001;
        }

        public void Process(float[] buf, int n)
        {
            if (!_on) return;

            for (int f = 0, k = 0; f < n; f++, k += 2)
            {
                double in1 = buf[k];
                double in2 = buf[k + 1];
                double mono = (in1 + in2) * 0.5;
                double l = in1 - mono;
                double r = in2 - mono;
                mono *= _comp;

                buf[k] = (float)(mono + _side * l);
                buf[k + 1] = (float)(mono + _side * r);
            }
        }
    }

    /// <summary>Bass Boost: 90 Hz peaking bell, Q 2.5, 0..15 dB.</summary>
    internal sealed class FxBass
    {
        private readonly SosSection _section = new();
        private bool _on;

        public void Configure(double fs)
        {
            _section.Reset();
            _on = false;
        }

        public void Set(double slider, double fs)
        {
            int midi = FxControls.SliderToMidi(slider);
            double boostDb = midi * (15.0 / 127.0);
            SosSection designed = FxFilterDesign.Peaking(fs, 90, boostDb, 2.5);

            _section.On = designed.On;
            _section.B0 = designed.B0;
            _section.B1 = designed.B1;
            _section.B2 = designed.B2;
            _section.A1 = designed.A1;
            _section.A2 = designed.A2;
            _on = slider > 0.0001;
        }

        public void Process(float[] buf, int n)
        {
            if (!_on || !_section.On) return;

            for (int f = 0, k = 0; f < n; f++, k += 2)
            {
                buf[k] = (float)_section.ProcessL(buf[k]);
                buf[k + 1] = (float)_section.ProcessR(buf[k + 1]);
            }
        }
    }

    /// <summary>Dynamic Boost: level-dependent boost plus a 0.75 ms look-ahead limiter.</summary>
    internal sealed class FxMaximizer
    {
        private sealed class Channel
        {
            public readonly double[] Delay = new double[96];
            public int Ptr;
            public double MaxAbs, Delta, Env, Ramp;
        }

        private readonly Channel _left = new();
        private readonly Channel _right = new();

        private double _a0, _filtGain, _level;
        private double _gainBoost = 1;
        private const double TargetLevel = 0.32;
        private const double MaxOutput = 0.966051;
        private double _releaseBeta = 0.9999;
        private int _maxDelay = 33;

        internal double LastGainBoost { get; private set; } = 1;
        internal double LastEnv => _left.Env;

        public void Configure(double fs)
        {
            double omega = 6.283185 * 0.1 / fs;   // 0.1 Hz level filter
            double c = Math.Cos(omega);
            double root2 = Math.Sqrt(c * c - 4.0 * c + 3.0);
            double d = 2.0 - c - root2;

            _a0 = d;
            _filtGain = 1.0 - d;

            double timeConstant = FxControls.ExpTable(0.1, 100.0)[85];
            _releaseBeta = Math.Exp(-1 / (timeConstant * 0.001 * fs));
            _maxDelay = (int)(fs * 0.00075);

            _level = 0;
            _left.Ptr = _right.Ptr = 0;
            _left.MaxAbs = _left.Delta = _left.Env = _left.Ramp = 0;
            _right.MaxAbs = _right.Delta = _right.Env = _right.Ramp = 0;
            Array.Clear(_left.Delay, 0, _left.Delay.Length);
            Array.Clear(_right.Delay, 0, _right.Delay.Length);
        }

        public void Set(double slider)
        {
            int midi = FxControls.SliderToMidi(slider);
            int pc = (int)(1.8f * midi);
            if (pc > 127) pc = 127;
            if (slider <= 0.0001) pc = 0;
            pc = (int)(pc * 0.7f);
            _gainBoost = FxControls.MaxiBoostTable[pc];
        }

        private double DelayLine(Channel ch, double value)
        {
            double output = ch.Delay[ch.Ptr];
            ch.Delay[ch.Ptr] = value;
            ch.Ptr++;
            if (ch.Ptr >= _maxDelay) ch.Ptr = 0;
            return output;
        }

        private double Envelope(Channel ch, double delayed, double newAbs)
        {
            if (ch.Ramp != 0)
            {
                double absOut = Math.Abs(delayed);
                if (absOut > ch.Env) ch.Env = absOut;

                if (newAbs > ch.MaxAbs)
                {
                    ch.MaxAbs = newAbs;
                    ch.Ramp = _maxDelay;
                    double tmp = (newAbs - ch.Env) / (_maxDelay + 1);
                    ch.Delta = tmp > 0 ? tmp : 0;
                }
                else
                {
                    ch.Ramp--;
                }

                ch.Env += ch.Delta;
            }
            else
            {
                ch.Env = ch.Env * _releaseBeta + 1e-24;
                double absOut = Math.Abs(delayed);
                if (absOut > ch.Env) ch.Env = absOut;

                if (newAbs > ch.Env)
                {
                    ch.MaxAbs = newAbs;
                    ch.Delta = (newAbs - ch.Env) / (_maxDelay + 1);
                    ch.Env += ch.Delta;
                    ch.Ramp = _maxDelay;
                }
            }

            return ch.Env > MaxOutput ? delayed * MaxOutput / ch.Env : delayed;
        }

        public void Process(float[] buf, int n)
        {
            for (int f = 0, k = 0; f < n; f++, k += 2)
            {
                double in1 = buf[k];
                double in2 = buf[k + 1];

                double inSqr = in1 * in1;
                _level = _level * _a0 + inSqr * _filtGain;
                double sqrtLevel = Math.Sqrt(_level);

                double gb;
                double result = _gainBoost * sqrtLevel;
                if (result > TargetLevel)
                {
                    gb = TargetLevel / Math.Max(sqrtLevel, 1e-12);
                    if (gb < 1.06) gb = 1.06;
                }
                else
                {
                    gb = _gainBoost;
                }

                LastGainBoost = gb;
                double w1 = gb * MaxOutput * in1;
                double d1 = DelayLine(_left, w1);
                double out1 = Envelope(_left, d1, Math.Abs(w1));

                double w2 = gb * MaxOutput * in2;
                double d2 = DelayLine(_right, w2);
                double out2 = Envelope(_right, d2, Math.Abs(w2));

                buf[k] = (float)out1;
                buf[k + 1] = (float)out2;
            }
        }
    }

    /// <summary>Slider -> MIDI value -> parameter tables, as dfxpComm.cpp does.</summary>
    internal static class FxControls
    {
        public const int MidiMax = 127;

        /// <summary>2pi/4 * 1.8 * 2 * 0.75 * 0.8</summary>
        public const double DriveMax = 3.3929201135070416;

        public static readonly double[] DriveTable = LinearTable(0, DriveMax);
        public static readonly double[] AmbienceTable = ExpTable(0.095, 0.95);
        public static readonly double[] SurroundTable = LinearTable(0, 0.7);
        public static readonly double[] MaxiBoostTable = MaxiBoostTableInternal();

        public static readonly double[] ExpKnob = ExpTable(1.0, 20.0);

        public static int SliderToMidi(double slider)
        {
            float knob = (float)(slider / 10.0);
            return (int)(knob * 127f + 0.5f);
        }

        public static double[] LinearTable(double min, double max)
        {
            var table = new double[MidiMax + 1];
            double scale = (max - min) / MidiMax;
            for (int i = 0; i <= MidiMax; i++) table[i] = min + scale * i;
            table[MidiMax] = max;
            return table;
        }

        public static double[] ExpTable(double min, double max)
        {
            var table = new double[MidiMax + 1];
            double factor = Math.Pow(max / min, 1.0 / MidiMax);
            table[0] = min;
            table[MidiMax] = max;
            for (int i = 1; i < MidiMax; i++) table[i] = table[i - 1] * factor;
            return table;
        }

        private static double[] MaxiBoostTableInternal()
        {
            var db = new double[MidiMax + 1];
            db[0] = 0;
            db[MidiMax] = 30;

            int index = 0;
            double v, tmp;

            for (v = 0; (tmp = v * 0.1) < 6; v++) db[index++] = tmp;
            for (v = 0; (tmp = v * 0.2 + 6) < 12; v++) db[index++] = tmp;
            for (v = 0; (tmp = v * 0.5 + 12) < 30; v++) db[index++] = tmp;

            db[126] = db[127];

            var table = new double[MidiMax + 1];
            for (int i = 0; i <= MidiMax; i++) table[i] = Math.Pow(10.0, db[i] / 20.0);
            return table;
        }
    }
}
