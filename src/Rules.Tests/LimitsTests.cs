using NotMyBag.Audio;
using NotMyBag.Client;
using NotMyBag.Host;
using NotMyBag.Match;

namespace NotMyBag.Rules.Tests;

/// <summary>What mistakes planted on 28 December 2026 showed that no other test was checking: what the table refuses, how far things reach, and what happens at what moment.</summary>
public class LimitsTests
{
    private const int Ana = 0, Rui = 1, Bia = 2, Cheese = 0, Bottle = 1, Bucket = 3, Clock = 4, Alarm = 6;

    [Fact]
    public void Doors_that_do_not_exist_are_refused()
    {
        var world = new World(4, new[] { Cheese }, 3, timed: false);
        foreach (var door in new[] { -1, TrainPlan.Doorways.Count, 99, int.MaxValue, int.MinValue }) Assert.False(world.Do(Ana, Ask.Door, door));
    }

    /// <summary>From the right bag, whichever it is: people run to where the sound comes from.</summary>
    [Fact]
    public void A_latch_and_a_close_come_from_the_bag_that_moved()
    {
        var world = new World(6, new[] { Cheese, Bottle }, 7);
        world.Wait(10000);
        for (var bag = 0; bag < 6; bag++)
        {
            world.GoToBag(Ana, bag);
            var before = world.Table.View(Ana);
            Assert.True(world.Do(Ana, Ask.OpenBag, bag));
            var opened = world.Table.View(Ana);
            Assert.True(world.Do(Ana, Ask.CloseBag));
            var (x, z) = world.BagPlace(bag);
            Assert.Equal((x, z), Cues.Between(before, opened, Ana).Where(c => c.Sound == "bag_latch").Select(c => (c.X, c.Z)).Single());
            Assert.Equal((x, z), Cues.Between(opened, world.Table.View(Ana), Ana).Where(c => c.Sound == "bag_close").Select(c => (c.X, c.Z)).Single());
        }
    }

    [Fact]
    public void The_host_does_not_follow_somebody_who_runs_too_fast_either()
    {
        var world = new World(4, new[] { Cheese }, 3, fastest: 7400);
        for (var i = 0; i < 4; i++) world.Go(i, 1f, 1f);
        world.Wait(10000);
        // Two seconds at three times the speed. Each step alone is small.
        for (var i = 1; i <= 60; i++) { world.Now += 33; world.Go(Ana, 1f + i * 0.033f * 20f, 1f); }
        var chair = world.Secret<Array>("_seats").GetValue(Ana)!;
        Assert.InRange((float)chair.GetType().GetField("X")!.GetValue(chair)!, 1f + 2f * 7.4f, 1f + 2f * 7.4f + 3.1f);
    }

    /// <summary>The lamp of a room shows through the glass over its closed doors, but not through another room.</summary>
    [Fact]
    public void An_uneasy_lamp_shows_from_the_corridor_through_a_closed_door()
    {
        var world = new World(4, new[] { Cheese }, 3);
        world.Wait(10000);
        var room = world.Table.View(Ana).Bags[Ana].Room;
        world.GoToBag(Ana, Ana);
        Assert.True(world.Do(Ana, Ask.Noise, (int)NoiseKind.Whistle));
        for (var r = 0; r < TrainPlan.Rooms.Count; r++) world.Shut(Rui, r);
        var corridor = TrainPlan.Doorways.Single(d => d.WallAlongX && d.B == room);
        world.Go(Bia, corridor.X, 1f);
        Assert.Equal((room, 1), world.Table.View(Bia).Lamps.Select(l => (l.Room, l.Points)).Single());
        var other = TrainPlan.BagRooms.First(r => r != room);
        world.Go(Bia, TrainPlan.Rooms[other].CentreX, 3f);
        Assert.Empty(world.Table.View(Bia).Lamps);
    }

