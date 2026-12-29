using System;

namespace NotMyBag.Voice
{
    /// <summary>
    /// The game itself, out of the loudspeakers and into the microphone, must not count as a shout: docs/DESENHO.md, section 8. With a noise that
    /// it knows, the game learns how much louder or quieter its own sound comes back. Everything here is a Score of ShoutDetector, in dB.
    /// </summary>
    public static class Echo
    {
        /// <summary>A shout must be this much above what the game puts in the room.</summary>
        public const float Margin = 6f;
        public const float RemembersSeconds = 0.5f;

        /// <returns>Microphone minus output, or null when the microphone does not hear the game, as with headphones.</returns>
        public static float? Coupling(float quiet, float during, float output) => output <= FrameLevels.Silence || during < quiet + Margin ? (float?)null : during - output;

        /// <param name="output">The loudest of the last moment.</param>
        public static bool IsOurs(float score, float output, float? coupling) => coupling.HasValue && score < output + coupling.Value + Margin;
    }

    /// <summary>The loudest that something was in the last half second.</summary>
    public sealed class LoudestLately
    {
        private readonly float[] _scores = new float[(int)Math.Ceiling(Echo.RemembersSeconds / ShoutDetector.FrameSeconds)];
        private int _next;

        public LoudestLately() => Array.Fill(_scores, FrameLevels.Silence);

        public float Add(float score)
        {
            _scores[_next] = score;
            _next = (_next + 1) % _scores.Length;
            var loudest = FrameLevels.Silence;
            foreach (var s in _scores) loudest = Math.Max(loudest, s);
            return loudest;
        }
    }
}
