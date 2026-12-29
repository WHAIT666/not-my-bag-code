using NotMyBag.Client;
using NotMyBag.Match;
using NotMyBag.Host;

namespace NotMyBag.Rules.Tests;

/// <summary>What mistakes planted on 28 December 2026 showed that no other test was checking: who comes, who goes, and the coins and stages that go with them.</summary>
public class PeopleTests
{
    private const int Ana = 0, Rui = 1, Bia = 2, Cheese = 0, Bottle = 1, Inkwell = 2, Bucket = 3, Clock = 4;

    // The totals are only told while boarding and at the end.
    private static int Coins(World world, int seat) => world.Secret<Array>("_seats").GetValue(seat) is { } chair && chair.GetType().GetField("Purse")!.GetValue(chair) is { } purse ? (int)purse.GetType().GetField("Coins")!.GetValue(purse)! : 0;

    [Fact]
    public void Only_whoever_practises_goes_on_to_the_next_stage_at_once()
    {
        foreach (var people in new[] { 1, 2, 3 })
        {
            var table = new Table(new RulesConfig(), new Random(people).NextDouble);
            for (var i = 0; i < people; i++) table.Sit(i, 5f, 2.8f);
            table.StartMatch(0);
            table.Skip(1000);
            Assert.Equal(Phase.Boarding, table.View(0).Phase);
            var now = 1000;
            while (table.View(0).Phase != Phase.Braked) table.Tick(now += 100);
            var stages = new List<Stage> { table.View(0).Stage };
            for (var i = 0; i < 20 && table.View(0).Station == 1; i++)
            {
                table.Skip(++now);
                if (table.View(0).Station == 1) stages.Add(table.View(0).Stage);
            }
            var trials = (stages.Count - 2) / 2;
            if (people < 3) Assert.Equal(Enumerable.Repeat(new[] { Stage.Discussion, Stage.Voting }, trials).SelectMany(s => s).Prepend(Stage.Opening).Append(Stage.Replay), stages);
            else Assert.All(stages, s => Assert.Equal(Stage.Opening, s));
        }
    }

    /// <summary>They walk about and open doors, and nothing else.</summary>
    [Fact]
    public void Whoever_arrives_in_the_middle_only_opens_doors_until_the_next_station()
    {
        var world = new World(4, new[] { Cheese, Bucket }, 3, named: true);
        world.WaitFor(v => v.Phase == Phase.Journey);
        world.Table.Sit(4, 5f, 2.8f, "late");
        world.GoToBag(4, Ana);
        foreach (var ask in Enum.GetValues<Ask>().Except(new[] { Ask.Door })) Assert.False(world.Do(4, ask, Ana), ask.ToString());
        Assert.False(world.Do(Rui, Ask.OpenBag, 4));
        world.WaitFor(v => v.Stage == Stage.Voting);
        foreach (var ask in Enum.GetValues<Ask>()) Assert.False(world.Do(4, ask, Ana), ask.ToString());
        Assert.False(world.Do(Ana, Ask.Vote, 4));
        world.WaitFor(v => v.Station == 2);
        Assert.NotEqual(PlayerView.None, world.Table.View(4).MyItem);
        Assert.Equal(0, world.Table.View(Ana).Coins[4]);
    }

    /// <summary>Phrases still work, as voices do.</summary>
    [Fact]
    public void Nothing_moves_once_the_match_is_over()
    {
        var world = new World(4, new[] { Cheese }, 3, new RulesConfig { Stations = 1 });
        world.WaitFor(v => v.Phase == Phase.Final);
        world.Go(Ana, TrainPlan.Doorways[0].X, 1.8f);
        foreach (var ask in Enum.GetValues<Ask>().Except(new[] { Ask.Say })) Assert.False(world.Do(Ana, ask, 0), ask.ToString());
    }

    [Fact]
    public void People_come_and_go_in_the_room_after_a_match()
    {
        var world = new World(4, new[] { Cheese }, 3, named: true);
        world.Wait(10000);
        world.Table.Clear();
        world.Table.Leave(Rui, world.Now);
        world.Table.Sit(Rui, 5f, 1f, "somebody else");
        world.Table.Leave(Bia, world.Now);
        world.Table.StartMatch(world.Now);
        Assert.Equal(new[] { true, true, false, true }, world.Table.View(Ana).Bags.Select(b => b.Room >= 0));
    }

    /// <summary>Section 10 of docs/MECANICAS.md, for somebody who is not in the first chair and carries what is not theirs.</summary>
    [Fact]
    public void What_somebody_who_leaves_was_carrying_goes_to_their_own_bag()
    {
        var world = new World(4, new[] { Cheese, Bottle, Bucket, Clock }, 3, named: true);
        world.Wait(10000);
        world.Open(Bia, Rui);
        Assert.True(world.Do(Bia, Ask.Take, Bottle));
        world.Table.Leave(Bia, world.Now);
        world.Open(Ana, Bia);
        Assert.Equal(new[] { Bottle, Bucket }, world.Table.View(Ana).Contents);
        world.WaitFor(v => v.Stage == Stage.Replay);
        var last = world.Table.View(Ana).Moves.Last(m => m.Kind == Bottle);
        Assert.Equal((Bia, Bia, PlayerView.None, false), (last.Who, last.Bag, last.To, last.Out));
    }