    /// <summary>Section 8 of docs/MECANICAS.md: eight seconds more of tunnel, and as much time after it as in any other station.</summary>
    [Theory]
    [InlineData(Special.None, 8000, 85000)]
    [InlineData(Special.Blackout, 16000, 93000)]
    public void A_longer_tunnel_makes_the_journey_as_much_longer(Special special, int tunnel, int latest)
    {
        var brakes = new List<int>();
        for (var seed = 1; seed <= 300; seed++)
        {
            var world = new World(4, new[] { Cheese }, seed, new RulesConfig { SpecialsFromStation = special == Special.None ? 0 : 1 }, special);
            var setup = world.Secret<RoundSetup>("_setup");
            Assert.InRange(setup.BrakeMs, setup.TunnelMs + tunnel + 2000, latest);
            brakes.Add(setup.BrakeMs);
        }
        Assert.True(brakes.Max() > latest - 1000, $"the latest brake was at {brakes.Max()}");
    }

    /// <summary>Whoever serves something that is not theirs is seen with it all the same, or the hand would tell whose it is.</summary>
    [Theory]
    [InlineData(Ana)]
    [InlineData(Rui)]
    public void An_item_served_as_soup_shows_whoever_it_belongs_to(int owner)
    {
        var world = new World(4, new[] { Cheese, Bottle }, 3);
        world.Wait(10000);
        world.GoToCounter(Ana);
        Assert.True(world.Do(Ana, Ask.TakeTray));
        world.Open(Ana, owner);
        Assert.True(world.Do(Ana, Ask.Take, owner));
        Assert.True(world.Do(Ana, Ask.Cover));
        world.WaitFor(v => v.Rings.Any(r => r.Kind == BellKind.Soup && r.Now == BellNow.Ringing && r.Left > 5));
        var ring = world.Table.View(Ana).Rings.Last(r => r.Kind == BellKind.Soup && r.Now == BellNow.Ringing);
        var (x, z) = TrainPlan.ServicePlace(ring.Room, ring.Kind);
        world.Go(Ana, x, z + 0.3f);
        world.Go(Bia, x, z + 1.5f);
        Assert.True(world.Do(Ana, Ask.Serve));
        world.Wait(2000);
        var seen = world.Table.View(Bia).People[Ana];
        Assert.Equal((owner, false, false), (seen.InHand, seen.HasTray, seen.IsServing));
        Assert.Equal((true, PlayerView.None), (world.Table.View(Ana).IsShown, world.Table.View(Ana).MyRing));
        // The shout of the passenger comes from there too, and it gives nobody's name.
        var shout = world.Table.View(Bia).Sounds.Single(s => s.Kind == NoiseKind.NotSoup);
        Assert.Equal(((int)MathF.Round(world.Where[Ana].X * 10f), (int)MathF.Round(world.Where[Ana].Z * 10f), PlayerView.None), (shout.X, shout.Z, shout.Who));
    }

    /// <summary>Rule 39: from under one lid, and under the other, whoever looks sees it go.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Handing_over_from_under_a_lid_is_seen(bool bothHaveTrays)
    {
        var world = new World(4, new[] { Bucket, Cheese }, 3, timed: false);
        foreach (var who in bothHaveTrays ? new[] { Ana, Rui } : new[] { Ana })
        {
            world.GoToCounter(who);
            Assert.True(world.Do(who, Ask.TakeTray));
        }
        world.Open(Ana, Ana);
        Assert.True(world.Do(Ana, Ask.Take, Bucket));
        world.Wait(1000);
        foreach (var who in new[] { Rui, Bia }) world.Go(who, world.Where[Ana].X, world.Where[Ana].Z - 0.5f);
        Assert.Equal(PlayerView.None, world.Table.View(Bia).People[Ana].OnTray);
        Assert.True(world.Do(Ana, Ask.Give, Rui));
        Assert.True(world.Do(Rui, Ask.Accept, Ana));
        var people = world.Table.View(Bia).People;
        Assert.Equal((Bucket, Rui), (people[Ana].OnTray, people[Ana].GaveTo));
        Assert.Equal(bothHaveTrays ? (PlayerView.None, Bucket) : (Bucket, PlayerView.None), (people[Rui].InHand, people[Rui].OnTray));
        world.Wait(1000);
        Assert.All(world.Table.View(Bia).People, p => Assert.Equal((PlayerView.None, PlayerView.None), (p.OnTray, p.GaveTo)));
    }

