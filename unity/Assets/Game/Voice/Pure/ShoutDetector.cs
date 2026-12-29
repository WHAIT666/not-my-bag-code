using System;

namespace NotMyBag.Voice
{
    /// <summary>Loudness of one 20 ms frame, in dB relative to full scale. Speech cannot be rebuilt from this.</summary>
    public readonly struct FrameLevels
    {
        public const float Silence = -120f;

        public FrameLevels(float total, float low, float mid, float high, float air, float peak)
        {
            Total = total; Low = low; Mid = mid; High = high; Air = air; Peak = peak;
        }

        public float Total { get; }
        public float Low { get; }       // below 500 Hz
        public float Mid { get; }       // 500 to 1500 Hz
        public float High { get; }      // 1500 to 4000 Hz
        public float Air { get; }       // above 4000 Hz
        public float Peak { get; }
    }

    /// <summary>
    /// Tells a shout from loud speech by how loud the 500 to 4000 Hz range stays for 200 ms. That range grows
    /// more than the rest when people raise their voice, and it leaves out bumps on the table.
    /// Free of UnityEngine, so src/Rules.Tests can test it.
    /// </summary>
    public sealed class ShoutDetector
    {
        public const float FrameSeconds = 0.02f;
        public const int WindowFrames = 10;
        private const float RearmDb = 3f;

        private readonly Filter _lowSplit, _midSplit, _highSplit;
        private readonly double[] _window = new double[WindowFrames];
        private int _frames;
        private bool _armed = true;

        public ShoutDetector(int sampleRate)
        {
            if (sampleRate < 16000) throw new ArgumentOutOfRangeException(nameof(sampleRate), "At least 16 kHz.");
            _lowSplit = new Filter(sampleRate, 500);
            _midSplit = new Filter(sampleRate, 1500);
            _highSplit = new Filter(sampleRate, 4000);
        }

        /// <summary>Level that counts as a shout, from Calibration.</summary>
        public float Threshold { get; set; } = float.PositiveInfinity;

        /// <summary>Loudness of the last 200 ms, in dB.</summary>
        public float Score { get; private set; } = FrameLevels.Silence;

        /// <summary>True on the frame where a shout starts. The voice must drop before another one counts.</summary>
        public bool Fired { get; private set; }

        public FrameLevels Process(float[] frame)
        {
            double total = 0, low = 0, mid = 0, high = 0, air = 0;
            var peak = 0f;
            foreach (var x in frame)
            {
                var a = _lowSplit.Split(x, out var rest);
                var b = _midSplit.Split(rest, out rest);
                var c = _highSplit.Split(rest, out var d);
                total += x * x; low += a * a; mid += b * b; high += c * c; air += d * d;
                peak = Math.Max(peak, Math.Abs(x));
            }

            _window[_frames++ % WindowFrames] = (mid + high) / frame.Length;
            double sum = 0;
            foreach (var p in _window) sum += p;
            Score = Db(sum / WindowFrames);

            Fired = _armed && Score >= Threshold;
            if (Fired) _armed = false;
            else if (Score < Threshold - RearmDb) _armed = true;

            return new FrameLevels(Db(total / frame.Length), Db(low / frame.Length), Db(mid / frame.Length),
                Db(high / frame.Length), Db(air / frame.Length), Db(peak * peak));
        }

        public void Reset()
        {
            Array.Clear(_window, 0, WindowFrames);
            _lowSplit.Reset(); _midSplit.Reset(); _highSplit.Reset();
            _frames = 0;
            _armed = true;
            Fired = false;
            Score = FrameLevels.Silence;
        }

        private static float Db(double power) => power <= 1e-12 ? FrameLevels.Silence : (float)(10 * Math.Log10(power));

        /// <summary>
        /// Second order Butterworth split (state variable filter). Subtracting the low part from the input
        /// instead would leak bumps on the table into the shout range.
        /// </summary>
        private sealed class Filter
        {
            private readonly double _g, _k, _scale;
            private double _s1, _s2;

            public Filter(int sampleRate, double cutoff)
            {
                _g = Math.Tan(Math.PI * cutoff / sampleRate);
                _k = Math.Sqrt(2);
                _scale = 1 / (1 + _k * _g + _g * _g);
            }

            public double Split(double x, out double above)
            {
                above = (x - (_k + _g) * _s1 - _s2) * _scale;
                var band = _g * above + _s1;
                _s1 = _g * above + band;
                var below = _g * band + _s2;
                _s2 = _g * band + below;
                return below;
            }

            public void Reset() => _s1 = _s2 = 0;
        }
    }

    /// <summary>Finds one person's threshold on one microphone from a few loud phrases and a few shouts.</summary>
    public static class Calibration
    {
        /// <summary>Below this distance a threshold would be a coin toss.</summary>
        public const float SmallestGapDb = 4f;

        /// <param name="speechScores">Highest Score of each loud phrase.</param>
        /// <param name="shoutScores">Highest Score of each shout.</param>
        /// <param name="gap">Distance between the median shout and the median loud phrase, in dB.</param>
        /// <returns>False when the microphone or the person does not separate the two.</returns>
        public static bool TryFindThreshold(float[] speechScores, float[] shoutScores, out float threshold, out float gap)
        {
            var speech = Median(speechScores);
            var shout = Median(shoutScores);
            gap = shout - speech;
            threshold = speech + gap / 2;
            return gap >= SmallestGapDb;
        }

        private static float Median(float[] values)
        {
            if (values.Length == 0) throw new ArgumentException("No values.", nameof(values));
            var sorted = (float[])values.Clone();
            Array.Sort(sorted);
            var middle = sorted.Length / 2;
            return sorted.Length % 2 == 1 ? sorted[middle] : (sorted[middle - 1] + sorted[middle]) / 2;
        }
    }
}
