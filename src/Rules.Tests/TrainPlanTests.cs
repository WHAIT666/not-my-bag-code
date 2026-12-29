using NotMyBag.Client;

namespace NotMyBag.Rules.Tests;

public class TrainPlanTests
{
    [Fact]
    public void Sight_goes_through_open_doorways_and_through_nothing_else()
    {
        const float corridor = 1f, inside = 3.8f;
        for (var d = 0; d < TrainPlan.Doorways.Count; d++)
        {
            var door = TrainPlan.Doorways[d];
            var (dx, dz) = door.WallAlongX ? (0f, 1f) : (1f, 0f);
            // Straight through it, from both sides, and not when it is closed.
            Assert.True(TrainPlan.Sees(door.X - dx, door.Z - dz, door.X + dx, door.Z + dz, 0));
            Assert.True(TrainPlan.Sees(door.X + dx, door.Z + dz, door.X - dx, door.Z - dz, 0));
            if (!door.HasDoor) continue;
            Assert.False(TrainPlan.Sees(door.X - dx, door.Z - dz, door.X + dx, door.Z + dz, 1 << d));
            Assert.False(TrainPlan.MaySee(door.X - dx, door.Z - dz, door.X + dx, door.Z + dz, 1 << d));
        }
        foreach (var bags in TrainPlan.BagRooms)
        {
            var room = TrainPlan.Rooms[bags];
            // The wall of the corridor, one step from the corner. With room to spare it is still a wall.
            Assert.False(TrainPlan.MaySee(room.X0 + 0.4f, corridor, room.X0 + 0.4f, 2.6f, 0));
        }
        // From the first cabin to the luggage, 21 m away: only somebody in line with every door between them.
        var (one, luggage) = (TrainPlan.Rooms[TrainPlan.Cabin1], TrainPlan.Rooms[TrainPlan.Luggage]);
        Assert.False(TrainPlan.MaySee(one.CentreX, 2.4f, luggage.CentreX, TrainPlan.Width - 0.9f, 0));
        Assert.True(TrainPlan.Sees(one.CentreX, inside, luggage.CentreX, inside, 0));
        // Along the whole corridor.
        Assert.True(TrainPlan.Sees(0.5f, corridor, TrainPlan.Length - 0.5f, corridor, 0));
    }

    [Fact]
    public void Nothing_that_is_seen_is_left_out_of_what_may_be_seen()
    {
        var random = new Random(3);
        for (var i = 0; i < 20000; i++)
        {
            var (x, z) = (random.NextSingle() * TrainPlan.Length, random.NextSingle() * TrainPlan.Width);
            var (x2, z2) = (random.NextSingle() * TrainPlan.Length, random.NextSingle() * TrainPlan.Width);
            var closed = random.Next(1 << TrainPlan.Doorways.Count);
            if (TrainPlan.Sees(x, z, x2, z2, closed)) Assert.True(TrainPlan.MaySee(x, z, x2, z2, closed));
            // And never past the doors that are closed all around.
            else if (TrainPlan.MaySee(x, z, x2, z2, closed) && TrainPlan.RoomAt(x, z) >= 0 && TrainPlan.RoomAt(x2, z2) >= 0)
                Assert.True((TrainPlan.OpenTo(TrainPlan.RoomAt(x, z), closed) >> TrainPlan.RoomAt(x2, z2) & 1) != 0);
        }
    }

    private const float Step = 0.05f, PlayerRadius = 0.25f;

    [Fact]
    public void Rooms_have_the_sizes_of_the_mechanics_document()
    {
        Assert.Equal(new[] { "11,0x2,0", "3,7x3,6", "3,7x3,6", "3,7x3,6", "1,2x2,0", "7,5x3,6", "4,7x3,6", "11,0x2,0", "1,2x2,0", "6,1x3,6", "6,1x3,6", "11,0x2,0" },
            TrainPlan.Rooms.Select(r => FormattableString.Invariant($"{r.X1 - r.X0:F1}x{r.Z1 - r.Z0:F1}").Replace('.', ',')));
    }

