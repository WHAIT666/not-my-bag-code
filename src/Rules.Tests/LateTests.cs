using NotMyBag.Host;
using NotMyBag.Match;

namespace NotMyBag.Rules.Tests;

/// <summary>Who comes and goes in the middle of a match, and what the screens then say about it.</summary>
public class LateTests
{
    private static void To(Table table, ref int now, Func<PlayerView, bool> moment, int seat = 0)
    {
        for (var steps = 0; !moment(table.View(seat)); steps++)
        {
            Assert.True(steps < 20000, "it never came");
            table.Tick(now += 100);
        }
    }

    [Theory, InlineData(1), InlineData(2), InlineData(3)]
    public void Whoever_takes_the_chair_of_a_stand_in_plays_and_pays_from_the_next_station_on(int seed)
    {
        var table = new Table(new RulesConfig { Stations = 3 }, new Random(seed).NextDouble);
        for (var i = 0; i < 2; i++) table.Sit(i, 5f, 2.8f, "p" + i);
        table.StartMatch(0);
        var now = 0;
        To(table, ref now, v => v.Phase == Phase.Journey);
        for (var i = 0; i < 100; i++) table.Tick(now += 100);
        table.Sit(2, 5f, 1f, "late");
        Assert.Equal(PlayerView.None, table.View(2).MyItem);
        To(table, ref now, v => v.Station == 2);
        Assert.Equal(0, table.View(2).Coins[2]);
        Assert.NotEqual(PlayerView.None, table.View(2).MyItem);
    }

    [Fact]
    public void A_stand_in_does_not_inherit_the_coins_of_whoever_left()
    {
        var found = 0;
        for (var seed = 1; seed <= 12; seed++)
        {
            var table = new Table(new RulesConfig { Stations = 3 }, new Random(seed).NextDouble);
            for (var i = 0; i < 2; i++) table.Sit(i, 5f, 2.8f, "p" + i);
            table.StartMatch(0);
            var now = 0;
            To(table, ref now, v => v.Station == 2);
            if (table.View(0).Coins[1] != 0) found++;
            table.Leave(1, now);
            To(table, ref now, v => v.Station == 3);
            var third = 0;
            To(table, ref now, v => v.Phase == Phase.Final);
            third = table.View(0).Coins[1];
            // In the second station the chair was still of whoever left, so only the last one is of the stand-in.
            Assert.Equal(third, table.View(0).Totals[1]);
        }
        Assert.True(found > 3, $"only {found} had coins to leave behind");
    }

    [Fact]
    public void What_somebody_who_leaves_was_carrying_ends_in_their_bag_in_the_replay_too()
    {
        var w = new World(4, new[] { 1, 0, 2, 5 }, 3, named: true);
        w.WaitFor(v => v.Phase == Phase.Journey);
        w.Open(0, 0);
        Assert.True(w.Do(0, Ask.Take, 1));
        w.Table.Leave(0, w.Now);
        for (var i = 0; w.Table.View(1).Stage != Stage.Replay; i++) { Assert.True(i < 3000); w.Wait(100); }
        var last = w.Table.View(1).Moves.Last(m => m.Kind == 1);
        Assert.Equal((0, 0, false), (last.Who, last.Bag, last.Out));
    }

    [Fact]
    public void The_replay_only_promises_another_station_when_there_is_one()
    {
        var w = new World(3, new[] { 1, 0, 2 }, 4, named: true);
        w.WaitFor(v => v.Stage == Stage.Discussion);
        w.Table.Leave(2, w.Now);
        w.WaitFor(v => v.Stage == Stage.Replay);
        Assert.Equal(w.Table.View(0).Station, w.Table.View(0).Stations);
        w.WaitFor(v => v.Stage != Stage.Replay);
        Assert.Equal(Phase.Final, w.Table.View(0).Phase);
    }