    /// <summary>A stand-in starts where a person would, beside their own bag, and opens a closed door before going through.</summary>
    [Fact]
    public void Stand_ins_start_at_their_bags_and_never_go_through_a_closed_door()
    {
        var crossed = 0;
        for (var seed = 1; seed <= 2; seed++)
        {
            var world = new World(1, new[] { Cheese }, seed);
            var start = world.Table.View(Ana);
            world.Wait(33);
            foreach (var p in world.Table.View(Ana).Passengers)
            {
                var (x, z) = world.BagPlace(p.Seat);
                Assert.Equal(TrainPlan.RoomAt(x, z), TrainPlan.RoomAt(p.X / 100f, p.Z / 100f));
                Assert.True(MathF.Abs(p.X / 100f - x) + MathF.Abs(p.Z / 100f - z) < 1.2f, "a stand-in starts far from the bag");
            }
            world.WaitFor(v => v.Phase == Phase.Journey);
            var shut = 0;
            for (var before = world.Table.View(Ana); world.Now < 50000; before = world.Table.View(Ana))
            {
                // Somebody who closes one door after another.
                if (world.Now >= shut)
                {
                    shut = world.Now + 2000;
                    for (var d = 0; d < TrainPlan.Doorways.Count; d++)
                    {
                        var door = TrainPlan.Doorways[d];
                        if (!door.HasDoor || (world.Table.View(Ana).ClosedDoors >> d & 1) != 0) continue;
                        world.Go(Ana, door.X, door.Z);
                        Assert.True(world.Do(Ana, Ask.Door, d));
                    }
                    before = world.Table.View(Ana);
                }
                world.Wait(66);
                var after = world.Table.View(Ana);
                foreach (var (was, now) in before.Passengers.Zip(after.Passengers))
                {
                    int from = TrainPlan.RoomAt(was.X / 100f, was.Z / 100f), to = TrainPlan.RoomAt(now.X / 100f, now.Z / 100f);
                    if (from == to) continue;
                    crossed++;
                    // Another one may have opened it in the same instant, and a door that closes on somebody lets them out.
                    Assert.True(Enumerable.Range(0, TrainPlan.Doorways.Count).Any(d => TrainPlan.Doorways[d] is var door
                        && ((door.A == from && door.B == to) || (door.A == to && door.B == from)) && (((before.ClosedDoors & after.ClosedDoors) >> d & 1) == 0
                        || MathF.Abs(door.X - was.X / 100f) + MathF.Abs(door.Z - was.Z / 100f) < 0.3f)),
                        $"seed {seed}, {world.Now} ms: seat {was.Seat} went from room {from} to {to}, {was.X} {was.Z} to {now.X} {now.Z}, with {before.ClosedDoors:X} closed and then {after.ClosedDoors:X}");
                }
            }
        }
        Assert.True(crossed > 5, $"only {crossed} times through a door");
    }

    /// <summary>The replay of an item that went around for the whole journey keeps the end, which is what the trial was about.</summary>
    [Fact]
    public void The_replay_of_an_item_that_never_rests_keeps_the_last_moves()
    {
        var world = new World(4, new[] { Cheese }, 3);
        world.Wait(10000);
        var done = new List<(int, int, bool)>();
        for (var (from, i) = (0, 0); i < 7; i++)
        {
            var to = (from + 1) % 4;
            world.Move(Ana, Cheese, from, to);
            done.AddRange(new[] { (Ana, from, true), (Ana, to, false) });
            from = to;
        }
        world.WaitFor(v => v.Stage == Stage.Replay);
        var told = world.Table.View(Rui).Moves.Where(m => m.Kind == Cheese).Select(m => (m.Who, m.Bag, m.Out)).ToList();
        Assert.Equal(done.TakeLast(10), told);
    }

    private static Service Quiet(ItemTrait trait, params Bell[] bells)
    {
        var config = new RulesConfig();
        var items = Enumerable.Range(0, 3).Select(i => new ItemSetup(i.ToString(), ItemSize.Small, i == 0 ? trait : ItemTrait.Normal, 0)).ToList();
        var setup = new RoundSetup(new[] { 1, 2, 3 }, items, 30000, 55000, 80000, false, true, 0, new double[3]);
        return new Service(setup, config, new Round(setup, config), bells);
    }

