using System.Text;
using NotMyBag.Client;
using NotMyBag.Host;
using NotMyBag.Match;
using NotMyBag.Net;

namespace NotMyBag.Rules.Tests;

/// <summary>What a changed game says and ours never does. Each was found on 28 December 2026 by a program that sent it.</summary>
public class HostileTests
{
    private const int Ana = 0, Rui = 1, Bia = 2;
    private const int Bottle = 1, Inkwell = 2, Bucket = 3, Clock = 4, Alarm = 6;

    // Ana takes a large item out of her bag behind shut doors, with Bia at the other end of the train.
    private static World BehindDoors(Action<World>? whileBoarding = null)
    {
        var world = new World(4, new[] { Bucket, Bottle, Inkwell, 0 }, 5);
        var room = world.Table.View(0).Bags[Ana].Room;
        var far = TrainPlan.Rooms[room].CentreX < TrainPlan.Length / 2 ? TrainPlan.Length - 0.5f : 0.5f;
        world.Wait(5000);
        for (var i = 1; i < 4; i++) world.Go(i, far, 1f);
        whileBoarding?.Invoke(world);
        world.Wait(5100);
        world.Shut(Rui, room);
        world.Go(Rui, far, 1f);
        world.GoToBag(Ana, Ana);
        return world;
    }

    /// <summary>From out there no wall crosses the line to anybody, and with infinity in the sums every wall is open.</summary>
    [Theory]
    [InlineData(5f, 1e7f)]
    [InlineData(1e30f, 1e30f)]
    [InlineData(3e38f, 3e38f)]
    [InlineData(float.NaN, float.NaN)]
    [InlineData(float.PositiveInfinity, 1f)]
    [InlineData(-1000f, 1f)]
    [InlineData(20f, 6.6f)]
    public void Nobody_sees_through_walls_by_saying_that_they_are_nowhere(float x, float z)
    {
        var world = BehindDoors(w => w.Go(Bia, x, z));
        for (var i = 0; i < 5; i++) { world.Go(Bia, x, z); world.Wait(33); }
        Assert.True(world.Do(Ana, Ask.OpenBag, Ana));
        world.Wait(2000);
        Assert.Equal(PlayerView.None, world.Table.View(Bia).People[Ana].AtBag);
        Assert.True(world.Do(Ana, Ask.Take, Bucket));
        Assert.Equal(PlayerView.None, world.Table.View(Bia).People[Ana].InHand);
        Assert.Equal(Bucket, world.Table.View(Ana).People[Ana].InHand);
    }

    [Fact]
    public void Nobody_opens_a_bag_through_the_wall()
    {
        var tried = 0;
        for (var seed = 1; seed < 20; seed++)
        {
            var world = new World(4, new[] { Bucket, Bottle, Inkwell, 0 }, seed);
            world.Wait(10100);
            var room = world.Table.View(0).Bags[Ana].Room;
            var (x, z) = world.BagPlace(Ana);
            var next = x < TrainPlan.Rooms[room].CentreX ? TrainPlan.Rooms[room].X0 - 0.3f : TrainPlan.Rooms[room].X1 + 0.3f;
            if (TrainPlan.RoomAt(next, z) < 0) continue;
            tried++;
            world.Go(Bia, next, z);
            var inside = next < x ? TrainPlan.Rooms[room].X0 + 0.05f : TrainPlan.Rooms[room].X1 - 0.05f;
            Assert.False(world.Table.Do(Bia, Ask.OpenBag, Ana, inside, z, world.Now));
        }
        Assert.True(tried > 5);
    }

    /// <summary>The host closes the bag of whoever is not beside it. Saying a place that does not count must not put that off.</summary>
    [Fact]
    public void A_bag_closes_for_whoever_stops_saying_where_they_are()
    {
        var world = new World(4, new[] { Bucket, Bottle, Inkwell, 0 }, 5);
        world.Wait(10100);
        var (x, z) = world.BagPlace(Ana);
        // In the same room, two metres from where she says she is.
        var room = TrainPlan.Rooms[world.Table.View(0).Bags[Ana].Room];
        world.Go(Bia, x < room.CentreX ? x + 2.2f : x - 2.2f, z);
        Assert.True(world.Table.Do(Bia, Ask.OpenBag, Ana, x, z, world.Now));
        for (var i = 0; i < 70; i++) { world.Now += 33; world.Table.MoveTo(Bia, float.NaN, float.NaN, world.Now); world.Table.Tick(world.Now); }
        Assert.False(world.Table.View(Bia).IsBagOpen);
        Assert.Equal(PlayerView.None, world.Table.View(Bia).MyBagInUse);
    }

    /// <summary>The clock and the alarm sound at the same moments. In the order of the seats, they would say whose is whose.</summary>
    [Fact]
    public void Two_items_that_ring_at_once_do_not_tell_whose_they_are()
    {
        byte[] Heard(int first, int second)
        {
            var world = new World(4, new[] { first, second, Bottle, Inkwell }, 9);
            var isSwapped = first == Alarm;
            world.Wait(10000);
            world.Move(isSwapped ? Rui : Ana, Clock, isSwapped ? Rui : Ana, Bia);
            world.Move(isSwapped ? Ana : Rui, Alarm, isSwapped ? Ana : Rui, Bia);
            for (var i = 0; i < 4; i++) world.Go(i, 5f, 1f);
            world.GoToBag(Bia, Bia);
            world.Wait(30000 - world.Now);
            Assert.Equal(2, world.Table.View(Bia).Sounds.Count);
            return world.Table.View(Bia).ToBytes();
        }
        Assert.Equal(Heard(Clock, Alarm), Heard(Alarm, Clock));
    }

