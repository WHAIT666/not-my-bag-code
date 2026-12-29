#nullable enable
using System;
using System.Linq;

namespace NotMyBag.Client
{
    public enum Weather : byte { Clear, Rain, Fog, Snow, Storm }

    /// <summary>
    /// The weather of each station, and when lightning strikes. Both come only from the number that the host draws for the night, so every
    /// PC sees the same. That number has nothing to do with the draws of the rules. Free of UnityEngine.
    /// </summary>
    public static class WeatherDraw
    {
        /// <summary>One strike in each. Far more than the two seconds that docs/MODELOS.md asks for.</summary>
        public const float StrikeEvery = 9f;
        private const float LatestStrike = 6f, SecondPulse = 0.24f;
        private static readonly int Kinds = Enum.GetValues(typeof(Weather)).Length;

        /// <summary>All five come up before any comes again, and never the same twice in a row.</summary>
        /// <param name="station">From 1. Before a match, 0, the night is clear.</param>
        public static Weather For(int night, int station)
        {
            if (station < 1) return Weather.Clear;
            var round = (station - 1) / Kinds;
            var order = Shuffled(night, round);
            if (round > 0 && Shuffled(night, round - 1)[Kinds - 1] == order[0]) (order[0], order[1]) = (order[1], order[0]);
            return (Weather)order[(station - 1) % Kinds];
        }

        /// <summary>How bright the lightning is, from 0 to 1. A strike is two pulses.</summary>
        /// <param name="fewer">The setting for who cannot bear flashes: one pulse, a third as strong and twice as slow.</param>
        public static float Flash(int night, float seconds, bool fewer)
        {
            var since = seconds - StrikeAt(night, Strike(seconds));
            if (since < 0f) return 0f;
            return fewer ? Pulse(since, 0.3f, 0.8f) / 3f : Math.Max(Pulse(since, 0.06f, 0.2f) * 0.7f, Pulse(since - SecondPulse, 0.06f, 0.5f));
        }

        /// <summary>Which strike this is, to draw where it falls.</summary>
        public static int Strike(float seconds) => (int)(seconds / StrikeEvery);

        /// <summary>A number from 0 to 1, always the same for the same three.</summary>
        public static float Draw(int night, int what, int index)
        {
            unchecked
            {
                var h = (uint)night * 374761393u + (uint)what * 668265263u + (uint)index * 2246822519u;
                h = (h ^ h >> 15) * 2246822519u;
                h = (h ^ h >> 13) * 3266489917u;
                return ((h ^ h >> 16) & 0xFFFFFF) / (float)0x1000000;
            }
        }

        private static float StrikeAt(int night, int strike) => strike * StrikeEvery + 1f + (LatestStrike - 1f) * Draw(night, 71, strike);

        private static float Pulse(float since, float rise, float fall) => since < 0f || since > rise + fall ? 0f : since < rise ? since / rise : 1f - (since - rise) / fall;

        private static int[] Shuffled(int night, int round) => Enumerable.Range(0, Kinds).OrderBy(i => Draw(night, 50 + round, i)).ToArray();
    }
}