    /// <summary>Rule 11: like any noise, but out of nobody's points.</summary>
    [Fact]
    public void Only_a_noisy_item_draws_the_inspector_and_only_where_there_are_bags_and_light()
    {
        Assert.False(Quiet(ItemTrait.Dirty).Ring(0, 1, 20000));
        var service = Quiet(ItemTrait.Noisy);
        Assert.False(service.Ring(1, 1, 20000));
        Assert.False(service.Ring(0, 0, 20000));        // the corridor
        Assert.False(service.Ring(0, -1, 20000));
        Assert.True(service.Ring(0, 2, 20000));
        Assert.Equal(new[] { (2, 1) }, service.Round.PointsBeforeNotice.Select(p => (p.Key, p.Value)));
        Assert.True(service.Ring(0, 2, 40000));
        Assert.False(service.Ring(0, 2, 60000));        // in the tunnel
        Assert.False(service.Ring(0, 2, 80000));        // as it brakes
        Assert.Equal(new[] { (2, 1) }, service.Round.PointsAfterNotice.Select(p => (p.Key, p.Value)));
        Assert.All(Enumerable.Range(0, 3), i => Assert.Equal(0, service.Round.NoiseSpent(i)));
    }

    [Fact]
    public void The_first_bell_of_a_journey_can_wait_for_a_second_person_too()
    {
        var service = Quiet(ItemTrait.Normal, new Bell(4000, 1, BellKind.Together));
        Assert.True(service.Serve(0, 1, 4000));
        Assert.True(service.IsWaitingForSecond(0));
        Assert.False(service.IsWaitingForSecond(1));
        Assert.True(service.Serve(1, 1, 5000));
        Assert.False(service.IsWaitingForSecond(0));
    }

    /// <summary>When nobody has anything that smells, the dog needs somebody to have it: anybody, or everybody would know who.</summary>
    [Fact]
    public void The_thing_that_smells_for_the_dog_goes_to_anybody()
    {
        var (owners, kinds) = (new int[4], new HashSet<int>());
        for (var seed = 1; seed <= 1200; seed++)
        {
            var table = new Table(new RulesConfig { SpecialsFromStation = 1 }, new Random(seed).NextDouble);
            for (var i = 0; i < 4; i++) table.Sit(i, 5f, 1f);
            table.StartMatch(0);
            if (table.View(0).Special != Special.Dog) continue;
            var smelly = Enumerable.Range(0, 4).Where(i => ItemKinds.All[table.View(i).MyItem].Trait == ItemTrait.Smelly).ToList();
            Assert.NotEmpty(smelly);
            if (smelly.Count > 1) continue;
            owners[smelly[0]]++;
            kinds.Add(table.View(smelly[0]).MyItem);
        }
        Assert.All(owners, n => Assert.InRange(n, owners.Sum() / 6, owners.Sum() / 3));
        Assert.Equal(ItemKinds.All.Count(k => k.Trait == ItemTrait.Smelly), kinds.Count);
    }

