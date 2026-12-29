using NotMyBag.Client;
using static NotMyBag.Client.TrainDressing;

namespace NotMyBag.Rules.Tests;

/// <summary>The pieces of art/comboio.py against the walls of a plan: everything covered, from both sides, and no way in blocked.</summary>
public class TrainDressingTests
{
    private const float Deep = 0.1f, Step = 0.05f;

    private static readonly TrainLayout Other = new(new CarPiece("Corredor novo", ("Capela", 0.5f, true), ("Cinema", 0.3f, false), ("Bar", 0.2f, true)), TrainPlan.Mail, TrainPlan.Cabins, TrainPlan.Dining);

    public static TheoryData<string> Trains => new() { "played", "other" };

    private static (IReadOnlyList<Room> Rooms, IReadOnlyList<Doorway> Doors, IReadOnlyList<Box> Walls, IReadOnlyList<Dressing> Pieces) Of(string train)
    {
        if (train == "played") return (TrainPlan.Rooms, TrainPlan.Doorways, TrainPlan.Walls(), All);
        return (Other.Rooms, Other.Doorways, Other.Walls(), For(Other.Rooms, Other.Doorways, Other.Walls(), Array.Empty<Box>()));
    }

    /// <summary>Which way a piece looks, and which way it goes from its origin.</summary>
    private static (float X, float Z, float RightX, float RightZ) Ways(Dressing d) => d.Yaw switch { 0f => (0, 1, -1, 0), 90f => (1, 0, 0, 1), 180f => (0, -1, 1, 0), _ => (-1, 0, 0, -1) };

    [Theory, MemberData(nameof(Trains))]
    public void Every_piece_belongs_to_the_room_that_it_looks_at(string train)
    {
        var (rooms, _, _, pieces) = Of(train);
        Assert.All(pieces.Where(p => p.Role != Role.Door), p =>
        {
            var (x, z, rightX, rightZ) = Ways(p);
            // Half a module to the right, or it would be on the edge.
            var side = p.Model.StartsWith("wainscot") || p.Model.StartsWith("upper") || p.Model.StartsWith("header") || p.Model == "cornice" ? Module / 2 * p.AlongX : 0;
            Assert.True(rooms[p.Room].Contains(p.X + x * 0.02f + rightX * side, p.Z + z * 0.02f + rightZ * side), $"{p.Model} at {p.X:F2} {p.Z:F2} is not in {rooms[p.Room].Name}");
        });
    }

    /// <summary>Every bit of wall that somebody in a room can see has its pieces, and never two on top of each other.</summary>
    [Theory, MemberData(nameof(Trains))]
    public void Walls_are_covered_from_both_sides(string train)
    {
        var (rooms, _, walls, pieces) = Of(train);
        foreach (var face in Faces(rooms, walls).Where(f => rooms[f.Room].X1 - rooms[f.Room].X0 > 1.5f))
            for (var at = face.From + Step / 2; at < face.To; at += Step)
            {
                int Count(string start) => pieces.Count(p => p.Room == face.Room && p.Yaw == face.Yaw && p.Model.StartsWith(start) && Math.Abs((face.AlongX ? p.Z : p.X) - face.Line) < 0.001f && Spans(p, face, at));
                if (face.Bottom == 0) Assert.Equal(1, Count("wainscot"));
                if (face.Top == TrainPlan.CeilingHeight) Assert.Equal(1, Count("cornice"));
                if (face.Bottom == 0 && face.Top == TrainPlan.CeilingHeight) Assert.Equal(1, Count("upper"));
                if (face.Bottom == TrainLayout.WindowTop) Assert.Equal(1, Count("header"));
            }
    }

    private static bool Spans(Dressing p, Face face, float at)
    {
        var (_, _, rightX, rightZ) = Ways(p);
        float from = face.AlongX ? p.X : p.Z, to = from + (face.AlongX ? rightX : rightZ) * Module * p.AlongX;
        return at > Math.Min(from, to) && at < Math.Max(from, to);
    }

