using System.Reflection;
using NotMyBag.Client;
using NotMyBag.Host;
using NotMyBag.Match;

namespace NotMyBag.Rules.Tests;

/// <summary>What a slow connection, or a host that stands still, must not change.</summary>
public class LinkTests
{
    private const int Ana = 0, Rui = 1, Bia = 2;

    private static World Playing(int people = 4, int fastest = 0) { var game = new World(people, Enumerable.Range(0, people).ToArray(), 5, fastest: fastest, named: true); game.Wait(10000); Assert.Equal(Phase.Journey, game.Table.Phase); return game; }

    [Fact]
    public void A_place_that_was_overtaken_is_not_news()
    {
        var poses = new PoseBuffer();
        Assert.True(poses.Add(new PoseAt { Ms = 100, X = 1f }, 0.1));
        Assert.True(poses.Add(new PoseAt { Ms = 200, X = 2f }, 0.2));
        Assert.False(poses.Add(new PoseAt { Ms = 150, X = 1.5f }, 0.25));
    }

    [Fact]
    public void Whoever_walked_while_the_host_stood_still_is_where_they_say()
    {
        // Five seconds of running, of which the clock of the match counts a quarter.
        for (var stood = 0; stood <= 4750; stood += 4750)
        {
            var game = Playing(fastest: 7400);
            // From where everybody waits, to the bag that is farthest away.
            var far = Enumerable.Range(0, 4).OrderByDescending(b => MathF.Abs(game.BagPlace(b).X - 5f)).First();
            var (x, z) = game.BagPlace(far);
            Assert.True(MathF.Abs(x - 5f) > 8f);
            game.Now += 250;
            game.Table.StoodMs = stood;
            game.Go(Ana, x, z - 0.7f);
            Assert.Equal(stood > 0, game.Do(Ana, Ask.OpenBag, far));
            // Only that once: from the next frame on, nobody jumps.
            game.Table.StoodMs = 0;
            game.Go(Ana, 5f, 1f);
            Assert.False(game.Do(Ana, Ask.Door, 0) && stood > 0);
        }
    }

    [Fact]
    public void Two_people_who_want_a_door_open_do_not_close_it()
    {
        var game = Playing();
        var door = TrainPlan.Doorways[0];
        const int open = 1 << Limits.DoorWantedBit, close = 2 << Limits.DoorWantedBit;
        foreach (var who in new[] { Ana, Rui }) game.Go(who, door.X, door.Z);
        Assert.True(game.Do(Ana, Ask.Door, 0 | close));
        Assert.Equal(1, game.Table.View(Ana).ClosedDoors & 1);
        Assert.True(game.Do(Ana, Ask.Door, 0 | open));
        Assert.True(game.Do(Rui, Ask.Door, 0 | open));
        Assert.Equal(0, game.Table.View(Ana).ClosedDoors & 1);
        // Without a wish it is the other way round, as before.
        Assert.True(game.Do(Rui, Ask.Door, 0));
        Assert.Equal(1, game.Table.View(Ana).ClosedDoors & 1);
        foreach (var bad in new[] { -1, -300, 200, 200 | open, 3 << 20 }) { game.Do(Rui, Ask.Door, bad); Assert.Equal(1, game.Table.View(Ana).ClosedDoors); }
    }

    [Fact]
    public void A_stranger_does_not_see_the_vote_of_whoever_sat_there()
    {
        var game = Playing();
        game.WaitFor(v => v.Stage == Stage.Voting);
        Assert.True(game.Do(Rui, Ask.Vote, Bia));
        Assert.Equal(Bia, game.Table.View(Rui).MyVote);
        game.Table.Leave(Rui, game.Now);
        game.Table.Sit(Rui, 5f, 1f, "steam-somebody else");
        Assert.Equal(Stage.Voting, game.Table.View(Rui).Stage);
        Assert.Equal(PlayerView.None, game.Table.View(Rui).MyVote);
    }

