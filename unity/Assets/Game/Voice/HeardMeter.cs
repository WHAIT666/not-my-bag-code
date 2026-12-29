using MetaVoiceChat.Output;
using UnityEngine;

namespace NotMyBag.Voice
{
    /// <summary>Counts the voice frames that arrived from another player and how loud they were.</summary>
    public sealed class HeardMeter : VcOutputFilter
    {
        private double _sumOfSquares;
        private long _samples;

        public int Frames { get; private set; }
        public float Rms => _samples == 0 ? 0f : Mathf.Sqrt((float)(_sumOfSquares / _samples));

        protected override void Filter(int index, float[] samples, float targetLatency)
        {
            Frames++;
            _samples += samples.Length;
            foreach (var s in samples) _sumOfSquares += s * s;
        }
    }
}
