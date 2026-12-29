using NotMyBag.Client;
using NotMyBag.Host;
using NotMyBag.Match;

namespace NotMyBag.Rules.Tests;

public partial class TableTests
{
    /// <summary>For the test evenings: one more person looks, and nothing in the match may change because of it.</summary>
    [Fact]
    public void Somebody_who_watches_changes_nothing_and_has_no_secret()
    {
        for (var people = 2; people <= 6; people++)
        {
            Table New(bool watched)
            {
                var random = new Random(people);
                var table = new Table(new RulesConfig(), random.NextDouble);
                if (watched) table.Sit(Limits.WatcherSeat, 5f, 1f);
                for (var i = 0; i < people; i++) table.Sit(i, 5f, 2.8f);
                table.StartMatch(0);
                return table;
            }
            var (with, without) = (New(true), New(false));
            for (var ms = 0; with.View(0).Phase != Phase.Final; ms += 500)
            {
                with.Tick(ms);
                without.Tick(ms);
                for (var i = 0; i < people; i++) Assert.Equal(without.View(i).ToBytes(), with.View(i).ToBytes());
                var view = with.View(Limits.WatcherSeat);
                Assert.Equal((PlayerView.None, PlayerView.None, PlayerView.None, 0), (view.MyItem, view.Carried, view.MyVote, view.MyTips));
                Assert.Equal(with.View(0).Phase, view.Phase);
                if (view.Stage < Stage.Replay) Assert.Empty(view.Truths);
                Assert.False(with.Do(Limits.WatcherSeat, Ask.Door, 0, 5f, 1f, ms));
                Assert.False(with.Do(Limits.WatcherSeat, Ask.Vote, 0, 5f, 1f, ms));
                Assert.False(with.Do(Limits.WatcherSeat, Ask.Say, Saying.Pack(Phrase.NotMine), 5f, 1f, ms));
            }
            Assert.False(with.Hears(0, Limits.WatcherSeat));
            Assert.True(with.Hears(Limits.WatcherSeat, 0));
        }
    }
}