    [Fact]
    public void Whoever_was_away_is_told_the_same_coins_and_prizes_as_everybody()
    {
        var (prizes, away) = (0, 0);
        for (var seed = 1; seed <= 60; seed++)
        {
            var draw = new Random(seed);
            var table = new Table(new RulesConfig { Stations = 4 }, new Random(seed).NextDouble);
            for (var i = 0; i < 5; i++) table.Sit(i, 5f, 2.8f, "p" + i);
            table.StartMatch(0);
            var (now, sums, told, lies, wronged) = (0, new int[Table.MaxSeats], 0, new int[Table.MaxSeats], new int[Table.MaxSeats]);
            for (var step = 0; table.View(0).Phase != Phase.Final; step++, now += 500)
            {
                Assert.True(step < 4000);
                table.Tick(now);
                var view = table.View(0);
                if (view.Stage == Stage.Voting)
                    for (var i = 0; i < 5; i++) table.Do(i, Ask.Vote, draw.Next(5), 5f, 2.8f, now);
                if (view.Stage == Stage.Replay && told != view.Station)
                {
                    told = view.Station;
                    foreach (var v in view.Verdicts.Where(v => v.Convicted >= 0 && view.Truths.Single(t => t.Kind == v.Kind).Owner != v.Convicted))
                        (lies[view.Truths.Single(t => t.Kind == v.Kind).Owner], wronged[v.Convicted]) = (lies[view.Truths.Single(t => t.Kind == v.Kind).Owner] + 1, wronged[v.Convicted] + 1);
                }
                if (view.Phase == Phase.Boarding && view.Totals.Count > 0 && sums[5] != view.Station)
                {
                    sums[5] = view.Station;
                    for (var i = 0; i < 5; i++) sums[i] += view.Coins[i];
                    Assert.Equal(sums.Take(5), view.Totals.Take(5));
                    Assert.Equal((PlayerView.None, PlayerView.None), (view.BestLiar, view.Victim));
                    Assert.Equal(view.Totals, table.View(4).Totals);
                }
                // The same chair again: gone for the whole trial of the second station.
                if (view.Station == 2 && view.Stage == Stage.Replay && away != seed) { away = seed; table.Leave(4, now); table.Sit(4, 5f, 2.8f, "p4"); }
            }
            var (host, back) = (table.View(0), PlayerView.FromBytes(table.View(4).ToBytes()));
            for (var i = 0; i < 5; i++) sums[i] += host.Coins[i];
            Assert.Equal(sums.Take(5), back.Totals.Take(5));
            int Most(int[] of) => of.Max() == 0 ? PlayerView.None : Array.IndexOf(of, of.Max());
            Assert.Equal((Most(lies), Most(wronged)), (back.BestLiar, back.Victim));
            if (back.BestLiar >= 0) prizes++;
        }
        Assert.True(prizes > 20, $"only {prizes} matches had a prize to give");
    }

    [Theory, InlineData(1), InlineData(2)]
    public void Two_people_and_stand_ins_go_on_after_a_friend_comes_and_goes(int people)
    {
        var table = new Table(new RulesConfig { Stations = 3 }, new Random(4).NextDouble);
        for (var i = 0; i < people; i++) table.Sit(i, 5f, 2.8f, "p" + i);
        table.StartMatch(0);
        var now = 0;
        To(table, ref now, v => v.Phase == Phase.Journey);
        // In the chairs of the stand-ins, until three people are seated.
        for (var i = people; i < 3; i++) table.Sit(i, 5f, 1f, "friend" + i);
        table.Tick(now += 1000);
        for (var i = people; i < 3; i++) table.Leave(i, now);
        To(table, ref now, v => v.Station == 2 || v.Phase == Phase.Final);
        Assert.Equal(2, table.View(0).Station);
        To(table, ref now, v => v.Phase == Phase.Final);
        Assert.Equal(3, table.View(0).Station);
    }

    [Fact]
    public void A_new_match_forgets_coins_and_prizes()
    {
        var table = new Table(new RulesConfig { Stations = 1 }, new Random(3).NextDouble);
        for (var i = 0; i < 4; i++) table.Sit(i, 5f, 2.8f, "p" + i);
        var now = 0;
        for (var match = 0; match < 2; match++)
        {
            table.StartMatch(now);
            Assert.Empty(table.View(0).Totals);
            for (; table.View(0).Phase != Phase.Final; now += 500) table.Tick(now);
            // Nobody votes in either match, so what is left from the first would show.
            Assert.Equal(table.View(0).Coins, table.View(0).Totals);
            Assert.Equal((PlayerView.None, PlayerView.None), (table.View(0).BestLiar, table.View(0).Victim));
        }
    }
}
