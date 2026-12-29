using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace NotMyBag.Voice
{
    /// <summary>
    /// The only place that opens the microphone. It works with or without a match. Every frame goes first to
    /// the shout detector and then to the voice, so muting the voice never hides a shout.
    /// </summary>
    public sealed class LocalVoice : MonoBehaviour
    {
        private const float RetrySeconds = 1f;
        // After a long pause of the game, old sound still counts as a shout, but nobody wants to hear it late,
        // and encoding it all at once would stop the game again.
        private const int NewestFramesHeard = 10;

        private readonly Dictionary<string, float> _thresholds = new Dictionary<string, float>(), _echoes = new Dictionary<string, float>();
        private Func<string, IVoiceSource> _openSource;
        private Func<string[]> _devices;
        private IVoiceSource _source;
        private ShoutDetector _detector;
        private float[] _frame;
        private float _retryAt;
        private bool _open;

        public static LocalVoice Current { get; private set; }

        /// <summary>The device the player chose, or null for the first one.</summary>
        public string Chosen { get; private set; }
        /// <summary>The device in use now, or null while there is none.</summary>
        public string Active { get; private set; }
        /// <summary>There is a device, and it gives no sound: another program has it, or Windows does not allow it.</summary>
        public bool IsBlocked { get; private set; }
        /// <summary>Stops the voice from being sent. Shouts still count.</summary>
        public bool Muted { get; set; }
        /// <summary>False until this device has a threshold. Without one, no shout is noticed.</summary>
        public bool IsCalibrated => Active != null && _thresholds.ContainsKey(Active);
        /// <summary>Loudness now, in dB.</summary>
        public float Level => _detector?.Score ?? FrameLevels.Silence;
        /// <summary>Frames since the voice was opened. Never goes back, not even when the device changes.</summary>
        public int FramesRead { get; private set; }

        /// <summary>What the game puts in the loudspeakers: see OutputMeter.</summary>
        public Func<float> Output { get; set; } = () => FrameLevels.Silence;

        public event Action Shouted;
        /// <summary>Frame number and samples. The samples are only valid during the call.</summary>
        public event Action<int, float[]> FrameReady;

        /// <summary>Starts listening. The last two parameters let tests replace the real microphones.</summary>
        public void Open(Func<string, IVoiceSource> openSource = null, Func<string[]> devices = null)
        {
            Close();
            _openSource = openSource ?? (device => new MicCapture(device));
            _devices = devices ?? (() => Microphone.devices);
            _open = true;
            _retryAt = 0f;
        }

        public void Close()
        {
            _open = IsBlocked = false;
            Drop();
        }

        public void Choose(string device)
        {
            Chosen = device;
            IsBlocked = false;
            if (device != Active) Reopen();
        }

        /// <summary>Each device needs its own threshold, from Calibration.</summary>
        public void SetThreshold(string device, float threshold)
        {
            _thresholds[device] = threshold;
            if (device == Active) _detector.Threshold = threshold;
        }

        /// <summary>From Echo. Null when this device does not hear the game.</summary>
        public void SetEcho(string device, float? coupling)
        {
            if (coupling.HasValue) _echoes[device] = coupling.Value; else _echoes.Remove(device);
        }

        private bool IsOurs => Echo.IsOurs(_detector.Score, Output(), _echoes.TryGetValue(Active, out var coupling) ? coupling : (float?)null);

        private void Awake() => Current = this;

        private void OnDestroy()
        {
            Close();
            if (Current == this) Current = null;
        }

        private void Update()
        {
            if (!_open) return;
            if (Time.realtimeSinceStartup >= _retryAt)
            {
                _retryAt = Time.realtimeSinceStartup + RetrySeconds;
                // Also goes back to the chosen device when it is plugged in again.
                if (Active == null || (Chosen != null && Active != Chosen && _devices().Contains(Chosen))) Reopen();
            }
            if (_source == null) return;

            var waiting = _source.Waiting / _frame.Length;
            while (_source.TryRead(_frame))
            {
                // Not as soon as it opens: some open, and give nothing.
                IsBlocked = false;
                _detector.Process(_frame);
                if (_detector.Fired && !IsOurs) Shouted?.Invoke();
                if (waiting-- <= NewestFramesHeard) FrameReady?.Invoke(FramesRead, _frame);
                FramesRead++;
            }
            if (_source.Problem == null) return;
            Debug.LogWarning($"[voice] {Active}: {_source.Problem}");
            IsBlocked = true;
            Drop();
        }

        private void Reopen()
        {
            Drop();
            if (!_open) return;
            var devices = _devices();
            if (devices.Length == 0)
            {
                // Nothing is blocked when nothing is there.
                IsBlocked = false;
                return;
            }
            var device = devices.Contains(Chosen) ? Chosen : devices[0];
            var source = _openSource(device);
            if (source.Problem != null)
            {
                Debug.LogWarning($"[voice] {device}: {source.Problem}");
                source.Dispose();
                IsBlocked = true;
                return;
            }
            _source = source;
            Active = device;
            _detector = new ShoutDetector(source.SampleRate);
            if (_thresholds.TryGetValue(device, out var threshold)) _detector.Threshold = threshold;
            _frame = new float[Mathf.RoundToInt(source.SampleRate * ShoutDetector.FrameSeconds)];
        }

        private void Drop()
        {
            _source?.Dispose();
            _source = null;
            _detector = null;
            Active = null;
        }
    }
}