    [Fact]
    public void The_seconds_left_are_those_of_the_host()
    {
        var game = new World(4, new[] { 0, 1, 2, 3 }, 5);
        Assert.Equal(10, game.Table.View(Ana).Left);
        game.Wait(9001);
        Assert.Equal(1, game.Table.View(Ana).Left);
        void Until(Func<PlayerView, bool> moment) { while (!moment(game.Table.View(Ana))) game.Wait(1); }
        Until(v => v.NoticeBag >= 0);
        Assert.Equal(15, game.Table.View(Ana).Left);
        Until(v => v.IsSealed);
        // Nobody is told when the train brakes.
        for (; game.Table.Phase == Phase.Journey; game.Wait(50)) Assert.Equal(0, game.Table.View(Ana).Left);
        Until(v => v.Stage == Stage.Voting);
        for (var second = 5; second > 0; second--)
        {
            Assert.Equal(second, game.Table.View(Ana).Left);
            Assert.Equal(second, PlayerView.FromBytes(game.Table.View(Ana).ToBytes()).Left);
            Assert.True(game.Do(Ana, Ask.Vote, Rui));
            game.Wait(1000);
        }
        Assert.NotEqual(Stage.Voting, game.Table.View(Ana).Stage);
    }

    [Fact]
    public void Only_a_stand_in_can_be_told_how_to_vote()
    {
        var game = new World(1, new[] { 0 }, 4);
        for (var i = 0; game.Table.View(Ana).Stage != Stage.Voting; i++) { Assert.True(i < 6000); game.Wait(100); }
        Assert.False(game.Table.VoteAs(Ana, Rui, game.Now));
        Assert.True(game.Table.VoteAs(Bia, Rui, game.Now));
        Assert.Equal(PlayerView.None, game.Table.View(Ana).MyVote);
    }

    [Fact]
    public void Only_whoever_stayed_can_win()
    {
        var game = new World(3, new[] { 0, 1, 2 }, 4, named: true);
        game.WaitFor(v => v.Stage == Stage.Replay);
        game.Table.Leave(Rui, game.Now);
        game.WaitFor(v => v.Phase == Phase.Final);
        Assert.Equal(1 << Rui, game.Table.View(Ana).Away);
        // Closing the game on the last screen takes nothing away.
        game.Table.Leave(Bia, game.Now);
        Assert.Equal(1 << Rui, game.Table.View(Ana).Away);
        Assert.NotEqual(PlayerView.NotShown, game.Table.View(Ana).Totals[Bia]);
        // Stand-ins stay to the end, and may win.
        var alone = new World(1, new[] { 0 }, 4, new RulesConfig { Stations = 1 });
        alone.WaitFor(v => v.Phase == Phase.Final);
        Assert.Equal(0, alone.Table.View(Ana).Away);
    }

    [Fact]
    public void Everybody_may_change_chairs_before_the_end()
    {
        var game = new World(3, new[] { 0, 1, 2 }, 5, new RulesConfig { Stations = 1 }, named: true);
        game.WaitFor(v => v.Stage == Stage.Replay);
        for (var i = 0; i < 3; i++) game.Table.Leave(i, game.Now);
        for (var i = 0; i < 3; i++) game.Table.Sit(3 + i, 5f, 1f, "steam-" + i);
        for (var i = 0; game.Table.Phase != Phase.Final; i++) { Assert.True(i < 1000); game.Now += 100; game.Table.Tick(game.Now); }
        // Everybody once, also with no coins, and nobody in the chair they left.
        var picture = game.Table.View(3).Totals;
        Assert.Equal(new[] { true, true, true, false, false, false }, picture.Select(t => t == PlayerView.NotShown));
    }

    [Fact]
    public void Whoever_comes_back_to_another_chair_is_in_the_final_picture()
    {
        var shown = 0;
        for (var seed = 1; seed < 30; seed++)
        {
            var table = new Table(new RulesConfig { Stations = 2 }, new Random(seed).NextDouble);
            for (var i = 0; i < 4; i++) table.Sit(i, 5f, 1f, "steam-" + i);
            table.StartMatch(0);
            var ms = 0;
            void WaitFor(Func<PlayerView, bool> moment) { while (!moment(table.View(0))) { ms += 200; table.Tick(ms); } }
            WaitFor(v => v.Station == 2 && v.Phase == Phase.Journey);
            table.Leave(1, ms);
            table.Sit(1, 5f, 1f, "a stranger");
            table.Sit(4, 5f, 1f, "steam-1");
            WaitFor(v => v.Phase == Phase.Final);
            var chair = ((Array)typeof(Table).GetField("_seats", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(table)!).GetValue(4)!;
            var purse = chair.GetType().GetField("Purse")!.GetValue(chair)!;
            var mine = (int)purse.GetType().GetField("Coins")!.GetValue(purse)!;
            var totals = table.View(0).Totals;
            if (mine == 0) continue;
            shown++;
            Assert.True(totals.Count == 5 && totals[4] == mine, $"seed {seed}: {mine} coins, and the picture has {string.Join(" ", totals)}");
        }
        Assert.True(shown > 0);
    }
}
