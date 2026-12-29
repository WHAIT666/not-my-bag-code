using NotMyBag.Client;
using NotMyBag.Host;
using NotMyBag.Match;

namespace NotMyBag.Rules.Tests;

/// <summary>Errors that a review found on 26 December 2026 (docs/pesquisa/21), and that must not come back.</summary>
public partial class TableTests
{
    [Fact]
    public void The_brake_does_not_tell_who_was_at_a_bag_behind_closed_doors()
    {
        byte[] AfterTheBrake(bool meddles)
        {
            var game = new Game(new[] { Cheese, Bottle, Bucket, Clock }, 4, true);
            game.Wait(10000);
            var room = game.Table.View(Ana).Bags[Ana].Room;
            for (var d = 0; d < TrainPlan.Doorways.Count; d++)
            {
                var door = TrainPlan.Doorways[d];
                if (door.A != room && door.B != room) continue;
                game.Go(Rui, door.X, door.Z);
                Assert.True(game.Do(Rui, Ask.Door, d));
            }
            game.Go(Bia, TrainPlan.Rooms[room].CentreX < 11 ? 22.5f : 0.5f, 0.7f);
            game.GoToBag(Rui, Ana);
            game.WaitFor(v => v.IsDark);
            game.WaitFor(v => !v.IsDark);
            if (meddles) Assert.True(game.Do(Rui, Ask.OpenBag, Ana));
            game.WaitFor(v => v.Phase == Phase.Braked);
            // Everybody is taken to the restaurant, where they all see each other.
            var trial = TrainPlan.Rooms[TrainPlan.Restaurant];
            for (var i = 0; i < 4; i++) game.Go(i, trial.CentreX, trial.CentreZ);
            game.Wait(50);
            return game.Table.View(Bia).ToBytes();
        }
        Assert.Equal(AfterTheBrake(false), AfterTheBrake(true));
    }

    [Fact]
    public void Nobody_hides_the_truth_by_fidgeting()
    {
        var game = new Game(new[] { Cheese, Bottle, Bucket, Clock }, 4, true);
        game.Wait(10000);
        game.Move(Ana, Bottle, Rui, Ana);
        game.Open(Ana, Ana);
        for (var i = 0; i < 40; i++)
        {
            Assert.True(game.Do(Ana, Ask.Take, Bottle));
            Assert.True(game.Do(Ana, Ask.Put));
        }
        game.Move(Rui, Bottle, Ana, Bia);
        game.WaitFor(v => v.Stage == Stage.Replay);
        // She stole it, fidgeted, which counts once, and he took it to the third bag.
        Assert.Equal(new[] { (Ana, Rui, true), (Ana, Ana, false), (Ana, Ana, true), (Ana, Ana, false), (Rui, Ana, true), (Rui, Bia, false) },
            game.Table.View(Bia).Moves.Select(m => (m.Who, m.Bag, m.Out)));
    }

    [Fact]
    public void A_door_is_only_reached_from_the_two_rooms_that_it_joins()
    {
        var table = Game.Dealt(1, 1, 4);
        for (var x = 0.3f; x < TrainPlan.Length; x += 0.1f)
            for (var z = 0.3f; z < TrainPlan.Width; z += 0.1f)
            {
                table.MoveTo(Ana, x, z, 0);
                for (var d = 0; d < TrainPlan.Doorways.Count; d++)
                {
                    var door = TrainPlan.Doorways[d];
                    if (table.Do(Ana, Ask.Door, d, x, z, 0)) Assert.Contains(TrainPlan.RoomAt(x, z), new[] { door.A, door.B });
                }
            }
    }

    [Fact]
    public void Whoever_takes_a_seat_is_not_told_the_secret_of_who_left_it()
    {
        var game = new Game(new[] { Cheese, Bottle, Bucket, Clock }, 4, true);
        game.Wait(20000);
        game.Table.Sit(Rui, 5, 2.8f);
        Assert.Equal(PlayerView.None, game.Table.View(Rui).MyItem);
        Assert.Equal(Cheese, game.Table.View(Ana).MyItem);
    }

    [Fact]
    public void Leaving_as_a_station_ends_does_not_start_another_with_two_people()
    {
        var game = new Game(new[] { Cheese, Bottle, Bucket }, 3, true);
        game.WaitFor(v => v.Stage == Stage.Replay);
        game.Table.Leave(Bia, game.Now + 15000);
        game.Wait(15033);
        Assert.Equal(Phase.Final, game.Table.View(Ana).Phase);
    }

    [Fact]
    public void Every_door_of_a_longer_train_fits_in_a_view() =>
        Assert.Equal(1 << 28, PlayerView.FromBytes(new PlayerView { ClosedDoors = 1 << 28 }.ToBytes()).ClosedDoors);
}