    [Fact]
    public void The_names_in_the_code_are_the_rooms_of_the_train()
    {
        Assert.Equal(new[] { "corridor_front", "one", "two", "three", "passage", "restaurant", "luggage", "corridor_middle", "passage", "mail", "bunks", "corridor_back" }, TrainPlan.Rooms.Select(r => r.Name.Replace("geral.room_", "")));
        Assert.Equal(new[] { TrainPlan.Cabin1, TrainPlan.Cabin2, TrainPlan.Cabin3, TrainPlan.Luggage, TrainPlan.MailRoom, TrainPlan.Bunks }, TrainPlan.BagRooms);
        Assert.Equal("geral.room_restaurant", TrainPlan.Rooms[TrainPlan.Restaurant].Name);
        Assert.Equal(35.4f, TrainPlan.Length, 3);
        Assert.Equal(17, TrainPlan.Doorways.Count);
    }

    /// <summary>TwoCars.txt was written by the code that had the train of 26 December 2026 by hand.</summary>
    [Fact]
    public void The_first_two_carriages_are_the_train_from_before_there_were_pieces()
    {
        var train = new TrainLayout(TrainPlan.Cabins, TrainPlan.Dining);
        var got = train.Rooms.Select(r => FormattableString.Invariant($"room {r.X0:F3} {r.Z0:F3} {r.X1:F3} {r.Z1:F3}"))
            .Concat(train.Doorways.Select(d => FormattableString.Invariant($"door {d.A} {d.B} {d.X:F3} {d.Z:F3} {d.WallAlongX} {d.HasDoor}")))
            .Concat(train.Walls().Select(b => FormattableString.Invariant($"wall {b.X0:F3} {b.Y0:F3} {b.Z0:F3} {b.X1:F3} {b.Y1:F3} {b.Z1:F3}")).Order(StringComparer.Ordinal));
        Assert.Equal(File.ReadAllLines(RepoFiles.Path("src/Rules.Tests/TwoCars.txt")), got);
    }

    [Fact]
    public void Bags_the_counter_and_the_places_to_serve_are_reachable_and_apart()
    {
        foreach (var room in TrainPlan.BagRooms)
        {
            var bags = new[] { TrainPlan.BagPlace(room, 0), TrainPlan.BagPlace(room, 1) };
            var service = Enum.GetValues<BellKind>().Select(kind => TrainPlan.ServicePlace(room, kind)).ToList();
            foreach (var (x, z) in bags.Concat(service)) Assert.Equal(room, TrainPlan.RoomAt(x, z));
            foreach (var (x, z) in service)
            {
                Assert.All(bags, b => Assert.True(MathF.Sqrt((b.X - x) * (b.X - x) + (b.Z - z) * (b.Z - z)) > 1.5f));
                Assert.All(TrainPlan.Walls().Where(w => w.Y0 < 1.7f), w => Assert.True(Distance(w, x, z) >= PlayerRadius));
                Assert.All(TrainPlan.Doorways, d => Assert.True(MathF.Sqrt((d.X - x) * (d.X - x) + (d.Z - z) * (d.Z - z)) > 0.9f));
            }
        }
        Assert.Equal(TrainPlan.Restaurant, TrainPlan.RoomAt(TrainPlan.Counter.X, TrainPlan.Counter.Z));
    }

    [Fact]
    public void Rooms_fill_the_train_without_overlapping()
    {
        for (var x = Step / 2; x < TrainPlan.Length; x += Step)
            for (var z = Step / 2; z < TrainPlan.Width; z += Step)
                Assert.Single(TrainPlan.Rooms, r => r.Contains(x, z));
    }

