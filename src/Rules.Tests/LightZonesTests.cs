using NotMyBag.Client;

namespace NotMyBag.Rules.Tests;

public class LightZonesTests
{
    private const int AllClosed = -1;

    private static IEnumerable<(int Room, float X, float Z)> Lamps => TrainPlan.Rooms.SelectMany((r, i) =>
        Enumerable.Range(0, Math.Max(1, (int)Math.Round((r.X1 - r.X0) / 4))).Select(n => (i, r.X0 + (n + 0.5f) * (r.X1 - r.X0) / Math.Max(1, (int)Math.Round((r.X1 - r.X0) / 4)), r.CentreZ)));

    [Fact]
    public void Every_room_and_the_outside_have_their_own_layer_with_a_name()
    {
        var layers = Enumerable.Range(-1, TrainPlan.Rooms.Count + 1).Select(LightZones.Of).ToList();
        Assert.Equal(13, layers.Distinct().Count());
        // Layer 0 is what Unity gives to everything.
        Assert.DoesNotContain(1u, layers);
        // URP drops a layer without a name, and says nothing.
        var names = File.ReadAllLines(RepoFiles.Path("unity/ProjectSettings/TagManager.asset")).SkipWhile(l => !l.Contains("m_RenderingLayers")).Skip(1).Select(l => l.Trim().TrimStart('-').Trim()).ToList();
        for (var i = 0; i < 32; i++) Assert.Equal(i == 0 || layers.Contains(1u << i), names[i] != "");
    }

    [Fact]
    public void The_halves_fill_the_walls_and_each_belongs_to_the_room_it_looks_at()
    {
        var faces = LightZones.WallFaces();
        static double Volume(IEnumerable<Box> boxes) => boxes.Sum(b => (double)(b.X1 - b.X0) * (b.Y1 - b.Y0) * (b.Z1 - b.Z0));
        Assert.Equal(Volume(TrainPlan.Walls()), Volume(faces.Select(f => f.Box)), 3);
        Assert.All(faces, f => Assert.Contains(TrainPlan.Walls(), w => Inside(f.Box, w)));
        foreach (var (box, room) in faces)
        {
            var alongX = box.X1 - box.X0 > box.Z1 - box.Z0;
            if (room < 0) continue;
            var r = TrainPlan.Rooms[room];
            // The half touches its room along its whole length, and no more than half a wall goes in.
            if (alongX) Assert.True(box.X0 >= r.X0 - 0.11f && box.X1 <= r.X1 + 0.11f && (Math.Abs(box.Z1 - r.Z0) < 0.06f || Math.Abs(box.Z0 - r.Z1) < 0.06f), $"{r.Name} {box.X0} {box.X1}");
            else Assert.True(box.Z0 >= r.Z0 - 0.01f && box.Z1 <= r.Z1 + 0.01f && (Math.Abs(box.X1 - r.X0) < 0.06f || Math.Abs(box.X0 - r.X1) < 0.06f), $"{r.Name} {box.Z0} {box.Z1}");
        }
        // Both sides of the wall between cabins 1 and 2.
        var x = TrainPlan.Rooms[TrainPlan.Cabin2].X0;
        Assert.Contains(faces, f => f.Room == TrainPlan.Cabin1 && Math.Abs(f.Box.X1 - x) < 0.001f);
        Assert.Contains(faces, f => f.Room == TrainPlan.Cabin2 && Math.Abs(f.Box.X0 - x) < 0.001f);

        static bool Inside(Box a, Box b) => a.X0 >= b.X0 - 0.001f && a.X1 <= b.X1 + 0.001f && a.Y0 >= b.Y0 && a.Y1 <= b.Y1 && a.Z0 >= b.Z0 - 0.001f && a.Z1 <= b.Z1 + 0.001f;
    }

    [Fact]
    public void Somebody_in_an_open_doorway_is_lit_by_both_rooms_and_behind_a_closed_door_by_one()
    {
        for (var i = 0; i < TrainPlan.Doorways.Count; i++)
        {
            var d = TrainPlan.Doorways[i];
            float x = d.X + (d.WallAlongX ? 0 : 0.4f), z = d.Z + (d.WallAlongX ? 0.4f : 0);
            Assert.Equal(LightZones.Of(d.A) | LightZones.Of(d.B), LightZones.At(x, 0, z, 0) & (LightZones.Of(d.A) | LightZones.Of(d.B)));
            Assert.Equal(LightZones.Of(TrainPlan.RoomAt(x, z)), LightZones.At(x, 0, z, AllClosed));
        }
        Assert.Equal(LightZones.Of(TrainPlan.Cabin2), LightZones.At(TrainPlan.Rooms[TrainPlan.Cabin2].CentreX, 0, TrainPlan.Rooms[TrainPlan.Cabin2].CentreZ, 0));
        Assert.Equal(LightZones.Outside, LightZones.At(5, 1, -3, 0));
        Assert.Equal(LightZones.Outside, LightZones.At(5, -1, 1, 0));
    }

