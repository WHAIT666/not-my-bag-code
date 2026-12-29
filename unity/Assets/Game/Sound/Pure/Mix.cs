#nullable enable
using System;
using System.Collections.Generic;

namespace NotMyBag.Audio
{
    public enum Group : byte { Rest, Gong, Bell, Latch, Alarm, Train, Weather, Steps, Music, Voices }

    /// <summary>How loud each thing is, from docs/SONS.md, "Mistura". Voices only push down the train, the weather and the music: talking must never hide a bag that opens.</summary>
    public sealed class Mix
    {
        private const float FullUntil = 1f, FadeOver = 0.5f, AtTheEnd = -8f, FallPerSecond = 60f, RisePerSecond = 20f, Silence = -80f;
        public const float WholeTrainFloor = -4f;

        private readonly struct Duck
        {
            public Duck(Group by, Group what, float db, float seconds) { By = by; What = what; Db = db; Seconds = seconds; }
            public Group By { get; }
            public Group What { get; }
            public float Db { get; }
            public float Seconds { get; }
        }

        private static readonly Duck[] Ducks =
        {
            new Duck(Group.Gong, Group.Voices, -6f, 1.2f), new Duck(Group.Gong, Group.Rest, -10f, 1.2f), new Duck(Group.Gong, Group.Bell, -10f, 1.2f), new Duck(Group.Gong, Group.Alarm, -10f, 1.2f),
            new Duck(Group.Gong, Group.Train, -10f, 1.2f), new Duck(Group.Gong, Group.Weather, -10f, 1.2f), new Duck(Group.Gong, Group.Steps, -10f, 1.2f), new Duck(Group.Gong, Group.Music, -10f, 1.2f),
            new Duck(Group.Bell, Group.Train, -6f, 0.6f), new Duck(Group.Bell, Group.Weather, -6f, 0.6f), new Duck(Group.Bell, Group.Steps, -6f, 0.6f),
            new Duck(Group.Latch, Group.Train, -6f, 0.4f), new Duck(Group.Latch, Group.Weather, -6f, 0.4f),
            new Duck(Group.Voices, Group.Train, -4f, 0.4f), new Duck(Group.Voices, Group.Weather, -4f, 0.4f), new Duck(Group.Voices, Group.Music, -10f, 0.4f)
        };

        private static readonly int Groups = Enum.GetValues(typeof(Group)).Length;
        private readonly float[] _until = new float[Groups];
        private readonly float[] _db = new float[Groups];

        public static Group GroupOf(string sound)
        {
            if (sound == "inspector_gong") return Group.Gong;
            if (sound == "service_bell") return Group.Bell;
            if (sound == "bag_latch") return Group.Latch;
            if (sound == "item_cuckoo" || sound == "item_alarm" || sound == "service_complaint" || sound == "service_not_soup" || sound == "train_brake") return Group.Alarm;
            if (sound.StartsWith("train_")) return Group.Train;
            if (sound.StartsWith("weather_")) return Group.Weather;
            if (sound.StartsWith("step_")) return Group.Steps;
            if (sound.StartsWith("music_")) return Group.Music;
            return sound.StartsWith("voice_") ? Group.Voices : Group.Rest;
        }

        /// <summary>Something of this group sounds now, or somebody talks.</summary>
        public void Sounds(Group group, float now)
        {
            foreach (var duck in Ducks) if (duck.By == group) _until[(int)group] = Math.Max(_until[(int)group], now + duck.Seconds);
        }

        public void Advance(float now, float seconds)
        {
            for (var g = 0; g < Groups; g++)
            {
                var goal = 0f;
                foreach (var duck in Ducks) if ((int)duck.What == g && now < _until[(int)duck.By]) goal = Math.Min(goal, duck.Db);
                _db[g] = goal < _db[g] ? Math.Max(goal, _db[g] - FallPerSecond * seconds) : Math.Min(goal, _db[g] + RisePerSecond * seconds);
            }
        }

        public float Db(Group group) => _db[(int)group];

        /// <summary>Whole until one metre, then down to -8 dB at the reach, and gone half a metre later.</summary>
        public static float Distance(float metres, float reach)
        {
            if (reach <= 0f || metres <= FullUntil) return 0f;
            if (metres <= reach) return AtTheEnd * (metres - FullUntil) / Math.Max(0.01f, reach - FullUntil);
            return metres >= reach + FadeOver ? Silence : AtTheEnd + (Silence - AtTheEnd) * (metres - reach) / FadeOver;
        }

        /// <summary>Unity divides a sound of one channel between the two sides, and one of two channels it does not. This puts both alike, as docs/SONS.md counts them.</summary>
        public const float OneChannelDb = -3f;

        public static float ToLinear(float db) => db <= Silence ? 0f : (float)Math.Pow(10.0, db / 20.0);
    }
}
