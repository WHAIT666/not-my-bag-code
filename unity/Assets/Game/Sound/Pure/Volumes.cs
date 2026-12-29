#nullable enable
using System;
using System.Linq;
using NotMyBag.Client;

namespace NotMyBag.Audio
{
    /// <summary>What the player chose for each kind of sound, from 0 to 1. Ears are not a straight line, so half of the slide sounds like half.</summary>
    public static class Volumes
    {
        /// <summary>For the voice of each seat, from 0 to 100. Only for this room.</summary>
        public static int[] People { get; } = Enumerable.Repeat(100, Seats).ToArray();

        // Six who play and one who watches.
        private const int Seats = 7;

        public static float Of(Group group, SettingsFile settings)
        {
            var own = group == Group.Voices ? settings.VoiceVolume : group == Group.Music ? settings.MusicVolume : group == Group.Train || group == Group.Weather ? settings.TrainVolume : settings.EffectsVolume;
            return Curve(settings.MainVolume) * Curve(own);
        }

        public static float OfPerson(int seat) => seat >= 0 && seat < People.Length ? Curve(People[seat]) : 1f;

        public static void Forget() => Array.Fill(People, 100);

        private static float Curve(int percent) => percent / 100f * (percent / 100f);
    }
}