    /// <summary>Each kind of noise reaches as far as its own number, and a noisy item sounds at 20, 40, 60 and 80 seconds of the journey, once it has left its first bag.</summary>
    [Fact]
    public void Noises_reach_as_far_as_they_should_and_items_ring_on_the_clock()
    {
        var config = new RulesConfig { WhistleHeardMm = 5000, KnockHeardMm = 7000, ShoutHeardMm = 9000, ItemRingHeardMm = 11000 };
        var world = new World(4, new[] { Clock, Alarm }, 3, config);
        world.Wait(10000);
        var ids = new int[4];
        foreach (var (kind, reach) in new[] { (NoiseKind.Whistle, 5f), (NoiseKind.Knock, 7f), (NoiseKind.Shout, 9f), (NoiseKind.Cry, 9f) })
        {
            world.Wait(1000);
            (int Rui, int Bia) before = (Heard(Rui), Heard(Bia));
            world.Go(Ana, 1f, 1f);
            world.Go(Rui, 1f + reach - 0.1f, 1f);
            world.Go(Bia, 1f + reach + 0.1f, 1f);
            Assert.True(world.Do(Ana, Ask.Noise, (int)kind));
            Assert.Equal((before.Rui + 1, before.Bia), (Heard(Rui), Heard(Bia)));
        }
        int Heard(int who) => world.Table.View(who).Sounds.Where(s => s.Kind < NoiseKind.Item).Select(s => s.Id).DefaultIfEmpty(ids[who]).Max() is var id ? ids[who] = id : 0;

        foreach (var (who, kind) in new[] { (Ana, Clock), (Rui, Alarm) })
        {
            world.Open(who, who);
            Assert.True(world.Do(who, Ask.Take, kind));
        }
        world.Go(Ana, 1f, 1f);
        world.Go(Rui, 1f, 1f);
        world.Go(Bia, 11.9f, 1f);
        world.Go(3, 12.1f, 1f);
        var rings = new List<(int, NoiseKind)>();
        var last = 0;
        while (world.Table.View(Ana).Phase == Phase.Journey)
        {
            foreach (var sound in world.Table.View(Bia).Sounds.Where(s => s.Kind is NoiseKind.Item or NoiseKind.Alarm && s.Id > last).ToList()) { rings.Add((world.Now - 10000, sound.Kind)); last = sound.Id; }
            Assert.DoesNotContain(world.Table.View(3).Sounds, s => s.Kind is NoiseKind.Item or NoiseKind.Alarm);
            world.Wait(100);
        }
        var brake = world.Brake - 10000;
        Assert.Equal(new[] { 20000, 40000, 60000, 80000 }.Where(t => t < brake && t > 15000).SelectMany(t => new[] { (t, NoiseKind.Item), (t, NoiseKind.Alarm) }), rings);
    }

    /// <summary>Two people close to each other on the two sides of a wall reach each other only if the straight line goes through the opening.</summary>
    [Theory]
    [InlineData(-0.5f, -0.5f, 0.5f, 0.5f, true)]
    [InlineData(0.7f, -0.4f, 0.7f, 0.4f, false)]
    [InlineData(0.3f, -0.1f, 1f, 0.9f, true)]
    [InlineData(0.3f, -0.9f, 1f, 0.1f, false)]
    public void A_hand_reaches_through_an_opening_and_not_through_the_wall_beside_it(float x, float z, float x2, float z2, bool reaches)
    {
        var world = new World(4, new[] { Cheese }, 3, timed: false);
        foreach (var door in new[] { TrainPlan.Doorways.First(d => d.WallAlongX), TrainPlan.Doorways.First(d => !d.WallAlongX && d.HasDoor) })
        {
            world.GoToCounter(Ana);
            world.Do(Ana, Ask.TakeTray);
            world.Wait(5000);
            if (door.WallAlongX) { world.Go(Ana, door.X + x, door.Z + z); world.Go(Rui, door.X + x2, door.Z + z2); }
            else { world.Go(Ana, door.X + z, door.Z + x); world.Go(Rui, door.X + z2, door.Z + x2); }
            Assert.Equal(reaches, world.Do(Rui, Ask.Lift, Ana));
        }
    }

    [Fact]
    public void Whoever_only_watches_hears_voices_like_the_others_and_has_none()
    {
        var world = new World(4, new[] { Cheese }, 3, watcher: true);
        world.Wait(10000);
        world.Go(Ana, 5f, 1f);
        world.Go(Rui, 14f, 1f);
        Assert.Equal((true, false), (world.Table.Hears(Limits.WatcherSeat, Ana), world.Table.Hears(Limits.WatcherSeat, Rui)));
        Assert.False(world.Table.Hears(Ana, Limits.WatcherSeat));
        world.WaitFor(v => v.Phase == Phase.Braked);
        Assert.True(world.Table.Hears(Limits.WatcherSeat, Rui));
        Assert.False(world.Table.Hears(Ana, Limits.WatcherSeat));
    }

    [Fact]
    public void All_three_gestures_can_be_made_on_the_journey()
    {
        var world = new World(4, new[] { Cheese }, 3);
        world.Wait(10000);
        foreach (var kind in new[] { GestureKind.Point, GestureKind.ShowHands, GestureKind.Shrug })
        {
            Assert.True(world.Do(Ana, Ask.Gesture, (int)kind));
            Assert.Equal(kind, world.Table.View(Bia).People[Ana].Gesture);
        }
    }

