using System;
using System.Linq;

namespace NotMyBag.Rules
{
    /// <summary>One rule that changes a single station. Section 8 of docs/MECANICAS.md. The number travels: new ones go at the end.</summary>
    public enum Special : byte
    {
        None,
        /// <summary>The quiet rooms are the dangerous ones.</summary>
        Suspicious,
        /// <summary>There is always something that smells, and the notice goes to the bag where it is.</summary>
        Dog,
        /// <summary>The tunnel lasts twice as long.</summary>
        Blackout
    }

    public static class Specials
    {
        private static readonly Special[] All = Enum.GetValues(typeof(Special)).Cast<Special>().Where(s => s != Special.None).ToArray();

        /// <summary>The rule of a station. It never knows who owns what, and never comes twice in a row.</summary>
        public static Special Draw(RulesConfig config, int station, Special before, Func<double> random)
        {
            if (config.SpecialsFromStation <= 0 || station < config.SpecialsFromStation) return Special.None;
            var others = All.Where(s => s != before).ToArray();
            return others[(int)(random() * others.Length)];
        }

        /// <summary>The numbers of a station with this rule.</summary>
        public static RulesConfig For(RulesConfig config, Special special)
        {
            if (special != Special.Blackout) return config;
            var longer = config.Copy();
            longer.TunnelMs = config.BlackoutMs;
            // The journey grows by as much, so that the time after the tunnel stays the same.
            longer.JourneyMs += config.BlackoutMs - config.TunnelMs;
            return longer;
        }
    }
}
