using System;

namespace Aviqualizer.Audio
{
    /// <summary>Rolling FFT that produces log spaced bars for the visualizer.</summary>
    public sealed class SpectrumAnalyzer
    {
        private const int FftSize = 2048;
        private const int BarCount = 96;

        private readonly double[] _re = new double[FftSize];
        private readonly double[] _im = new double[FftSize];
        private readonly double[] _window = new double[FftSize];
        private readonly float[] _mono = new float[FftSize];
        // the same window kept per channel, so the full-screen view can show a left and a
        // right ladder side by side
        private readonly float[] _monoL = new float[FftSize];
        private readonly float[] _monoR = new float[FftSize];
        private readonly float[] _bars = new float[BarCount];
        private readonly float[] _barsL = new float[BarCount];
        private readonly float[] _barsR = new float[BarCount];
        private readonly int[] _barLo = new int[BarCount];
        private readonly int[] _barHi = new int[BarCount];

        private int _fill;

        // peak-following stereo levels for the two-bar meter
        private float _levelLeft, _levelRight;

        public SpectrumAnalyzer(double sampleRate)
        {
            for (int i = 0; i < FftSize; i++)
                _window[i] = 0.54 - 0.46 * Math.Cos(2 * Math.PI * i / (FftSize - 1));

            double binHz = sampleRate / FftSize;
            for (int i = 0; i < BarCount; i++)
            {
                double f0 = 32 * Math.Pow(16000.0 / 32.0, (double)i / BarCount);
                double f1 = 32 * Math.Pow(16000.0 / 32.0, (double)(i + 1) / BarCount);
                int lo = (int)(f0 / binHz);
                int hi = (int)(f1 / binHz);
                _barLo[i] = Math.Clamp(lo, 1, FftSize / 2 - 1);
                _barHi[i] = Math.Clamp(Math.Max(hi, lo + 1), _barLo[i] + 1, FftSize / 2 - 1);
            }
        }

        public float[] Bars => _bars;

        public float LevelLeft => _levelLeft;

        public float LevelRight => _levelRight;

        public void Push(float[] interleaved, int frames, int channels)
        {
            double sumLeft = 0, sumRight = 0;

            for (int i = 0; i < frames; i++)
            {
                int idx = i * channels;
                float left = interleaved[idx];
                float right = channels > 1 ? interleaved[idx + 1] : left;
                sumLeft += left * left;
                sumRight += right * right;

                float m = channels > 1 ? (left + right) * 0.5f : left;
                _mono[_fill] = m;
                _monoL[_fill] = left;
                _monoR[_fill] = channels > 1 ? right : left;
                _fill++;
                if (_fill == FftSize)
                {
                    _fill = 0;
                    Compute(_mono, _bars);
                    Compute(_monoL, _barsL);
                    Compute(_monoR, _barsR);
                }
            }

            if (frames <= 0) return;

            _levelLeft = Follow(_levelLeft, LevelFromRms(Math.Sqrt(sumLeft / frames)));
            _levelRight = Follow(_levelRight, LevelFromRms(Math.Sqrt(sumRight / frames)));
        }

        /// <summary>-55 dBFS…0 dBFS mapped to 0…1; music normally sits around 0.7.</summary>
        private static float LevelFromRms(double rms)
        {
            double db = 20 * Math.Log10(rms + 1e-9);
            return (float)Math.Clamp((db + 55) / 55, 0, 1);
        }

        /// <summary>Jumps up immediately, falls back smoothly so the bars breathe.</summary>
        private static float Follow(float current, float target)
            => target >= current ? target : current * 0.90f + target * 0.10f;

        public float[] Snapshot()
        {
            var copy = new float[BarCount];
            Array.Copy(_bars, copy, BarCount);
            return copy;
        }

        /// <summary>The left channel on its own, for the full-screen stereo ladder.</summary>
        public float[] SnapshotLeft()
        {
            var copy = new float[BarCount];
            Array.Copy(_barsL, copy, BarCount);
            return copy;
        }

        /// <summary>The right channel on its own, for the full-screen stereo ladder.</summary>
        public float[] SnapshotRight()
        {
            var copy = new float[BarCount];
            Array.Copy(_barsR, copy, BarCount);
            return copy;
        }

        private void Compute(float[] source, float[] target)
        {
            for (int i = 0; i < FftSize; i++)
            {
                _re[i] = source[i] * _window[i];
                _im[i] = 0;
            }

            Fft(_re, _im);

            for (int bar = 0; bar < BarCount; bar++)
            {
                double peak = 0;
                for (int bin = _barLo[bar]; bin < _barHi[bar] && bin < FftSize / 2; bin++)
                {
                    double mag = Math.Sqrt(_re[bin] * _re[bin] + _im[bin] * _im[bin]) * 2 / FftSize;
                    if (mag > peak) peak = mag;
                }

                double db = 20 * Math.Log10(peak + 1e-9);
                double v = Math.Clamp((db + 68) / 68, 0, 1);
                v = Math.Sqrt(v);

                float smooth = target[bar] * 0.5f + (float)v * 0.5f;
                target[bar] = smooth;
            }
        }

        private static void Fft(double[] re, double[] im)
        {
            int n = re.Length;

            for (int i = 1, j = 0; i < n; i++)
            {
                int bit = n >> 1;
                for (; (j & bit) != 0; bit >>= 1) j ^= bit;
                j ^= bit;
                if (i < j)
                {
                    (re[i], re[j]) = (re[j], re[i]);
                    (im[i], im[j]) = (im[j], im[i]);
                }
            }

            for (int len = 2; len <= n; len <<= 1)
            {
                double ang = -2 * Math.PI / len;
                double wr = Math.Cos(ang);
                double wi = Math.Sin(ang);

                for (int i = 0; i < n; i += len)
                {
                    double cr = 1, ci = 0;
                    int half = len >> 1;
                    for (int k = 0; k < half; k++)
                    {
                        int u = i + k;
                        int v = i + k + half;
                        double tr = re[v] * cr - im[v] * ci;
                        double ti = re[v] * ci + im[v] * cr;

                        re[v] = re[u] - tr;
                        im[v] = im[u] - ti;
                        re[u] += tr;
                        im[u] += ti;

                        double ncr = cr * wr - ci * wi;
                        ci = cr * wi + ci * wr;
                        cr = ncr;
                    }
                }
            }
        }
    }
}