    [Fact]
    public void Every_room_but_the_passage_has_a_window()
    {
        var glass = TrainPlan.Walls().Where(w => w.Y0 == TrainLayout.WindowTop).Select(w => ((w.X0 + w.X1) / 2, w.Z0 < 0 ? 0.1f : TrainPlan.Width - 0.1f)).ToList();
        var rooms = glass.Select(w => TrainPlan.RoomAt(w.Item1, w.Item2)).ToList();
        Assert.Equal(Enumerable.Range(0, 12).Where(r => r != TrainPlan.PassageA && r != TrainPlan.PassageB), rooms.Distinct().Order());
        Assert.Equal(24, rooms.Count);
    }

    [Fact]
    public void Every_doorway_joins_its_two_rooms()
    {
        foreach (var d in TrainPlan.Doorways)
        {
            var (dx, dz) = d.WallAlongX ? (0f, 0.2f) : (0.2f, 0f);
            var sides = new[] { TrainPlan.RoomAt(d.X - dx, d.Z - dz), TrainPlan.RoomAt(d.X + dx, d.Z + dz) };
            Assert.Equal(new[] { d.A, d.B }.Order(), sides.Order());
        }
    }

    [Fact]
    public void A_player_reaches_every_room_and_never_leaves_the_train() =>
        Assert.Equal(Enumerable.Range(0, TrainPlan.Rooms.Count), Reached(-1));

    /// <summary>The reason for this map: nobody can trap a player by standing in one doorway.</summary>
    [Fact]
    public void Blocking_any_one_doorway_leaves_every_room_reachable()
    {
        for (var blocked = 0; blocked < TrainPlan.Doorways.Count; blocked++)
            Assert.Equal(Enumerable.Range(0, TrainPlan.Rooms.Count), Reached(blocked));
    }

    [Fact]
    public void Routes_go_through_connected_rooms()
    {
        for (var from = 0; from < TrainPlan.Rooms.Count; from++)
            for (var to = 0; to < TrainPlan.Rooms.Count; to++)
            {
                var room = from;
                foreach (var d in TrainPlan.Route(from, to))
                {
                    Assert.Contains(room, new[] { TrainPlan.Doorways[d].A, TrainPlan.Doorways[d].B });
                    room = TrainPlan.Doorways[d].Other(room);
                }
                Assert.Equal(to, room);
            }
    }

    // Walks a grid with a round player, starting in the first cabin. -1 in the result means outside the train.
    private static IEnumerable<int> Reached(int blocked)
    {
        var walls = TrainPlan.Walls().Where(w => w.Y0 < 1.7f).ToList();
        if (blocked >= 0)
        {
            var d = TrainPlan.Doorways[blocked];
            walls.Add(new Box(d.X - 0.45f, 0, d.Z - 0.45f, d.X + 0.45f, 2, d.Z + 0.45f));
        }
        var start = TrainPlan.Rooms[TrainPlan.Cabin1];
        var first = ((int)(start.CentreX / Step), (int)(start.CentreZ / Step));
        var seen = new HashSet<(int, int)> { first };
        var queue = new Queue<(int X, int Z)>(seen);
        var rooms = new HashSet<int>();
        while (queue.TryDequeue(out var at))
        {
            var room = TrainPlan.RoomAt(at.X * Step, at.Z * Step);
            rooms.Add(room);
            if (room < 0) continue;
            foreach (var next in new[] { (at.X + 1, at.Z), (at.X - 1, at.Z), (at.X, at.Z + 1), (at.X, at.Z - 1) })
                if (!seen.Contains(next) && walls.All(w => Distance(w, next.Item1 * Step, next.Item2 * Step) >= PlayerRadius) && seen.Add(next)) queue.Enqueue(next);
        }
        return rooms.Order();
    }

    private static float Distance(Box w, float x, float z)
    {
        var dx = Math.Max(Math.Max(w.X0 - x, x - w.X1), 0);
        var dz = Math.Max(Math.Max(w.Z0 - z, z - w.Z1), 0);
        return MathF.Sqrt(dx * dx + dz * dz);
    }
}
