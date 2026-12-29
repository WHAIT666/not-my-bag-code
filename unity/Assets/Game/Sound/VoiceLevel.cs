using MetaVoiceChat.Output;
using UnityEngine;

namespace NotMyBag.Audio
{
    /// <summary>Brings every microphone to about the same loudness, slowly, so that a shout is still louder than speech.</summary>
    public sealed class VoiceLevel : VcOutputFilter
    {
        private const float Wanted = 0.1f, Ceiling = 0.5f, Quietest = 0.004f, MostGain = 8f, Slowness = 0.02f;      // -20 dB, -6 dB, +18 dB

        private float _usual = Wanted;

        /// <summary>Of the last frame, for the mouth: about 0.6 while somebody talks as usual.</summary>
        public float Loudness { get; private set; }

        protected override void Filter(int index, float[] samples, float targetLatency)
        {
            var sum = 0f;
            foreach (var s in samples) sum += s * s;
            var rms = Mathf.Sqrt(sum / samples.Length);
            // Silence between words must not raise the noise of the room, nor a shout lower the speech after it.
            if (rms > Quietest) _usual = Mathf.Lerp(_usual, Mathf.Min(rms, _usual * 2f), Slowness);
            Loudness = Mathf.Clamp01(rms / Mathf.Max(_usual, Quietest) * 0.6f);
            var gain = Mathf.Min(MostGain, Wanted / Mathf.Max(_usual, Quietest));
            for (var i = 0; i < samples.Length; i++)
            {
                var s = samples[i] * gain;
                samples[i] = Ceiling * (float)System.Math.Tanh(s / Ceiling);
            }
        }
    }
}
