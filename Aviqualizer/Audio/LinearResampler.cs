using System;

namespace Aviqualizer.Audio
{
    /// <summary>Streaming linear-interpolation resampler for interleaved audio.</summary>
    internal sealed class LinearResampler
    {
        private readonly double _ratio;
        private readonly int _channels;
        private readonly float[] _prev;
        private double _pos;

        public LinearResampler(int inRate, int outRate, int channels)
        {
            _ratio = (double)outRate / inRate;
            _channels = channels;
            _prev = new float[channels];
        }

        public int Process(float[] src, int frames, ref float[] dst)
        {
            if (frames <= 0) return 0;

            if (Math.Abs(_ratio - 1.0) < 1e-9)
            {
                int samples = frames * _channels;
                if (dst.Length < samples) dst = new float[samples + 4096];
                Array.Copy(src, dst, samples);
                return frames;
            }

            int total = frames + 1; // index 0 is the previous frame
            int maxOut = (int)((frames + 2) * _ratio) + 8;
            int needed = maxOut * _channels;
            if (dst.Length < needed) dst = new float[needed + 4096];

            int outFrames = 0;
            double step = 1.0 / _ratio;

            while (_pos < total - 1)
            {
                int i0 = (int)_pos;
                double frac = _pos - i0;
                int o = outFrames * _channels;

                for (int c = 0; c < _channels; c++)
                {
                    float a = Get(i0, c, src, frames);
                    float b = Get(i0 + 1, c, src, frames);
                    dst[o + c] = (float)(a * (1 - frac) + b * frac);
                }

                outFrames++;
                _pos += step;
            }

            _pos -= frames;

            int last = (frames - 1) * _channels;
            for (int c = 0; c < _channels; c++)
                _prev[c] = src[last + c];

            return outFrames;
        }

        private float Get(int index, int channel, float[] src, int frames)
        {
            if (index <= 0) return _prev[channel];
            int k = index - 1;
            if (k >= frames) k = frames - 1;
            return src[k * _channels + channel];
        }
    }
}
