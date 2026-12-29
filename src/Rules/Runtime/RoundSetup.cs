using System.Collections.Generic;

namespace NotMyBag.Rules
{
    public enum ItemSize { Small, Large }
    public enum ItemTrait { Normal, Dirty, Noisy, Smelly, Alive }

    /// <summary>One contraband item. Its owner is the player at the same index: that is the round's secret.</summary>
    public sealed class ItemSetup
    {
        public ItemSetup(string id, ItemSize size, ItemTrait trait, double tieBreak)
        {
            Id = id; Size = size; Trait = trait; TieBreak = tieBreak;
        }

        public string Id { get; }
        public ItemSize Size { get; }
        public ItemTrait Trait { get; }
        /// <summary>Random draw that orders trials of equal value, lowest first.</summary>
        public double TieBreak { get; }
    }

    /// <summary>Everything fixed at boarding. Players, bags and items share the same index.</summary>
    public sealed class RoundSetup
    {
        public RoundSetup(IReadOnlyList<int> bagRooms, IReadOnlyList<ItemSetup> items, int noticeMs, int tunnelMs, int brakeMs,
            bool isLastStation, bool noiseRule, double noticeDraw, IReadOnlyList<double> brakeDraws, Special special = Special.None)
        {
            BagRooms = bagRooms; Items = items; NoticeMs = noticeMs; TunnelMs = tunnelMs; BrakeMs = brakeMs;
            IsLastStation = isLastStation; NoiseRule = noiseRule; NoticeDraw = noticeDraw; BrakeDraws = brakeDraws; Special = special;
        }

        public int PlayerCount => BagRooms.Count;
        public IReadOnlyList<int> BagRooms { get; }
        public IReadOnlyList<ItemSetup> Items { get; }
        public int NoticeMs { get; }
        public int TunnelMs { get; }
        public int BrakeMs { get; }
        public bool IsLastStation { get; }
        public bool NoiseRule { get; }
        public double NoticeDraw { get; }
        public IReadOnlyList<double> BrakeDraws { get; }
        public Special Special { get; }
    }
}
