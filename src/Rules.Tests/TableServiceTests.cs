using NotMyBag.Client;
using NotMyBag.Host;
using NotMyBag.Match;

namespace NotMyBag.Rules.Tests;

public partial class TableTests
{
    private static void GoToCounter(Game game, int who) => game.Go(who, TrainPlan.Counter.X, TrainPlan.Counter.Z + 0.3f);

    private static void GoToServe(Game game, int who, PlayerView.Ring ring)
    {
        var (x, z) = TrainPlan.ServicePlace(ring.Room, ring.Kind);
        game.Go(who, x, z + 0.3f);
    }

    private static PlayerView.Ring NextRing(Game game, BellKind kind)
    {
        game.WaitFor(v => v.Rings.Any(r => r.Kind == kind && r.Now == BellNow.Ringing && r.Left >= 13));
        return game.Table.View(Ana).Rings.First(r => r.Kind == kind && r.Now == BellNow.Ringing);
    }

    [Fact]
    public void Serving_soup_pays_and_leaves_a_napkin_that_only_those_in_sight_see()
    {
        var game = new Game(new[] { Cheese, Bottle }, 4, true);
        Assert.Empty(game.Table.View(Ana).Rings);
        game.Go(Ana, 22f, 1f);
        Assert.False(game.Do(Ana, Ask.TakeTray));
        game.WaitFor(v => v.Phase == Phase.Journey);
        Assert.False(game.Do(Ana, Ask.TakeTray));       // far from the counter
        GoToCounter(game, Ana);
        Assert.True(game.Do(Ana, Ask.TakeTray));
        Assert.Equal((Tray.Soup, 1), (game.Table.View(Ana).MyTray, game.Table.View(Ana).TraysLeft));
        var ring = NextRing(game, BellKind.Soup);
        Assert.False(game.Do(Ana, Ask.Serve));
        GoToServe(game, Ana, ring);
        Assert.True(game.Do(Ana, Ask.Serve));
        Assert.False(game.Table.View(Rui).People[Ana].IsServing);
        game.Go(Rui, game.Where[Ana].X, game.Where[Ana].Z + 1.5f);
        Assert.True(game.Table.View(Rui).People[Ana].IsServing);
        game.Wait(1900);
        Assert.Equal(0, game.Table.View(Ana).MyTips);
        game.Wait(200);
        var view = game.Table.View(Ana);
        Assert.Equal((1, Tray.None, PlayerView.None), (view.MyTips, view.MyTray, view.MyRing));
        Assert.Equal(0, game.Table.View(Rui).MyTips);
        Assert.Contains(view.Rings, r => r.Room == ring.Room && r.Now == BellNow.Served && r.ServedBy == 1 << Ana);
        Assert.Contains(game.Table.View(Rui).Rings, r => r.Now == BellNow.Served && r.ServedBy != 0);
        // In front of the door, and then with the door closed.
        var way = TrainPlan.Doorways.First(d => d.WallAlongX && d.B == ring.Room);
        game.Go(Rui, way.X + 0.6f, way.Z - 0.6f);
        Assert.Contains(game.Table.View(Rui).Rings, r => r.Now == BellNow.Served && r.ServedBy != 0);
        foreach (var d in Enumerable.Range(0, TrainPlan.Doorways.Count).Where(d => TrainPlan.Doorways[d].HasDoor && (TrainPlan.Doorways[d].A == ring.Room || TrainPlan.Doorways[d].B == ring.Room)))
        {
            game.Go(Ana, TrainPlan.Doorways[d].X + 0.2f, TrainPlan.Doorways[d].Z + 0.2f);
            Assert.True(game.Do(Ana, Ask.Door, d));
        }
        Assert.Contains(game.Table.View(Rui).Rings, r => r.Room == ring.Room && r.Now == BellNow.Served && r.ServedBy == 0);
    }

    [Fact]
    public void Walking_away_stops_a_service_and_two_people_make_a_bed()
    {
        Game game;
        PlayerView.Ring ring;
        var seed = 0;
        // Early enough for the brake not to come in the middle.
        do
        {
            game = new Game(new[] { Cheese, Bottle }, 4, true, ++seed);
            ring = NextRing(game, BellKind.Together);
        } while (game.Now > 40000);
        GoToServe(game, Ana, ring);
        Assert.True(game.Do(Ana, Ask.Serve));
        game.Wait(4000);
        Assert.True(game.Table.View(Ana).IsWaiting);
        GoToServe(game, Rui, ring);
        Assert.True(game.Do(Rui, Ask.Serve));
        Assert.False(game.Table.View(Ana).IsWaiting);
        GoToServe(game, Rui, ring);
        game.Go(Rui, game.Where[Rui].X - 0.6f, game.Where[Rui].Z);
        Assert.Equal(PlayerView.None, game.Table.View(Rui).MyRing);
        Assert.True(game.Table.View(Ana).IsWaiting);
        GoToServe(game, Rui, ring);
        Assert.True(game.Do(Rui, Ask.Serve));
        game.Wait(3000);
        Assert.Equal((1, 1, 0), (game.Table.View(Ana).MyTips, game.Table.View(Rui).MyTips, game.Table.View(Bia).MyTips));
    }