    [Fact]
    public void Nobody_can_be_handed_anything_who_is_not_playing()
    {
        var world = new World(4, new[] { Cheese }, 3, watcher: true, named: true);
        world.Wait(10000);
        world.Table.Sit(4, 5f, 2.8f, "late");
        world.Open(Ana, Ana);
        Assert.True(world.Do(Ana, Ask.Take, Cheese));
        for (var i = 1; i <= 6; i++) world.Go(i, world.Where[Ana].X, world.Where[Ana].Z);
        foreach (var wrong in new[] { -1, Ana, 4, 5, Limits.WatcherSeat, 7, 99 })
            foreach (var ask in new[] { Ask.Give, Ask.Accept, Ask.Lift }) Assert.False(world.Do(Ana, ask, wrong), $"{ask} {wrong}");
        Assert.True(world.Do(Ana, Ask.Give, Rui));
    }

    /// <summary>What a latch that is only heard says: how many hands at which bag, and nothing for those who are seen or far away.</summary>
    [Fact]
    public void Hands_heard_at_two_bags_at_once_are_both_told()
    {
        var both = 0;
        for (var seed = 1; seed <= 30; seed++)
        {
            var world = new World(6, new[] { Cheese }, seed, timed: false);
            for (var r = 0; r < TrainPlan.Rooms.Count; r++) world.Shut(Bia, r);
            foreach (var (who, bag) in new[] { (Ana, 0), (Rui, 1), (3, 1), (4, 2), (5, 3) })
            {
                world.GoToBag(who, bag);
                Assert.True(world.Do(who, Ask.OpenBag, bag));
            }
            for (var x = 0.5f; x < TrainPlan.Length; x += 1f)
            {
                world.Go(Bia, x, 1.5f);
                var want = 0;
                foreach (var (who, bag) in new[] { (Ana, 0), (Rui, 1), (3, 1), (4, 2), (5, 3) })
                {
                    var (dx, dz) = (world.Where[who].X - x, world.Where[who].Z - 1.5f);
                    if (dx * dx + dz * dz <= 25f) want += 1 << bag * 3;
                }
                Assert.Equal(want, world.Table.View(Bia).HeardAt);
                if (Enumerable.Range(0, 4).Count(b => (want >> b * 3 & 7) != 0) > 1) both++;
            }
        }
        Assert.True(both > 20, $"only {both} times two bags at once");
    }

    /// <summary>Whoever lets go of a bag as the train brakes must not be heard on trial.</summary>
    [Fact]
    public void A_bag_let_go_as_the_train_brakes_is_not_heard()
    {
        var world = new World(4, new[] { Cheese }, 3);
        world.Wait(10000);
        world.Now = world.Brake - 3000;
        world.Wait(0);
        var bag = Enumerable.Range(0, 4).First(b => b != world.Table.View(Ana).NoticeBag);
        world.Open(Ana, bag);
        world.Go(Bia, world.Where[Ana].X, world.Where[Ana].Z);
        world.Now = world.Brake - 1;
        var before = world.Table.View(Bia).Latches;
        world.Go(Ana, world.Where[Ana].X, world.Where[Ana].Z - 1f);
        world.Wait(1);
        Assert.Equal((Phase.Braked, before), (world.Table.View(Bia).Phase, world.Table.View(Bia).Latches));
    }

    /// <summary>A phrase about a person or a room that does not exist would break the screen of everybody who hears it.</summary>
    [Fact]
    public void Phrases_about_nobody_and_nowhere_are_refused()
    {
        var world = new World(4, new[] { Cheese }, 3);
        world.Wait(10000);
        bool Says(Phrase phrase, int about, int room) { world.Wait(2000); return world.Do(Ana, Ask.Say, Saying.Pack(phrase, about, room)); }
        foreach (var room in new[] { PlayerView.None, TrainPlan.Rooms.Count, 200 })
        {
            Assert.False(Says(Phrase.SawInRoom, Rui, room), $"room {room}");
            Assert.False(Says(Phrase.WasServing, PlayerView.None, room), $"room {room}");
        }
        foreach (var about in new[] { PlayerView.None, Ana, 4, Limits.WatcherSeat, 200 }) Assert.False(Says(Phrase.ItWas, about, PlayerView.None), $"about {about}");
        Assert.False(Says(Phrase.NotMine, Rui, PlayerView.None));
        Assert.False(Says(Phrase.NotMine, PlayerView.None, 0));
        Assert.False(Says(Phrase.WasServing + 1, PlayerView.None, PlayerView.None));
        Assert.True(Says(Phrase.SawInRoom, Rui, TrainPlan.Rooms.Count - 1));
        Assert.True(Says(Phrase.WasServing, PlayerView.None, 0));
        Assert.Equal((1, 2), (world.Table.View(Ana).Lines.Count, world.Table.View(Ana).Lines[0].Id));
    }

