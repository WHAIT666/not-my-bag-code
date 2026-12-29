using NotMyBag.Client;
using NotMyBag.Host;
using NotMyBag.Match;

namespace NotMyBag.Rules.Tests;

public class SpecialTests
{
    private const int Notice = 40000;

    private static Round Quiet(Special special, IReadOnlyList<ItemTrait> traits, IReadOnlyList<double> ties, double draw = 0.5, RulesConfig? config = null) =>
        new(new RoundSetup(new[] { 1, 2, 3, 4 }, traits.Select((t, i) => new ItemSetup(t + "-" + ties[i], ItemSize.Small, t, ties[i])).ToList(),
            Notice, 55000, 85000, false, true, draw, new[] { 0.1, 0.4, 0.7, 0.9 }, special), config ?? new RulesConfig());

    private static readonly ItemTrait[] Plain = { ItemTrait.Normal, ItemTrait.Normal, ItemTrait.Normal, ItemTrait.Normal };
    private static readonly double[] Ties = { 0.4, 0.3, 0.2, 0.1 };

    [Fact]
    public void The_suspicious_inspector_goes_where_it_is_quiet()
    {
        int Times(Special special, int bag)
        {
            var times = 0;
            for (var i = 0; i < 1000; i++)
            {
                var round = Quiet(special, Plain, Ties, i / 1000.0);
                // Everybody shouts in the room of bag 0.
                for (var player = 0; player < 4; player++) for (var n = 0; n < 2; n++) Assert.True(round.Noise(player, 1, 1000 + n * 15000));
                round.Advance(Notice);
                if (round.NoticeBag == bag) times++;
            }
            return times;
        }
        // Eight points in one room: 10 of 16 as usual, and 2 of 32 with this rule.
        Assert.InRange(Times(Special.None, 0), 620, 630);
        Assert.InRange(Times(Special.Suspicious, 0), 60, 65);
        Assert.InRange(Times(Special.Suspicious, 3), 310, 315);
    }

    [Fact]
    public void The_dog_finds_the_bag_and_never_says_whose_it_is()
    {
        for (var owner = 0; owner < 4; owner++)
            for (var hidden = 0; hidden < 4; hidden++)
            {
                var traits = (ItemTrait[])Plain.Clone();
                traits[owner] = ItemTrait.Smelly;
                var round = Quiet(Special.Dog, traits, Ties);
                Assert.True(round.Open(owner, owner, 1000));
                round.Advance(4000);
                Assert.True(round.Take(owner, owner, 4000));
                round.Close(owner, 4100);
                Assert.True(round.Open(owner, hidden, 5000));
                round.Advance(8000);
                Assert.True(round.Put(owner, 8000));
                round.Advance(Notice);
                Assert.Equal(hidden, round.NoticeBag);
            }
        // In a coat there is no bag to go to, and the draw is the usual one.
        var smelly = new[] { ItemTrait.Smelly, ItemTrait.Normal, ItemTrait.Normal, ItemTrait.Normal };
        var (with, without) = (Quiet(Special.Dog, smelly, Ties, 0.6), Quiet(Special.None, smelly, Ties, 0.6));
        foreach (var round in new[] { with, without })
        {
            round.Open(0, 0, 1000);
            round.Advance(4000);
            Assert.True(round.Take(0, 0, 4000));
            round.Advance(Notice);
        }
        Assert.Equal(without.NoticeBag, with.NoticeBag);
        // Two that smell, with their owners swapped: the kinds decide, and the same kind is found.
        var one = Quiet(Special.Dog, new[] { ItemTrait.Smelly, ItemTrait.Smelly, ItemTrait.Normal, ItemTrait.Normal }, new[] { 0.8, 0.2, 0.5, 0.6 });
        var two = Quiet(Special.Dog, new[] { ItemTrait.Smelly, ItemTrait.Smelly, ItemTrait.Normal, ItemTrait.Normal }, new[] { 0.2, 0.8, 0.5, 0.6 });
        one.Advance(Notice);
        two.Advance(Notice);
        Assert.Equal((1, 0), (one.NoticeBag, two.NoticeBag));
    }

    [Fact]
    public void Whole_matches_with_a_rule_at_every_station()
    {
        var seen = new Dictionary<Special, int>();
        for (var seed = 1; seed <= 30; seed++)
        {
            var table = new Table(new RulesConfig { SpecialsFromStation = 2 }, new Random(seed).NextDouble);
            for (var i = 0; i < 4; i++) table.Sit(i, 5f, 1f);
            table.StartMatch(0);
            var (station, before, dark) = (0, Special.None, 0);
            for (var ms = 0; table.View(0).Phase != Phase.Final; ms += 100)
            {
                table.Tick(ms);
                var view = table.View(0);
                if (view.Station != station)
                {
                    Assert.Equal(view.Station == 1, view.Special == Special.None);
                    if (view.Station > 1) Assert.NotEqual(before, view.Special);
                    (station, before, dark) = (view.Station, view.Special, 0);
                    seen[view.Special] = seen.GetValueOrDefault(view.Special) + 1;
                }
                if (view.IsDark) dark += 100;
                if (view.Phase == Phase.Braked && dark > 0)
                {
                    Assert.InRange(dark, view.Special == Special.Blackout ? 15900 : 7900, view.Special == Special.Blackout ? 16100 : 8100);
                    dark = 0;
                }
                if (view.Stage != Stage.Replay || view.Special != Special.Dog) continue;
                Assert.Contains(view.Truths, t => ItemKinds.All[t.Kind].Trait == ItemTrait.Smelly);
                Assert.Equal(view.Truths.Count, view.Truths.Select(t => t.Kind).Distinct().Count());
            }
        }
        Assert.Equal(4, seen.Count);
        Assert.All(seen.Values, n => Assert.True(n >= 20));
    }
}
