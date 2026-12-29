using NotMyBag.Match;

namespace NotMyBag.Rules.Tests;

public class ItemKindsTests
{
    [Fact]
    public void Twelve_items_as_in_the_design_document()
    {
        Assert.Equal(12, ItemKinds.All.Count);
        Assert.Equal(new RulesConfig().ItemKinds, ItemKinds.All.Count);
        Assert.Equal(12, ItemKinds.All.Select(k => k.Id).Distinct().Count());
        Assert.Equal(6, ItemKinds.All.Count(k => k.Size == ItemSize.Large));
        Assert.Equal((3, 2, 3, 2, 2), (Of(ItemTrait.Dirty), Of(ItemTrait.Noisy), Of(ItemTrait.Smelly), Of(ItemTrait.Alive), Of(ItemTrait.Normal)));
        Assert.All(ItemKinds.All, k => Assert.Equal(k.Trait == ItemTrait.Dirty, k.Stain != Stain.None));
        Assert.Equal(3, ItemKinds.All.Select(k => k.Stain).Where(s => s != Stain.None).Distinct().Count());
        static int Of(ItemTrait trait) => ItemKinds.All.Count(k => k.Trait == trait);
    }
}
