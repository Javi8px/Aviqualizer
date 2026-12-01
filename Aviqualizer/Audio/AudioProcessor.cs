using System;

namespace Aviqualizer.Audio
{
    /// <summary>
    /// The FxSound processing chain (see FxDsp.cs). The public surface stays the same
    /// as before: ten bands plus five effect amounts, in interleaved stereo float.
    /// </summary>
    public sealed class AudioProcessor
    {
        public const int BandCount = 10;

        /// <summary>FxSound's ten band centres, 62.5 Hz .. 16 kHz.</summary>
        public static readonly double[] BandFreqs = FxFilterDesign.BandFreqs;

        private readonly FxEqualizerStage _eq = new();
        private readonly FxAural _aural = new();
        private readonly FxLexReverb _lex = new();
        private readonly FxWide _wide = new();
        private readonly FxBass _bass = new();
        private readonly FxMaximizer _maxi = new();

        private readonly double[] _amounts = new double[5]; // clarity, ambience, surround, dynamic, bass
        private double _leveling;
        private double _fs = 48000;

        private volatile bool _dirty = true;
        private volatile bool _enabled = true;

        public bool Enabled
        {
            get => _enabled;
            set => _enabled = value;
        }

        public double MasterGainDb { get; private set; }

        public void Configure(double sampleRate, int channels)
        {
            _fs = sampleRate;
            _eq.Configure(sampleRate);
            _aural.Configure(sampleRate);
            _lex.Configure(sampleRate);
            _bass.Configure(sampleRate);
            _maxi.Configure(sampleRate);
            _dirty = true;
        }

        public double GetBandGain(int index) => _eq.Gains[index];

        public void SetBandGain(int index, double db)
        {
            if (index < 0 || index >= BandCount) return;
            _eq.SetBandGain(index, db);
        }

        public void SetBandGains(double[] gains)
        {
            _eq.SetGains(gains);
        }

        public void SetClarity(double value) { _amounts[0] = Math.Clamp(value, 0, 10); _dirty = true; }
        public void SetAmbience(double value) { _amounts[1] = Math.Clamp(value, 0, 10); _dirty = true; }
        public void SetSurround(double value) { _amounts[2] = Math.Clamp(value, 0, 10); _dirty = true; }
        public void SetDynamicBoost(double value) { _amounts[3] = Math.Clamp(value, 0, 10); _dirty = true; }
        public void SetBassBoost(double value) { _amounts[4] = Math.Clamp(value, 0, 10); _dirty = true; }

        public void SetVolumeLeveling(double value)
        {
            _leveling = Math.Clamp(value, 0, 4);
            _eq.SetLeveling(_leveling);
        }

        public void SetMasterGainDb(double db)
        {
            MasterGainDb = Math.Clamp(db, -20, 20);
            _eq.SetMasterGainDb(MasterGainDb);
        }

        public void SetBalanceDb(double db) => _eq.SetBalanceDb(db);

        public void SetFilterQ(double multiplier) => _eq.SetFilterQ(multiplier);

        public void ApplyPreset(Preset preset)
        {
            SetBandGains(preset.Gains);
            SetClarity(preset.Clarity);
            SetAmbience(preset.Ambience);
            SetSurround(preset.Surround);
            SetDynamicBoost(preset.DynamicBoost);
            SetBassBoost(preset.BassBoost);
            SetVolumeLeveling(preset.VolumeLeveling);
        }

        private void Rebuild()
        {
            // Fidelity: the slider is the drive into the exciter's sine curve
            _aural.Set(_amounts[0]);

            // Ambience: decay and mix, warped by the music-mode scale of 0.34
            int ambienceMidi = FxControls.SliderToMidi(_amounts[1]);
            int pc = (int)(ambienceMidi * 0.34f);
            pc = Math.Clamp(pc, 0, 127);

            double decay = Math.Pow(FxControls.AmbienceTable[pc], 1.003937);
            double lat6 = Math.Clamp(decay + 0.15, 0.25, 0.5);

            double wet, dry;
            if (pc > 40)
            {
                wet = 0.21 * 1.3;
                dry = 0.69 * 1.3;
            }
            else
            {
                wet = (pc - 12) * (1.0 / 28.0) * (0.21 * 1.3);
                dry = 0.897 + (40 - pc) * (1.0 / 28.0) * (1.0 - 0.897);
            }

            bool ambienceOn = _amounts[1] > 0.0001 && ambienceMidi > 12;
            _lex.Set(decay, lat6, wet, dry, ambienceOn);

            _wide.Set(_amounts[2]);
            _bass.Set(_amounts[4], _fs);
            _maxi.Set(_amounts[3]);

            _dirty = false;
        }

        /// <summary>Processes interleaved stereo samples in place.</summary>
        public void Process(float[] buffer, int frames, int channels)
        {
            if (!_enabled) return;
            if (_dirty) Rebuild();

            _eq.Process(buffer, frames, channels);
            _aural.Process(buffer, frames);
            _lex.Process(buffer, frames);
            _wide.Process(buffer, frames);
            _bass.Process(buffer, frames);
            _maxi.Process(buffer, frames);   // always on: it is also the safety limiter
        }
    }
}