    /// <summary>Rule 18: a fine waits for whoever is away while the station is paid, and is there when they come back in any chair.</summary>
    [Theory]
    [InlineData(Ana)]
    [InlineData(4)]
    public void Somebody_away_while_the_station_is_paid_comes_back_to_their_fine(int chair)
    {
        var world = new World(4, new[] { Bucket, Cheese, Bottle, Inkwell }, 3, named: true);
        world.Wait(10000);
        world.Open(Ana, Ana);
        Assert.True(world.Do(Ana, Ask.Take, Bucket));
        world.WaitFor(v => v.Stage == Stage.Voting);
        Assert.Equal(Ana, world.Table.View(Bia).Accused);
        foreach (var who in new[] { Rui, Bia, 3 }) Assert.True(world.Do(who, Ask.Vote, Ana));
        world.Table.Leave(Ana, world.Now);
        world.WaitFor(v => v.Station == 2 && v.Phase == Phase.Journey);
        world.Table.Sit(chair, 5f, 1f, "steam-0");
        world.WaitFor(v => v.Station == 3);
        Assert.Equal(-3, Coins(world, chair));
    }

    [Fact]
    public void A_new_match_forgets_the_coins_of_whoever_left_the_last_one()
    {
        var world = new World(4, new[] { Bucket, Cheese, Bottle, Inkwell }, 3, new RulesConfig { Stations = 1 }, named: true);
        world.Wait(10000);
        world.Open(Ana, Ana);
        Assert.True(world.Do(Ana, Ask.Take, Bucket));
        world.WaitFor(v => v.Stage == Stage.Voting);
        foreach (var who in new[] { Rui, Bia, 3 }) Assert.True(world.Do(who, Ask.Vote, Ana));
        world.Table.Leave(Ana, world.Now);
        world.WaitFor(v => v.Phase == Phase.Final);
        Assert.Equal(-6, world.Table.View(Bia).Totals[Ana]);        // the last station counts twice
        world.Table.StartMatch(world.Now);
        world.Table.Sit(Ana, 5f, 1f, "steam-0");
        world.WaitFor(v => v.Phase == Phase.Final);
        Assert.Equal(0, Coins(world, Ana));
    }

    /// <summary>Coins only show while boarding and at the end, for they name the owners. Their own come at the same moments, and add up.</summary>
    [Fact]
    public void Coins_come_only_while_boarding_and_at_the_end()
    {
        var world = new World(4, new[] { Cheese }, 3, new RulesConfig { Stations = 2 }, watcher: true);
        var shown = 0;
        for (var over = 0; over < 5; world.Wait(500))
        {
            var phase = world.Table.View(Ana).Phase;
            if (phase == Phase.Final) over++;
            for (var viewer = 0; viewer <= Limits.WatcherSeat; viewer += viewer == 3 ? 3 : 1)
            {
                var view = world.Table.View(viewer);
                var isTime = phase == Phase.Final || (phase == Phase.Boarding && view.Station > 1);
                Assert.Equal((isTime ? 4 : 0, isTime ? 4 : 0, isTime && viewer < 4), (view.Coins.Count, view.Totals.Count, view.MyCoins.Count > 0));
                if (!isTime || viewer > 3) continue;
                Assert.Equal(view.Coins[viewer], view.MyCoins.Sum());
                shown++;
            }
        }
        Assert.True(shown > 40);
    }

    /// <summary>The next one in the chair owes nothing, and nothing is shown as theirs.</summary>
    [Fact]
    public void The_fine_of_whoever_left_is_not_shown_on_the_stand_in_who_takes_the_chair()
    {
        for (var seed = 1; ; seed++)
        {
            Assert.True(seed < 60, "nobody was ever convicted");
            var world = new World(2, new[] { Cheese, Bucket }, seed, named: true);
            world.Wait(10000);
            world.Open(Rui, Rui);
            if (!world.Do(Rui, Ask.Take, Bucket)) continue;
            world.WaitFor(v => v.Stage == Stage.Voting);
            Assert.True(world.Do(Ana, Ask.Vote, Rui));
            world.Table.Leave(Rui, world.Now);
            world.WaitFor(v => v.Verdicts.Count > 0);
            if (world.Table.View(Ana).Verdicts[0].Convicted != Rui) continue;
            world.WaitFor(v => v.Station == 2);
            Assert.Equal(0, world.Table.View(Ana).Coins[Rui]);
            world.Table.Sit(3, 5f, 1f, "steam-1");
            Assert.Equal(-3, Coins(world, 3));
            return;
        }
    }

    /// <summary>Somebody who was away for a whole station is not shown again what the one before gave them.</summary>
    [Fact]
    public void Whoever_misses_a_station_is_told_of_no_coins_for_it()
    {
        var world = new World(4, new[] { Cheese, Bottle, Bucket, Clock }, 3, named: true);
        world.WaitFor(v => v.Stage == Stage.Replay);
        world.Table.Leave(Bia, world.Now);
        world.WaitFor(v => v.Station == 2);
        var before = world.Table.View(Ana).Coins[Bia];
        Assert.NotEqual(0, before);
        world.WaitFor(v => v.Phase == Phase.Journey);
        world.Table.Sit(Bia, 5f, 1f, "steam-2");
        world.WaitFor(v => v.Station == 3);
        Assert.Equal((0, 0), (world.Table.View(Bia).Coins[Bia], world.Table.View(Bia).MyCoins.Count));
        Assert.Equal(before, Coins(world, Bia));
    }
}
