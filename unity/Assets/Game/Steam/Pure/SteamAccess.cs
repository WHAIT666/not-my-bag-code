#nullable enable
using System.Linq;

namespace NotMyBag.Steam
{
    /// <summary>Opening Steam shows this player to their friends, in the example game. Only somebody who plays does it, or a check that is about Steam.</summary>
    public static class SteamAccess
    {
        private static readonly string[] About = { "-checkSteam", "-checkRoom" }, Alone = { "-photos", "-tour", "-demoMic", "-batchmode" };

        public static bool IsAllowed(string[] arguments) => arguments.Any(a => About.Contains(a)) || !arguments.Any(a => a.StartsWith("-check") || Alone.Contains(a));
    }
}
