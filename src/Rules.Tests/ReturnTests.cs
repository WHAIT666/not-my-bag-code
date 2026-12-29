using NotMyBag.Client;
using NotMyBag.Host;
using NotMyBag.Match;

namespace NotMyBag.Rules.Tests;

public class ReturnTests
{
    private static Table New(int people, int seed, RulesConfig? config = null)
    {
        var table = new Table(config ?? new RulesConfig(), new Random(seed).NextDouble);
        for (var i = 0; i < people; i++) table.Sit(i, 5f, 1f, "steam-" + i);
        table.StartMatch(0);
        return table;
    }

    [Fact]
    public void Whoever_comes_back_finds_their_coins_and_plays_the_next_station()
    {
        for (var seed = 1; seed < 40; seed++)
        {
            var table = New(5, seed);
            var ms = 0;
            void WaitFor(Func<PlayerView, bool> moment) { while (!moment(table.View(0))) { ms += 200; table.Tick(ms); Assert.True(ms < 2000000); } }
            WaitFor(v => v.Station == 2 && v.Phase == Phase.Journey);
            table.Leave(3, ms);
            WaitFor(v => v.Stage == Stage.Discussion || v.Station == 3);
            table.Sit(3, 5f, 1f, "steam-3");
            Assert.Equal(PlayerView.None, table.View(3).MyItem);
            WaitFor(v => v.Station == 3);
            Assert.NotEqual(PlayerView.None, table.View(3).MyItem);
            WaitFor(v => v.Phase == Phase.Final);
            var total = table.View(0).Totals;
            // The same match, with somebody else in that chair, gives the others the same and the newcomer nothing from before.
            var other = New(5, seed);
            ms = 0;
            void OtherWait(Func<PlayerView, bool> moment) { while (!moment(other.View(0))) { ms += 200; other.Tick(ms); } }
            OtherWait(v => v.Station == 2 && v.Phase == Phase.Boarding);
            var sum = other.View(0).Coins[3];
            OtherWait(v => v.Station == 2 && v.Phase == Phase.Journey);
            other.Leave(3, ms);
            OtherWait(v => v.Stage == Stage.Discussion || v.Station == 3);
            other.Sit(3, 5f, 1f, "steam-9");
            OtherWait(v => v.Phase == Phase.Final);
            Assert.Equal(total.Where((_, i) => i != 3), other.View(0).Totals.Where((_, i) => i != 3));
            Assert.Equal(total[3] - sum, other.View(0).Totals[3]);
        }
    }

    [Fact]
    public void The_host_does_not_follow_somebody_who_jumps()
    {
        var table = New(4, 3);
        var ms = 10100;
        for (var t = 0; t <= ms; t += 33) { table.MoveTo(0, 5f, 1f, t); table.Tick(t); }
        Assert.Equal(Phase.Journey, table.View(0).Phase);
        // To the other end of the train, at once.
        var door = TrainPlan.Doorways[15];
        table.MoveTo(0, door.X, door.Z - 0.3f, ms);
        Assert.False(table.Do(0, Ask.Door, 15, door.X, door.Z - 0.3f, ms));
        Assert.False(table.Do(0, Ask.Door, 15, float.NaN, float.NaN, ms));
        table.MoveTo(0, float.NaN, float.NaN, ms);
        // A runner who was not heard for a third of a second is believed.
        var honest = New(4, 3);
        for (var t = 0; t <= ms; t += 33) { honest.MoveTo(0, 5f, 1f, t); honest.Tick(t); }
        for (var i = 1; i <= 30; i++)
        {
            var t = ms + i * 33;
            if (i % 12 < 10) continue;
            honest.MoveTo(0, 5f + 5.5f * i * 0.033f, 1f, t);
        }
        var near = TrainPlan.Doorways[5];
        honest.MoveTo(0, near.X - 0.5f, 1f, ms + 1000);
        Assert.True(honest.Do(0, Ask.Door, 5, near.X - 0.5f, 1f, ms + 1000));
    }

    [Fact]
    public void Guesses_come_before_the_discussion_stay_secret_and_change_nothing()
    {
        for (var seed = 1; seed <= 10; seed++)
        {
            var (with, without) = (New(4, seed, new RulesConfig { GuessMs = 5000 }), New(4, seed));
            var guessed = 0;
            int a = 0, b = 0;
            for (; with.View(0).Phase != Phase.Final; a += 250)
            {
                with.Tick(a);
                var view = with.View(1);
                if (view.Stage == Stage.Guessing)
                {
                    guessed++;
                    Assert.True(with.Do(0, Ask.Vote, 2, 5f, 1f, a));
                    Assert.Equal(2, with.View(0).MyVote);
                    Assert.Equal(PlayerView.None, with.View(1).MyVote);
                }
                if (view.Stage == Stage.Discussion) Assert.False(with.Do(0, Ask.Vote, 2, 5f, 1f, a));
                if (view.Stage != Stage.Replay && view.Stage != Stage.Over) Assert.Empty(view.Votes);
            }
            for (; without.View(0).Phase != Phase.Final; b += 250) without.Tick(b);
            Assert.True(guessed > 0);
            Assert.Equal(without.View(0).Totals, with.View(0).Totals);
        }
    }
}