    [Fact]
    public void The_lid_hides_the_trip_and_not_the_act()
    {
        var game = new Game(new[] { Bucket, Cheese }, 4, true);
        game.WaitFor(v => v.Phase == Phase.Journey);
        foreach (var who in new[] { Ana, Rui })
        {
            GoToCounter(game, who);
            Assert.True(game.Do(who, Ask.TakeTray));
        }
        GoToCounter(game, Bia);
        Assert.False(game.Do(Bia, Ask.TakeTray));       // four players have two
        PlayerView.Person Seen(int who) => game.Table.View(Bia).People[who];

        game.Open(Ana, Ana);
        game.Watch(Bia, Ana);
        Assert.True(game.Do(Ana, Ask.Take, Bucket));
        Assert.Equal((PlayerView.None, true, Bucket), (Seen(Ana).InHand, Seen(Ana).HasTray, Seen(Ana).OnTray));
        game.Wait(1000);
        Assert.Equal((PlayerView.None, true, PlayerView.None), (Seen(Ana).InHand, Seen(Ana).HasTray, Seen(Ana).OnTray));

        game.Open(Rui, Rui);
        game.Watch(Bia, Rui);
        game.Watch(3, Rui);
        Assert.True(game.Do(Rui, Ask.Take, Cheese));
        Assert.Equal(PlayerView.None, Seen(Rui).OnTray);        // to the coat, which nobody sees
        Assert.True(game.Do(Rui, Ask.Cover));
        Assert.Equal(Cheese, Seen(Rui).OnTray);
        game.Wait(1000);
        Assert.True(Seen(Rui).HasTray);
        Assert.Equal(PlayerView.None, Seen(Rui).OnTray);

        game.Go(Bia, game.Where[Rui].X, game.Where[Rui].Z - 1.9f);
        Assert.False(game.Do(Bia, Ask.Lift, Rui));      // too far
        game.Go(Bia, game.Where[Rui].X, game.Where[Rui].Z - 1f);
        Assert.True(game.Do(Bia, Ask.Lift, Rui));
        Assert.Equal(Cheese, Seen(Rui).OnTray);
        Assert.Equal(Cheese, game.Table.View(3).People[Rui].OnTray);
        Assert.False(game.Do(Bia, Ask.Lift, Rui));
        game.Wait(3000);
        Assert.Equal(PlayerView.None, Seen(Rui).OnTray);
        game.WaitFor(v => v.IsDark);
        Assert.False(Seen(Rui).HasTray);
        game.WaitFor(v => v.Stage == Stage.Opening);
        Assert.Equal((Bucket, false), (Seen(Ana).InHand, Seen(Ana).HasTray));
        Assert.Equal(Cheese, Seen(Rui).InHand);
        Assert.Contains(game.Table.View(Bia).Finds, f => f.Person == Ana && f.Kind == Bucket);
    }

    [Fact]
    public void A_lid_is_not_lifted_through_a_wall_or_a_closed_door()
    {
        var game = new Game(new[] { Bucket, Cheese }, 4);
        GoToCounter(game, Rui);
        Assert.True(game.Do(Rui, Ask.TakeTray));
        var door = TrainPlan.Doorways[0];
        game.Go(Rui, door.X - 1.4f, door.Z + 0.4f);
        game.Go(Bia, door.X - 1.4f, door.Z - 0.4f);
        Assert.False(game.Do(Bia, Ask.Lift, Rui));
        game.Go(Rui, door.X, door.Z + 0.5f);
        game.Go(Bia, door.X, door.Z - 0.5f);
        Assert.True(game.Do(Bia, Ask.Door, 0));
        Assert.False(game.Do(Bia, Ask.Lift, Rui));
        Assert.True(game.Do(Bia, Ask.Door, 0));
        Assert.True(game.Do(Bia, Ask.Lift, Rui));
        Assert.Equal(PlayerView.Soup, game.Table.View(Bia).People[Rui].OnTray);
        Assert.False(game.Do(Bia, Ask.Lift, Bia));
        Assert.False(game.Do(Bia, Ask.Lift, 99));
    }