    /// <summary>The lamps start again with the notice, whoever's bag it is.</summary>
    [Fact]
    public void After_the_notice_the_lamps_show_only_the_noise_made_since()
    {
        var noticed = new HashSet<int>();
        for (var seed = 1; seed <= 20; seed++)
        {
            var world = new World(4, new[] { Cheese }, seed);
            world.Wait(10000);
            world.GoToBag(Ana, Ana);
            Assert.True(world.Do(Ana, Ask.Noise, (int)NoiseKind.Whistle));
            Assert.Single(world.Table.View(Ana).Lamps);
            world.WaitFor(v => v.NoticeBag >= 0);
            noticed.Add(world.Table.View(Ana).NoticeBag);
            Assert.Empty(world.Table.View(Ana).Lamps);
            Assert.True(world.Do(Ana, Ask.Noise, (int)NoiseKind.Whistle));
            Assert.Equal((world.Table.View(Ana).Bags[Ana].Room, 1), world.Table.View(Ana).Lamps.Select(l => (l.Room, l.Points)).Single());
        }
        Assert.Equal(4, noticed.Count);
    }

    /// <summary>Rules 34 and 37: beside the counter or the curtain, in the same room. The other end of the room is too far, and the other side of the wall too.</summary>
    [Fact]
    public void Trays_and_passengers_are_only_served_from_close_by()
    {
        var world = new World(4, new[] { Cheese }, 3);
        world.Wait(10000);
        bool From(Ask ask, float x, float z) { world.Go(Ana, x, z); return world.Do(Ana, ask); }
        var (cx, cz) = TrainPlan.Counter;
        Assert.False(From(Ask.TakeTray, cx, cz + 1.6f));
        Assert.False(From(Ask.TakeTray, cx, cz - 0.7f));       // from the corridor, through the wall
        Assert.True(From(Ask.TakeTray, cx, cz + 1.4f));
        Assert.False(From(Ask.ReturnTray, cx, cz + 1.6f));
        world.WaitFor(v => v.Rings.Any(r => r.Kind == BellKind.Soup && r.Now == BellNow.Ringing && r.Left > 5));
        var ring = world.Table.View(Ana).Rings.Last(r => r.Kind == BellKind.Soup && r.Now == BellNow.Ringing);
        var (x, z) = TrainPlan.ServicePlace(ring.Room, ring.Kind);
        Assert.False(From(Ask.Serve, x, z + 1.6f));
        Assert.False(From(Ask.Serve, x, z - 0.7f));
        Assert.True(From(Ask.Serve, x, z + 1.4f));
    }

    /// <summary>The table in section 3 of docs/MECANICAS.md.</summary>
    [Fact]
    public void Bags_are_only_in_the_six_rooms_that_have_them() =>
        Assert.Equal(new[] { TrainPlan.Cabin1, TrainPlan.Cabin2, TrainPlan.Cabin3, TrainPlan.Luggage, TrainPlan.MailRoom, TrainPlan.Bunks }, TrainPlan.BagRooms);

    [Fact]
    public void Without_a_clock_people_look_around_and_voices_have_a_reach()
    {
        var world = new World(4, new[] { Cheese }, 3, timed: false);
        world.Wait(200000);
        world.Go(Ana, 1f, 1f);
        world.Go(Rui, 8.9f, 1f);
        world.Go(Bia, 9.1f, 1f);
        Assert.Equal((Phase.Free, 0), (world.Table.View(Ana).Phase, world.Table.View(Ana).Station));
        Assert.Equal((true, false), (world.Table.Hears(Rui, Ana), world.Table.Hears(Bia, Ana)));
    }
}