    [Theory, MemberData(nameof(Trains))]
    public void Every_wall_between_two_rooms_is_seen_by_both(string train)
    {
        var (rooms, doors, walls, pieces) = Of(train);
        foreach (var d in doors)
        {
            var frames = pieces.Where(p => p.Model is "door_frame_room" or "door_frame_plain" or "arch_frame" && Math.Abs(p.X - d.X) < 0.06f && Math.Abs(p.Z - d.Z) < 0.06f).ToList();
            Assert.Equal(new[] { d.A, d.B }.Order(), frames.Select(f => f.Room).Order());
        }
        Assert.Equal(doors.Count(d => d.HasDoor), pieces.Count(p => p.Role == Role.Door));
        Assert.Equal(walls.Count(w => w.Y0 == TrainLayout.WindowTop), pieces.Count(p => p.Model == "window_frame"));
        Assert.All(Enumerable.Range(0, rooms.Count), r => Assert.Contains(pieces, p => p.Room == r && p.Role == Role.Lamp));
    }

    /// <summary>A piece of wall may lean 10 cm into the room, but nothing may stand in a doorway.</summary>
    [Theory, MemberData(nameof(Trains))]
    public void Nothing_stands_in_a_doorway_or_in_front_of_a_window(string train)
    {
        var (rooms, doors, walls, pieces) = Of(train);
        foreach (var p in pieces.Where(p => p.Model.StartsWith("wainscot") || p.Model.StartsWith("upper") || p.Model == "wall_lamp"))
        {
            var (_, _, rightX, rightZ) = Ways(p);
            var wide = p.Model == "wall_lamp" ? 0.05f : Module * p.AlongX;
            float x = p.X + rightX * wide / 2, z = p.Z + rightZ * wide / 2, half = wide / 2 - 0.001f;
            Assert.All(doors, d =>
            {
                float along = d.WallAlongX ? x - d.X : z - d.Z, across = d.WallAlongX ? z - d.Z : x - d.X;
                var turned = d.WallAlongX == (rightX != 0);
                Assert.False(Math.Abs(across) < Deep && turned && Math.Abs(along) < TrainPlan.DoorWidth / 2 + half, $"{p.Model} at {x:F2} {z:F2} is in the doorway at {d.X:F2} {d.Z:F2}");
            });
            if (p.Model.StartsWith("wainscot")) continue;
            Assert.All(walls.Where(w => w.Y0 == TrainLayout.WindowTop), w =>
                Assert.False(z > w.Z0 - Deep && z < w.Z1 + Deep && x + half > w.X0 && x - half < w.X1, $"{p.Model} at {x:F2} {z:F2} covers a window"));
        }
    }

    [Fact]
    public void Wall_lamps_keep_away_from_furniture() => Assert.All(All.Where(p => p.Model == "wall_lamp"), p =>
        Assert.DoesNotContain(Furnishing.All, f => f.Box.X0 < p.X + 0.2f && f.Box.X1 > p.X - 0.2f && f.Box.Z0 < p.Z + 0.2f && f.Box.Z1 > p.Z - 0.2f && f.Box.Y1 > p.Y - 0.1f && f.Box.Y0 < p.Y + 0.2f));

    [Fact]
    public void Every_room_of_the_train_has_a_look_of_its_own()
    {
        var walls = TrainPlan.Rooms.Where(r => r.Z0 > 0).Select(r => LookOf(r).Materials["room_wall"]).ToList();
        Assert.Equal(7, walls.Distinct().Count());
    }

    [Fact]
    public void Floors_and_ceilings_fill_the_room()
    {
        for (var i = 0; i < TrainPlan.Rooms.Count; i++)
        {
            if (TrainPlan.Rooms[i].X1 - TrainPlan.Rooms[i].X0 < 1.5f) continue;
            var inside = Inside(TrainPlan.Rooms, i);
            var tiles = All.Where(p => p.Room == i && p.Model.StartsWith("floor"));
            Assert.Equal((inside.X1 - inside.X0) * (inside.Z1 - inside.Z0), tiles.Sum(t => t.AlongX * t.AlongZ * Tile * Tile), 0.01f);
        }
    }
}
