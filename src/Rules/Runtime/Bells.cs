using System;
using System.Collections.Generic;
using System.Linq;

namespace NotMyBag.Rules
{
    public enum BellKind { Soup, Window, Together }

    /// <summary>A passenger who will ring: when, where and what for.</summary>
    public sealed class Bell
    {
        public Bell(int ringMs, int room, BellKind kind) { RingMs = ringMs; Room = room; Kind = kind; }
        public int RingMs { get; }
        public int Room { get; }
        public BellKind Kind { get; }
    }

    /// <summary>Draws the bells of a station. Rules 29 to 33. It knows the clock and the rooms, and must never be told about owners, items or places.</summary>
    public static class Bells
    {
        /// <param name="bagRooms">The rooms with bags. A room may come twice.</param>
        /// <param name="random">From 0 to 1, 1 excluded. Not the one that deals the items.</param>
        public static List<Bell> Draw(RulesConfig c, int players, IEnumerable<int> bagRooms, int noticeMs, int tunnelMs, Func<double> random)
        {
            int Between(int from, int to) => from + (int)(random() * (to - from + 1));
            var sealMs = noticeMs + c.NoticeToSealMs;
            var tunnelEnd = tunnelMs + c.TunnelMs;
            var times = new List<int>
            {
                Between(c.Bell1FromMs, c.Bell1ToMs), Between(c.Bell2FromMs, c.Bell2ToMs), sealMs + Between(c.Bell3FromMs, c.Bell3ToMs), tunnelEnd,
                Between(c.Bell5FromMs, c.Bell5ToMs), sealMs + Between(c.Bell6FromMs, c.Bell6ToMs)
            };
            var kinds = new List<BellKind> { BellKind.Soup, BellKind.Soup, BellKind.Window, BellKind.Together };
            for (var i = kinds.Count - 1; i > 0; i--)
            {
                var j = (int)(random() * (i + 1));
                (kinds[i], kinds[j]) = (kinds[j], kinds[i]);
            }
            kinds.Add(BellKind.Soup);
            kinds.Add(BellKind.Window);

            var count = players >= c.BellsSixFrom ? 6 : players >= c.BellsFiveFrom ? 5 : 4;
            bool Dark(int t) => t >= tunnelMs && t < tunnelEnd;
            var order = Enumerable.Range(0, count).Select(i => (Ms: Dark(times[i]) ? tunnelEnd : times[i], Kind: kinds[i])).OrderBy(b => b.Ms);
            var rooms = bagRooms.Distinct().OrderBy(r => r).ToList();
            var bells = new List<Bell>();
            foreach (var (ms, kind) in order)
            {
                // As if nobody ever served, or the choice of room would tell what people did.
                var free = rooms.Where(r => (bells.Count == 0 || bells[^1].Room != r) && !bells.Any(b => b.Room == r && ComplaintMs(c, b.RingMs, tunnelMs) >= ms)).ToList();
                // Never with the real numbers. Checks with a short journey crowd the bells.
                if (free.Count == 0) free = rooms;
                bells.Add(new Bell(ms, free[(int)(random() * free.Count)], kind));
            }
            return bells;
        }

        /// <summary>When a bell that rang at this moment gives up. The tunnel stops the clock, from its first instant.</summary>
        public static int ComplaintMs(RulesConfig c, int ringMs, int tunnelMs)
        {
            var end = ringMs + c.BellPatienceMs;
            return ringMs < tunnelMs && end >= tunnelMs ? end + c.TunnelMs : end;
        }
    }
}
