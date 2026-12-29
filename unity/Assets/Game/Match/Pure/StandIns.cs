#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace NotMyBag.Match
{
    /// <summary>What the players of the game itself are called: the same in every language and in every window. A passenger is only somebody who rings a bell.</summary>
    public static class StandIns
    {
        /// <summary>One for each seat.</summary>
        public static readonly IReadOnlyList<string> Names = new[] { "Otto", "Vera", "Ivo", "Nina", "Hugo", "Ada" };

        /// <param name="seats">Every seat that the game plays.</param>
        /// <param name="people">Names of the people in the room. A stand-in never has the first name of one of them.</param>
        public static string NameOf(int seat, IEnumerable<int> seats, IEnumerable<string> people)
        {
            var taken = new HashSet<string>(people.Select(p => p.Trim().Split(' ')[0]), StringComparer.OrdinalIgnoreCase);
            var given = new Dictionary<int, string>();
            var others = seats.Append(seat).Distinct().OrderBy(s => s).ToList();
            foreach (var one in others) if (!taken.Contains(Names[one])) given[one] = Names[one];
            foreach (var one in others.Where(s => !given.ContainsKey(s)))
                // With six seats and six names, somebody could only be left without one if a person were called two of them.
                given[one] = Names.FirstOrDefault(n => !taken.Contains(n) && !given.ContainsValue(n)) ?? Names[one] + " II";
            return given[seat];
        }
    }

    /// <summary>Who this player may see, by what the host told them. Furniture is for the window to look at.</summary>
    public static class Sight
    {
        public const float NameMetres = 8f;

        /// <summary>Whether the name of somebody at this place may be over their head: near, with the light on, and with no wall or closed door on the way.</summary>
        public static bool MayName(PlayerView view, float x, float z, float theirX, float theirZ)
        {
            if (view.IsDark || (view.Phase != Phase.Journey && view.Phase != Phase.Free)) return false;
            if (!((x - theirX) * (x - theirX) + (z - theirZ) * (z - theirZ) <= NameMetres * NameMetres)) return false;
            return Client.TrainPlan.RoomAt(x, z) >= 0 && Client.TrainPlan.RoomAt(theirX, theirZ) >= 0 && Client.TrainPlan.Sees(x, z, theirX, theirZ, view.ClosedDoors);
        }
    }
}