    /// <summary>People who come to an open door are seen from the next room, and must not be black. A closed door still says nothing, however near.</summary>
    [Fact]
    public void Somebody_who_comes_to_an_open_door_has_the_light_of_the_next_room_too()
    {
        foreach (var d in TrainPlan.Doorways)
            foreach (var room in new[] { d.A, d.B })
                for (var away = 0.1f; away < 6f; away += 0.1f)
                    foreach (var aside in new[] { 0f, 0.6f, -1.5f })
                    {
                        var r = TrainPlan.Rooms[room];
                        var into = MathF.Sign(d.WallAlongX ? r.CentreZ - d.Z : r.CentreX - d.X);
                        float x = d.WallAlongX ? d.X + aside : d.X + into * away, z = d.WallAlongX ? d.Z + into * away : d.Z + aside;
                        if (TrainPlan.RoomAt(x, z) != room) continue;
                        var next = (LightZones.At(x, 1, z, 0, true) & LightZones.Of(d.Other(room))) != 0;
                        if (away < 2f && aside == 0f) Assert.True(next, $"black {away:F1} m from the door at {d.X} {d.Z}");
                        // What does not move only has it in the doorway itself, or it would keep it when the door closes.
                        if (away > 0.6f && TrainPlan.Doorways.Count(o => o.A == room && o.B == d.Other(room) || o.B == room && o.A == d.Other(room)) == 1) Assert.Equal(0u, LightZones.At(x, 1, z, 0) & LightZones.Of(d.Other(room)));
                        Assert.Equal(LightZones.Of(room), LightZones.At(x, 1, z, AllClosed, true));
                    }
    }

    [Fact]
    public void Light_reaches_only_through_open_doors()
    {
        for (var room = 0; room < TrainPlan.Rooms.Count; room++) Assert.Equal(0u, LightZones.Reach(room, AllClosed & ~Arches) & ~(LightZones.Of(room) | ArchesOf(room)));
        var fromFront = LightZones.Reach(TrainPlan.CorridorA, 0);
        Assert.NotEqual(0u, fromFront & LightZones.Of(TrainPlan.CorridorB));
        Assert.Equal(0u, fromFront & LightZones.Of(TrainPlan.CorridorC));
        Assert.Equal(0u, fromFront & LightZones.Outside);
    }

    private static int Arches => Enumerable.Range(0, TrainPlan.Doorways.Count).Where(i => !TrainPlan.Doorways[i].HasDoor).Aggregate(0, (bits, i) => bits | 1 << i);
    private static uint ArchesOf(int room) => TrainPlan.Doorways.Where(d => !d.HasDoor && (d.A == room || d.B == room)).Aggregate(0u, (bits, d) => bits | LightZones.Of(d.Other(room)));

    [Fact]
    public void Never_more_shadows_than_the_limit_with_somebody_running_and_doors_at_random()
    {
        var random = new Random(3);
        var picker = new ShadowPicker(Lamps);
        Assert.Equal(21, Lamps.Count());
        int doors = 0, most = 0;
        for (var i = 0; i < 40000; i++)
        {
            // Along the corridors and back, and now and then somewhere else at once, as when the trial begins.
            var x = Math.Abs(i * 0.09f % (2 * TrainPlan.Length) - TrainPlan.Length);
            var z = i % 700 < 20 ? 4f : 1f;
            if (i % 50 == 0) doors ^= 1 << random.Next(TrainPlan.Doorways.Count);
            picker.Step(Math.Min(x, TrainPlan.Length - 0.1f), z, doors, LightZones.MaxShadows, 1 / 60f);
            Assert.True(picker.Count <= LightZones.MaxShadows);
            most = Math.Max(most, picker.Count);
        }
        Assert.Equal(LightZones.MaxShadows, most);
    }

    [Fact]
    public void Shadows_go_to_the_lamps_nearest_through_open_doors()
    {
        var lamps = Lamps.ToList();
        var picker = new ShadowPicker(lamps);
        var cabin = TrainPlan.Rooms[TrainPlan.Cabin2];
        void Settle(int doors, int limit = LightZones.MaxShadows) { for (var i = 0; i < 100; i++) picker.Step(cabin.CentreX, cabin.CentreZ, doors, limit, 1 / 60f); }
        Settle(AllClosed);
        // Shut in: only the lamp of this cabin can be seen.
        Assert.Equal(new[] { TrainPlan.Cabin2 }, Enumerable.Range(0, lamps.Count).Where(i => picker.Strength(i) > 0).Select(i => lamps[i].Room));
        Settle(0);
        var lit = Enumerable.Range(0, lamps.Count).Where(i => picker.Strength(i) == 1).ToList();
        Assert.Equal(6, lit.Count);
        Assert.Contains(lit, i => lamps[i].Room == TrainPlan.Cabin1);
        Assert.Contains(lit, i => lamps[i].Room == TrainPlan.CorridorA);
        Assert.DoesNotContain(lit, i => lamps[i].Room >= TrainPlan.Restaurant);
        Assert.True(picker.Distance(0) > 3f);
        Settle(0, 0);
        Assert.Equal(0, picker.Count);
    }

    [Fact]
    public void A_shadow_takes_three_tenths_of_a_second_to_come_and_to_go()
    {
        var picker = new ShadowPicker(Lamps);
        var cabin = TrainPlan.Rooms[TrainPlan.Cabin2];
        for (var i = 0; i < 9; i++) picker.Step(cabin.CentreX, cabin.CentreZ, AllClosed, 1, 1 / 60f);
        Assert.Equal(0.5f, Enumerable.Range(0, 21).Max(picker.Strength), 2);
        for (var i = 0; i < 9; i++) picker.Step(cabin.CentreX, cabin.CentreZ, AllClosed, 1, 1 / 60f);
        Assert.Equal(1f, Enumerable.Range(0, 21).Max(picker.Strength), 2);
    }
}
