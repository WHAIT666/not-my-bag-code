using System;

namespace NotMyBag.Voice
{
    public enum Sound { Quiet, LoudSpeech, Shout }

    /// <summary>A computer voice with harmonics like a person's, for tests that must not record anyone.</summary>
    public sealed class SyntheticVoice : IVoiceSource
    {
        private const float SpeechDb = -26f;
        private const int Harmonics = 20;

        private readonly Random _random = new Random(1);
        private readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew();
        private readonly float _shoutGainDb, _variationDb;
        private readonly bool _realTime;
        private double _amplitude;
        private long _sample;

        /// <param name="shoutGainDb">How much louder than loud speech this voice shouts.</param>
        /// <param name="variationDb">Each phrase is this much louder or quieter, at random.</param>
        /// <param name="realTime">Speaks at normal speed. Otherwise as fast as it is read.</param>
        public SyntheticVoice(float shoutGainDb, float variationDb, bool realTime)
        {
            _shoutGainDb = shoutGainDb;
            _variationDb = variationDb;
            _realTime = realTime;
        }

        public int SampleRate => 48000;
        public string Problem { get; private set; }
        public int Waiting => _realTime ? (int)Math.Max(0, (long)(_clock.Elapsed.TotalSeconds * SampleRate) - _sample) : SampleRate;
        /// <summary>Level of what is being said, from 0 to 1, before any change on the way.</summary>
        public float Rms { get; private set; }

        public void Say(Sound sound)
        {
            var db = sound == Sound.Quiet ? -80 : SpeechDb + (sound == Sound.Shout ? _shoutGainDb : 0) + (_random.NextDouble() * 2 - 1) * _variationDb;
            Rms = (float)Math.Pow(10, db / 20);
            double power = 0;
            for (var h = 1; h <= Harmonics; h++) power += 0.5 / (h * h);
            _amplitude = Rms / Math.Sqrt(power);
        }

        /// <summary>Behaves like a microphone that was unplugged.</summary>
        public void Unplug() => Problem = "unplugged";

        public bool TryRead(float[] frame)
        {
            if (Problem != null || Waiting < frame.Length) return false;
            for (var i = 0; i < frame.Length; i++, _sample++)
            {
                var t = (double)_sample / SampleRate;
                double sum = 0;
                for (var h = 1; h <= Harmonics; h++) sum += Math.Sin(2 * Math.PI * 160 * h * t) / h;
                frame[i] = (float)(_amplitude * sum);
            }
            return true;
        }

        public void SkipToNow()
        {
            if (_realTime) _sample = (long)(_clock.Elapsed.TotalSeconds * SampleRate);
        }

        public void Dispose() { }
    }
}