    /// <summary>Whoever has used up all that they may move, and then stands still, is still somewhere.</summary>
    [Fact]
    public void Whoever_was_too_fast_is_still_somewhere()
    {
        var random = new Random(3);
        for (var seed = 1; seed < 200; seed++)
        {
            var world = new World(4, new[] { Bucket, Bottle, Inkwell, 0 }, 5, fastest: 7400);
            world.Wait(10100);
            for (var i = 0; i < 60; i++)
            {
                world.Go(Bia, (float)random.NextDouble() * TrainPlan.Length, (float)random.NextDouble() * TrainPlan.Width);
                world.Go(Bia, float.NaN, 0f);
                world.Now += random.Next(3) * 11;
            }
            world.Wait(5000);
            world.Go(Bia, 5f, 1f);
            world.Wait(5000);
            world.Go(Bia, 5f, 1f);
            // Only a place that is a number gets an answer.
            Assert.True(world.Do(Bia, Ask.Noise, (int)NoiseKind.Knock));
        }
    }

    private static PoseAt At(double now, float x) => new() { Ms = (uint)(now * 1000), X = x, Y = 0.05f, Z = 1f };

    /// <summary>One message from the end of time would hold somebody still for the eyes of the others, while the host follows them to a bag.</summary>
    [Theory]
    [InlineData(uint.MaxValue)]
    [InlineData(160_000u)]
    public void Nobody_is_seen_in_one_place_and_played_in_another(uint odd)
    {
        var buffer = new PoseBuffer();
        var now = 100.0;
        for (var i = 0; i < 30; i++, now += 1 / 30.0) Assert.True(buffer.Add(At(now, 1f), now));
        buffer.Add(new PoseAt { Ms = odd, X = 1f, Y = 0.05f, Z = 1f }, now);
        var x = 1f;
        for (var i = 0; i < 90; i++)
        {
            now += 1 / 30.0;
            x += 0.1f;
            Assert.True(buffer.Add(At(now, x), now));
            Assert.True(buffer.TryShow(now, 1 / 30f, out _));
        }
        buffer.TryShow(now, 1 / 30f, out var shown);
        Assert.InRange(shown.X, x - 1f, x);
    }

    [Fact]
    public void A_body_is_only_shown_where_a_body_can_be()
    {
        var buffer = new PoseBuffer();
        Assert.True(buffer.Add(At(1, 2f), 1));
        foreach (var bad in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity, 1e30f, -500f })
        {
            Assert.False(buffer.Add(new PoseAt { Ms = 2000, X = bad, Y = 0f, Z = 1f }, 2));
            Assert.False(buffer.Add(new PoseAt { Ms = 2000, X = 1f, Y = bad, Z = 1f }, 2));
            Assert.False(buffer.Add(new PoseAt { Ms = 2000, X = 1f, Y = 0f, Z = bad }, 2));
            if (!float.IsFinite(bad)) Assert.False(buffer.Add(new PoseAt { Ms = 2000, X = 1f, Y = 0f, Z = 1f, Yaw = bad }, 2));
        }
        Assert.True(buffer.TryShow(2, 1 / 60f, out var shown));
        Assert.Equal(2f, shown.X);
    }

    /// <summary>The libraries of Unity throw where .NET 10 writes a question mark, so the test asks as they do. The host would never again be able to say anything about the room.</summary>
    [Fact]
    public void No_name_stops_the_room()
    {
        var asUnity = new UTF8Encoding(false, true);
        var smile = "\U0001F600";
        foreach (var name in new[] { new string('a', 31) + smile, "ana" + smile[0], smile[1] + "ana", string.Concat(Enumerable.Repeat(smile, 40)), "a\nb\0c\u202Ed", "", new string('w', 100_000) })
        {
            var room = new RoomChoices();
            room.Take(1, name, 0, 1, true);
            var kept = room.People[1].Name;
            asUnity.GetBytes(kept);
            Assert.True(kept.Length <= RoomChoices.LongestName);
            Assert.DoesNotContain(kept, c => char.IsControl(c) || c == '\u202E');
            Assert.Equal(kept, RoomChoices.FromBytes(room.ToBytes()).People[1].Name);
        }
        var whole = new RoomChoices();
        whole.Take(1, "王小明 Constança " + smile, 0, 1, true);
        Assert.Equal("王小明 Constança " + smile, whole.People[1].Name);
    }

    /// <summary>The hands of people, and what waited while their PC hung, always pass. A thousand a second do not.</summary>
    [Fact]
    public void Only_a_changed_game_asks_too_often()
    {
        var asks = new Allowance(30, 60);
        var now = 1000.0;
        for (var i = 0; i < 60; i++) Assert.True(asks.Take(now));
        Assert.False(asks.Take(now));
        now += 2;
        for (var i = 0; i < 600; i++, now += 1 / 20.0) Assert.True(asks.Take(now));
        var passed = 0;
        for (var i = 0; i < 10_000; i++, now += 0.001) if (asks.Take(now)) passed++;
        Assert.InRange(passed, 290, 361);
    }

    [Fact]
    public void Nobody_who_walks_is_ever_nowhere()
    {
        // Doorways and the gaps between carriages too: a body with no room is not shown.
        for (var x = 0.05f; x < TrainPlan.Length; x += 0.05f)
            for (var z = 0.05f; z < TrainPlan.Width; z += 0.05f) Assert.True(TrainPlan.RoomAt(x, z) >= 0, $"({x}, {z}) is in no room");
    }
}
