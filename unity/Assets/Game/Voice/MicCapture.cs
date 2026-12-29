using System;
using UnityEngine;

namespace NotMyBag.Voice
{
    /// <summary>Delivers 20 ms mono frames, oldest first.</summary>
    public interface IVoiceSource : IDisposable
    {
        int SampleRate { get; }
        /// <summary>Null while the source works.</summary>
        string Problem { get; }
        /// <summary>Samples captured and not yet read. Does not look at the sound itself.</summary>
        int Waiting { get; }
        /// <summary>Fills one frame and returns true, or returns false when there is none yet.</summary>
        bool TryRead(float[] frame);
        /// <summary>Drops whatever was captured and not read.</summary>
        void SkipToNow();
    }

    /// <summary>Reads one microphone, whether or not anyone is connected. Audio stays in memory for a few seconds and is never saved.</summary>
    public sealed class MicCapture : IVoiceSource
    {
        private const int BufferSeconds = 5;
        private const float SilentSeconds = 3f;

        private readonly string _device;
        private readonly AudioClip _clip;
        private float[] _interleaved = Array.Empty<float>();
        private int _read;
        private int _lastWrite;
        private float _lastProgress;

        public MicCapture(string device)
        {
            _device = device;
            _clip = Microphone.Start(device, true, BufferSeconds, 48000);
            _lastProgress = Time.realtimeSinceStartup;
            if (_clip == null) Problem = "O Windows não deixou abrir o microfone.";
        }

        public int SampleRate => _clip == null ? 48000 : _clip.frequency;
        public string Problem { get; private set; }

        public int Waiting
        {
            get
            {
                if (Problem != null) return 0;
                var write = Microphone.GetPosition(_device);
                if (write != _lastWrite)
                {
                    _lastWrite = write;
                    _lastProgress = Time.realtimeSinceStartup;
                }
                else if (!Microphone.IsRecording(_device) || Time.realtimeSinceStartup - _lastProgress > SilentSeconds)
                {
                    Problem = "O microfone deixou de dar som. Está ligado?";
                    return 0;
                }
                return (write - _read + _clip.samples) % _clip.samples;
            }
        }

        public bool TryRead(float[] frame)
        {
            if (Waiting < frame.Length) return false;
            var channels = _clip.channels;
            if (_interleaved.Length != frame.Length * channels) _interleaved = new float[frame.Length * channels];
            _clip.GetData(_interleaved, _read);
            for (var i = 0; i < frame.Length; i++)
            {
                var sum = 0f;
                for (var c = 0; c < channels; c++) sum += _interleaved[i * channels + c];
                frame[i] = sum / channels;
            }
            _read = (_read + frame.Length) % _clip.samples;
            return true;
        }

        public void SkipToNow()
        {
            if (Problem == null) _read = (_read + Waiting) % _clip.samples;
        }

        public void Dispose()
        {
            Microphone.End(_device);
            if (_clip != null) UnityEngine.Object.Destroy(_clip);
        }
    }
}