    [Fact]
    public void An_item_served_as_soup_is_in_the_hand_for_all_to_see()
    {
        var game = new Game(new[] { Cheese, Bottle }, 4, true);
        game.WaitFor(v => v.Phase == Phase.Journey);
        GoToCounter(game, Ana);
        Assert.True(game.Do(Ana, Ask.TakeTray));
        game.Open(Ana, Ana);
        Assert.True(game.Do(Ana, Ask.Take, Cheese));
        Assert.True(game.Do(Ana, Ask.Cover));
        var ring = NextRing(game, BellKind.Soup);
        GoToServe(game, Ana, ring);
        game.Go(Bia, game.Where[Ana].X, game.Where[Ana].Z + 1.5f);
        Assert.True(game.Do(Ana, Ask.Serve));
        game.Wait(2000);
        Assert.Equal((Cheese, false), (game.Table.View(Bia).People[Ana].InHand, game.Table.View(Bia).People[Ana].HasTray));
        Assert.True(game.Table.View(Ana).IsShown);
        Assert.Equal(BellNow.Ringing, game.Table.View(Bia).Rings.Last(r => r.Room == ring.Room).Now);
        game.Wait(3000);
        Assert.Equal(PlayerView.None, game.Table.View(Bia).People[Ana].InHand);
        Assert.Equal(Cheese, game.Table.View(Ana).Carried);
        Assert.Equal(0, game.Table.View(Ana).MyTips);
    }

    [Fact]
    public void Nobody_is_told_of_the_bells_to_come_and_the_time_left_only_goes_down()
    {
        for (var seed = 0; seed < 30; seed++)
        {
            var table = Game.Dealt(seed, seed, 4, true);
            var left = new Dictionary<int, int>();
            var dark = 0;
            for (var ms = 0; table.View(Ana).Phase != Phase.Braked; ms += 100)
            {
                table.Tick(ms);
                var view = table.View(Ana);
                for (var i = 0; i < view.Rings.Count; i++)
                {
                    if (view.Rings[i].Now != BellNow.Ringing) continue;
                    Assert.InRange(view.Rings[i].Left, 0, 15);
                    if (left.TryGetValue(i, out var before))
                    {
                        Assert.InRange(before - view.Rings[i].Left, 0, 1);
                        if (view.IsDark) { Assert.InRange(before - view.Rings[i].Left, 0, dark == 0 ? 1 : 0); dark++; }
                    }
                    else Assert.Equal(15, view.Rings[i].Left);
                    left[i] = view.Rings[i].Left;
                }
                if (!view.IsDark) dark = 0;
            }
            Assert.Equal(4, table.View(Ana).Rings.Count);
        }
    }

    [Fact]
    public void Tips_are_paid_with_the_station()
    {
        var plain = new Game(new[] { Cheese, Bottle }, 4, true);
        var tipped = new Game(new[] { Cheese, Bottle }, 4, true);
        var ring = NextRing(tipped, BellKind.Window);
        GoToServe(tipped, Ana, ring);
        Assert.True(tipped.Do(Ana, Ask.Serve));
        tipped.Wait(4000);
        foreach (var game in new[] { plain, tipped }) game.WaitFor(v => v.Coins.Count > 0);
        Assert.Equal(plain.Table.View(Bia).Coins[Ana] + 1, tipped.Table.View(Bia).Coins[Ana]);
        Assert.Equal(plain.Table.View(Bia).Coins.Skip(1), tipped.Table.View(Bia).Coins.Skip(1));
        Assert.Equal(0, tipped.Table.View(Ana).MyTips);
    }

    /// <summary>Two worlds that differ only in what somebody did in the dark or behind a door: the others must see the same tray.</summary>
    [Fact]
    public void What_is_under_a_lid_cannot_be_told_from_soup()
    {
        var worlds = new[] { new Game(new[] { Bottle, Inkwell }, 4), new Game(new[] { Bottle, Inkwell }, 4), new Game(new[] { Bottle, Inkwell }, 4) };
        foreach (var game in worlds)
        {
            GoToCounter(game, Ana);
            Assert.True(game.Do(Ana, Ask.TakeTray));
            game.Open(Ana, Ana);
        }
        Assert.True(worlds[1].Do(Ana, Ask.Take, Bottle));
        Assert.True(worlds[2].Do(Ana, Ask.Take, Bottle));
        Assert.True(worlds[2].Do(Ana, Ask.Cover));
        foreach (var game in worlds)
        {
            Assert.True(game.Do(Ana, Ask.CloseBag));
            game.Wait(1000);
        }
        foreach (var other in worlds.Skip(1))
            for (var viewer = 1; viewer < 4; viewer++)
                Assert.Equal(worlds[0].Table.View(viewer).ToBytes(), other.Table.View(viewer).ToBytes());
    }
}
