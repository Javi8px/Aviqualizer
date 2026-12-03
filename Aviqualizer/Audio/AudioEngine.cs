using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace Aviqualizer.Audio
{
    /// <summary>
    /// Captures the Windows default output (WASAPI loopback), runs the audio
    /// through the processor and renders it to the selected device.
    /// </summary>
    public sealed class AudioEngine : IDisposable
    {
        private readonly MMDeviceEnumerator _enumerator = new();

        private WasapiCapture _capture;
        private WasapiOut _output;
        private MMDevice _sourceDevice;
        private MMDevice _targetDevice;
        private BufferedWaveProvider _buffer;
        private WaveFormat _outFormat;
        private LinearResampler _resampler;

        private readonly AudioProcessor _processor = new();
        private SpectrumAnalyzer _spectrum;

        // Windows volume keys act on the default (cable) endpoint; that level has to
        // be mirrored onto the real output or the slider changes nothing audible.
        private AudioEndpointVolume _volumeSource;
        private AudioEndpointVolumeNotificationDelegate _volumeHandler;

        private float[] _stereo = new float[0];
        private float[] _resampled = new float[0];
        private byte[] _outBytes = new byte[0];

        public AudioProcessor Processor => _processor;
        public SpectrumAnalyzer Spectrum => _spectrum;
        public bool IsRunning { get; private set; }
        public string SourceName { get; private set; } = "";
        public string TargetName { get; private set; } = "";
        public string SourceId { get; private set; } = "";
        public string TargetId { get; private set; } = "";

        /// <summary>True when the capture side is a virtual cable, so nothing bypasses the processor.</summary>
        public bool IsVirtualRoute { get; private set; }
        public string LastError { get; private set; }

        public List<(string Id, string Name)> GetRenderDevices()
        {
            var list = new List<(string, string)>();
            var virtualDevices = new List<(string, string)>();
            try
            {
                foreach (var device in _enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active))
                {
                    using (device)
                    {
                        // VB-CABLE's 16-channel side cannot be rendered to at all
                        if (VirtualCable.IsWide(device.FriendlyName)) continue;

                        // a virtual cable is what the app captures from, so rendering
                        // back into it would loop the processed audio into itself
                        if (VirtualCable.IsVirtual(device.FriendlyName))
                            virtualDevices.Add((device.ID, device.FriendlyName));
                        else
                            list.Add((device.ID, device.FriendlyName));
                    }
                }
            }
            catch
            {
                // ignored - reported through Start failure
            }

            // a machine with nothing but virtual endpoints still needs a list
            return list.Count > 0 ? list : virtualDevices;
        }

        public string GetDefaultRenderId()
        {
            try
            {
                using var device = _enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
                return device.ID;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// True when this render endpoint is a stereo virtual cable, i.e. a default
        /// device change that keeps the audio inside the cable we capture.
        /// </summary>
        public bool IsCableRender(string deviceId)
        {
            if (string.IsNullOrEmpty(deviceId)) return false;

            try
            {
                using MMDevice device = _enumerator.GetDevice(deviceId);
                return device != null
                    && VirtualCable.IsVirtual(device.FriendlyName)
                    && !VirtualCable.IsWide(device.FriendlyName);
            }
            catch
            {
                return false;
            }
        }

        /// <summary>The friendly name of a render endpoint, or null when it is gone.</summary>
        public string GetRenderName(string deviceId)
        {
            if (string.IsNullOrEmpty(deviceId)) return null;

            try
            {
                using MMDevice device = _enumerator.GetDevice(deviceId);
                return device?.FriendlyName;
            }
            catch
            {
                return null;
            }
        }

        public bool Start(string targetDeviceId, out string error)
        {
            Stop();
            error = null;

            try
            {
                MMDevice output = _enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
                MMDevice target = string.IsNullOrEmpty(targetDeviceId)
                    ? output
                    : _enumerator.GetDevice(targetDeviceId);

                _sourceDevice = output;
                _targetDevice = target;

                TargetName = target.FriendlyName;
                TargetId = target.ID;

                if (VirtualCable.IsWide(output.FriendlyName))
                {
                    error = "Windows is sending audio to \"" + output.FriendlyName
                        + "\", which no app can render to. Pick the stereo cable "
                        + "(\"Aviqualizer (VB-Audio Virtual Cable)\") instead.";
                    LastError = error;
                    Stop();
                    return false;
                }

                _outFormat = target.AudioClient.MixFormat;
                if (!IsIeeeFloat(_outFormat) && !IsPcm16(_outFormat))
                {
                    error = $"Unsupported output format ({_outFormat.Encoding}, {_outFormat.BitsPerSample} bit).";
                    LastError = error;
                    return false;
                }

                // When the default output is a virtual cable, the apps' mix sits on
                // the cable's recording side. Windows treats that side as a
                // microphone, so opening it puts Aviqualizer in the microphone-user
                // list (taskbar mic indicator, privacy prompt). The cable's playback
                // side carries the same audio, so it is tapped with WASAPI loopback
                // instead and no input endpoint is ever opened.
                MMDevice cable = FindCableRecording(output.FriendlyName);
                if (cable != null)
                {
                    if (target.ID == output.ID)
                    {
                        cable.Dispose();
                        error = "Aviqualizer would be playing into the device it captures, "
                            + "so its own output would loop back into the equaliser. "
                            + "Press \"Route through cable\" or pick a different output device.";
                        LastError = error;
                        Stop();
                        return false;
                    }

                    // only the peer's name is taken, to keep the status text saying
                    // which cable is in use; the device itself is never activated
                    SourceName = cable.FriendlyName;
                    SourceId = cable.ID;
                    cable.Dispose();

                    _capture = new WasapiLoopbackCapture(output);
                    IsVirtualRoute = true;
                    StartVolumeMirror(output);
                }
                else
                {
                    // Loopback taps everything rendered to the endpoint, including the
                    // app's own output. Rendering back into that same endpoint would be
                    // captured again and feed back on itself as a repeating echo, so it
                    // is refused instead of played.
                    if (target.ID == output.ID)
                    {
                        error = "Aviqualizer would be playing into the device it captures, "
                            + "so its own output would loop back into the equaliser. "
                            + "Press \"Route through cable\" or pick a different output device.";
                        LastError = error;
                        Stop();
                        return false;
                    }

                    _capture = new WasapiLoopbackCapture(output);
                    SourceName = output.FriendlyName;
                    SourceId = output.ID;
                    IsVirtualRoute = false;
                }

                WaveFormat inFormat = _capture.WaveFormat;
                if (!IsIeeeFloat(inFormat) && !IsPcm16(inFormat))
                {
                    error = $"Unsupported capture format ({inFormat.Encoding}, {inFormat.BitsPerSample} bit).";
                    LastError = error;
                    _capture.Dispose();
                    _capture = null;
                    return false;
                }

                _processor.Configure(inFormat.SampleRate, 2);
                _spectrum = new SpectrumAnalyzer(inFormat.SampleRate);
                _resampler = new LinearResampler(inFormat.SampleRate, _outFormat.SampleRate, 2);

                _buffer = new BufferedWaveProvider(_outFormat)
                {
                    DiscardOnBufferOverflow = true,
                    BufferDuration = TimeSpan.FromMilliseconds(180)
                };

                _output = new WasapiOut(target, AudioClientShareMode.Shared, false, 60);
                _output.Init(_buffer);

                _capture.DataAvailable += OnDataAvailable;
                _capture.RecordingStopped += OnRecordingStopped;

                _output.Play();
                _capture.StartRecording();

                IsRunning = true;
                LastError = null;
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                LastError = ex.Message;
                Stop();
                return false;
            }
        }

        public void Stop()
        {
            IsRunning = false;
            StopVolumeMirror();

            if (_capture != null)
            {
                _capture.DataAvailable -= OnDataAvailable;
                _capture.RecordingStopped -= OnRecordingStopped;
                try { _capture.StopRecording(); } catch { }
                try { _capture.Dispose(); } catch { }
                _capture = null;
            }

            if (_output != null)
            {
                try { _output.Stop(); } catch { }
                try { _output.Dispose(); } catch { }
                _output = null;
            }

            if (!ReferenceEquals(_sourceDevice, _targetDevice))
            {
                try { _sourceDevice?.Dispose(); } catch { }
            }
            _sourceDevice = null;

            try { _targetDevice?.Dispose(); } catch { }
            _targetDevice = null;

            IsVirtualRoute = false;
        }

        /// <summary>
        /// The installed virtual cable that can actually be captured. VB-CABLE also
        /// registers extra endpoints such as "CABLE In 16ch" that have no stereo
        /// recording side, so a cable only counts when its peer exists.
        /// </summary>
        public (string Id, string Name)? FindRoutableCable()
        {
            try
            {
                foreach (MMDevice render in _enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active))
                {
                    string name = render.FriendlyName;
                    string id = render.ID;
                    bool wide = VirtualCable.IsWide(name);
                    render.Dispose();

                    // the 16-channel side is a different interface with no stereo
                    // peer; it cannot be rendered to, so it is never the route
                    if (wide) continue;

                    MMDevice peer = FindCableRecording(name);
                    if (peer == null) continue;

                    peer.Dispose();
                    return (id, name);
                }
            }
            catch
            {
                // reported as "no cable" by the caller
            }

            return null;
        }

        /// <summary>
        /// If the default output is a virtual cable, returns the cable's recording
        /// endpoint, i.e. "CABLE Input (...)" pairs with "CABLE Output (...)".
        /// </summary>
        private MMDevice FindCableRecording(string renderName)
        {
            if (!VirtualCable.IsVirtual(renderName)) return null;
            if (VirtualCable.IsWide(renderName)) return null;


            string peer = VirtualCable.RecordingPeerName(renderName);

            foreach (MMDevice device in _enumerator.EnumerateAudioEndPoints(DataFlow.Capture, DeviceState.Active))
            {
                if (!string.IsNullOrEmpty(peer)
                    && device.FriendlyName.IndexOf(peer, StringComparison.OrdinalIgnoreCase) >= 0)
                    return device;

                // A playback side renamed to "Aviqualizer" has no Input token left,
                // so pair it with the cable's plain stereo recording side instead.
                if (string.IsNullOrEmpty(peer) && VirtualCable.IsCableOutput(device.FriendlyName))
                    return device;

                device.Dispose();
            }

            return null;
        }

        /// <summary>
        /// Follows the volume/mute of the default endpoint (the virtual cable) and
        /// applies it to the device we actually render to, both at start and on
        /// every change made with the Windows volume keys or flyout.
        /// </summary>
        private void StartVolumeMirror(MMDevice cableRender)
        {
            try
            {
                if (cableRender == null || _targetDevice == null) return;
                if (ReferenceEquals(cableRender, _targetDevice)) return;

                _volumeSource = cableRender.AudioEndpointVolume;
                _volumeHandler = data =>
                {
                    try
                    {
                        if (_targetDevice == null) return;
                        AudioEndpointVolume target = _targetDevice.AudioEndpointVolume;
                        target.MasterVolumeLevelScalar = data.MasterVolume;
                        target.Mute = data.Muted;
                    }
                    catch
                    {
                        // target without a volume interface
                    }
                };

                _volumeSource.OnVolumeNotification += _volumeHandler;

                try
                {
                    _targetDevice.AudioEndpointVolume.MasterVolumeLevelScalar = _volumeSource.MasterVolumeLevelScalar;
                    _targetDevice.AudioEndpointVolume.Mute = _volumeSource.Mute;
                }
                catch
                {
                    // target without a volume interface
                }
            }
            catch
            {
                // cable without a volume interface
            }
        }

        private void StopVolumeMirror()
        {
            if (_volumeSource != null && _volumeHandler != null)
            {
                try { _volumeSource.OnVolumeNotification -= _volumeHandler; } catch { }
            }

            _volumeSource = null;
            _volumeHandler = null;
        }

        /// <summary>
        /// Windows volume, 0..1, of the endpoint the Windows flyout and the volume
        /// keys act on: the default output while running (the cable when routing),
        /// otherwise whatever Windows is currently playing to.
        /// </summary>
        public float GetVolume()
        {
            try
            {
                if (_sourceDevice != null)
                    return _sourceDevice.AudioEndpointVolume.MasterVolumeLevelScalar;

                using MMDevice device = _enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
                return device.AudioEndpointVolume.MasterVolumeLevelScalar;
            }
            catch
            {
                return 1f;
            }
        }

        /// <summary>
        /// Sets the same volume Windows shows. While routing, the cable carries the
        /// level, so the mirrored value is pushed onto the real output here as well
        /// instead of waiting for a change notification.
        /// </summary>
        public void SetVolume(float value)
        {
            value = Math.Clamp(value, 0f, 1f);

            try
            {
                if (_sourceDevice != null)
                {
                    _sourceDevice.AudioEndpointVolume.MasterVolumeLevelScalar = value;

                    if (_volumeSource != null && _targetDevice != null)
                        _targetDevice.AudioEndpointVolume.MasterVolumeLevelScalar = value;
                }
                else
                {
                    using MMDevice device = _enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
                    device.AudioEndpointVolume.MasterVolumeLevelScalar = value;
                }
            }
            catch
            {
                // some virtual devices do not expose a volume interface
            }
        }

        private void OnRecordingStopped(object sender, StoppedEventArgs e)
        {
            if (e.Exception != null) LastError = e.Exception.Message;
        }

        private void OnDataAvailable(object sender, WaveInEventArgs e)
        {
            try
            {
                if (_capture == null || _buffer == null || _resampler == null) return;

                WaveFormat wf = _capture.WaveFormat;
                int channels = wf.Channels;
                int bytesPerSample = wf.BitsPerSample / 8;
                int bytesPerFrame = channels * bytesPerSample;
                if (bytesPerFrame <= 0) return;

                int frames = e.BytesRecorded / bytesPerFrame;
                if (frames <= 0) return;

                int needed = frames * 2;
                if (_stereo.Length < needed) _stereo = new float[needed + 8192];

                byte[] srcBytes = e.Buffer;
                bool isFloatInput = IsIeeeFloat(wf);

                for (int f = 0; f < frames; f++)
                {
                    int o = f * bytesPerFrame;
                    if (isFloatInput)
                    {
                        _stereo[f * 2] = BitConverter.ToSingle(srcBytes, o);
                        _stereo[f * 2 + 1] = channels > 1 ? BitConverter.ToSingle(srcBytes, o + 4) : _stereo[f * 2];
                    }
                    else
                    {
                        _stereo[f * 2] = BinaryPrimitives.ReadInt16LittleEndian(new ReadOnlySpan<byte>(srcBytes, o, 2)) / 32768f;
                        _stereo[f * 2 + 1] = channels > 1
                            ? BinaryPrimitives.ReadInt16LittleEndian(new ReadOnlySpan<byte>(srcBytes, o + bytesPerSample, 2)) / 32768f
                            : _stereo[f * 2];
                    }
                }

                _processor.Process(_stereo, frames, 2);
                _spectrum.Push(_stereo, frames, 2);

                int outFrames = _resampler.Process(_stereo, frames, ref _resampled);
                if (outFrames <= 0) return;

                WriteOutput(outFrames);
            }
            catch (Exception ex)
            {
                LastError = ex.Message;
            }
        }

        private void WriteOutput(int outFrames)
        {
            WaveFormat fmt = _outFormat;
            int channels = fmt.Channels;
            int bytesPerSample = fmt.BitsPerSample / 8;
            int bytesPerFrame = channels * bytesPerSample;
            int total = outFrames * bytesPerFrame;

            if (_outBytes.Length < total) _outBytes = new byte[total + 16384];

            bool isFloat = IsIeeeFloat(fmt);

            for (int f = 0; f < outFrames; f++)
            {
                float l = _resampled[f * 2];
                float r = _resampled[f * 2 + 1];
                int o = f * bytesPerFrame;

                for (int c = 0; c < channels; c++)
                {
                    float v;
                    if (c == 0) v = l;
                    else if (c == 1) v = r;
                    else if (c < 4) v = (l + r) * 0.5f; // rear / centre get the mix
                    else v = 0f;

                    if (isFloat)
                        BinaryPrimitives.WriteInt32LittleEndian(new Span<byte>(_outBytes, o + c * 4, 4),
                            BitConverter.SingleToInt32Bits(v));
                    else
                    {
                        float clamped = Math.Clamp(v, -1f, 1f);
                        short s = (short)(clamped * 32767f);
                        BinaryPrimitives.WriteInt16LittleEndian(new Span<byte>(_outBytes, o + c * 2, 2), s);
                    }
                }
            }

            _buffer.AddSamples(_outBytes, 0, total);
        }

        /// <summary>
        /// WASAPI exposes its mix format as WAVEFORMATEXTENSIBLE, so the encoding
        /// has to be read from the sub format GUID rather than the encoding enum.
        /// </summary>
        private static bool IsIeeeFloat(WaveFormat format)
        {
            if (format.Encoding == WaveFormatEncoding.IeeeFloat) return true;
            return format.BitsPerSample == 32 && SubFormatTag(format) == 3;
        }

        private static bool IsPcm16(WaveFormat format)
        {
            if (format.Encoding == WaveFormatEncoding.Pcm && format.BitsPerSample == 16) return true;
            return format.BitsPerSample == 16 && SubFormatTag(format) == 1;
        }

        private static int SubFormatTag(WaveFormat format)
        {
            if (format is not WaveFormatExtensible extensible) return -1;
            byte[] guid = extensible.SubFormat.ToByteArray();
            return BitConverter.ToInt32(guid, 0);
        }

        public void Dispose()
        {
            Stop();
            _enumerator.Dispose();
        }
    }
}
