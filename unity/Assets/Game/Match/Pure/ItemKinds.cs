#nullable enable
using System.Collections.Generic;
using NotMyBag.Rules;

namespace NotMyBag.Match
{
    /// <summary>Fingertips, palms and cuffs: each dirty thing marks another part of the hand, so that all three can be seen at once.</summary>
    [System.Flags]
    public enum Stain : byte { None = 0, Ink = 1, Paint = 2, Coal = 4 }

    public sealed class ItemKind
    {
        public ItemKind(string id, ItemSize size, ItemTrait trait, Stain stain = Stain.None)
        {
            Id = id; Size = size; Trait = trait; Stain = stain;
        }

        public string Id { get; }
        /// <summary>The key of its name with the article, for Say.Of.</summary>
        public string Key => "geral.item_" + Id;
        /// <summary>The key of its name alone, for titles.</summary>
        public string Title => "geral.thing_" + Id;
        public ItemSize Size { get; }
        public ItemTrait Trait { get; }
        public Stain Stain { get; }
    }

    /// <summary>The first six are the ones of the prototype. A round never has two of a kind, so the index here names an item without saying whose it is.</summary>
    public static class ItemKinds
    {
        public static IReadOnlyList<ItemKind> All { get; } = new[]
        {
            new ItemKind("cheese", ItemSize.Small, ItemTrait.Smelly),
            new ItemKind("bottle", ItemSize.Small, ItemTrait.Normal),
            new ItemKind("inkwell", ItemSize.Small, ItemTrait.Dirty, Stain.Ink),
            new ItemKind("bucket", ItemSize.Large, ItemTrait.Dirty, Stain.Paint),
            new ItemKind("clock", ItemSize.Large, ItemTrait.Noisy),
            new ItemKind("chicken", ItemSize.Large, ItemTrait.Alive),
            new ItemKind("alarm", ItemSize.Small, ItemTrait.Noisy),
            new ItemKind("fish", ItemSize.Small, ItemTrait.Smelly),
            new ItemKind("frog", ItemSize.Small, ItemTrait.Alive),
            new ItemKind("coal", ItemSize.Large, ItemTrait.Dirty, Stain.Coal),
            new ItemKind("ham", ItemSize.Large, ItemTrait.Smelly),
            new ItemKind("bust", ItemSize.Large, ItemTrait.Normal)
        };

        /// <summary>None is neither large nor small.</summary>
        public static bool IsLarge(int kind) => kind >= 0 && All[kind].Size == ItemSize.Large;
        public static bool IsSmall(int kind) => kind >= 0 && All[kind].Size == ItemSize.Small;
    }
}
