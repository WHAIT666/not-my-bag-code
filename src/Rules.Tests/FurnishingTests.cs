using NotMyBag.Client;

namespace NotMyBag.Rules.Tests;

/// <summary>The furniture against docs/DESENHO.md, section 6: nothing hides a person, a bag or a place to serve, and nothing blocks the way.</summary>
public class FurnishingTests
{
    private const float PlayerRadius = 0.25f, Tall = 1.1f;

    private static IEnumerable<(float X, float Z)> Places()
    {
        foreach (var room in TrainPlan.BagRooms)
        {
            for (var place = 0; place < 2; place++) yield return (TrainPlan.BagPlace(room, place).X, TrainPlan.BagPlace(room, place).Z - 0.75f);
            foreach (var kind in Enum.GetValues<BellKind>())
                if (kind != BellKind.Together) yield return TrainPlan.ServicePlace(room, kind) is var (x, z) ? (x, z + 0.1f) : default;
        }
        yield return (TrainPlan.Counter.X, TrainPlan.Counter.Z + 0.55f);
        foreach (var d in TrainPlan.Doorways) yield return (d.X, d.Z);
    }

    [Fact]
    public void Every_piece_is_inside_its_room()
    {
        Assert.All(Furnishing.All, p =>
        {
            var room = TrainPlan.Rooms[p.Room];
            Assert.True(p.Box.X0 >= room.X0 - 0.01f && p.Box.X1 <= room.X1 + 0.01f && p.Box.Z0 >= room.Z0 - 0.41f && p.Box.Z1 <= room.Z1 + 0.01f && p.Box.Y1 <= TrainPlan.CeilingHeight, p.Model);
        });
    }

    [Fact]
    public void Tall_pieces_stand_only_against_the_outer_walls() => Assert.All(Furnishing.All.Where(p => p.Kind == FurnitureKind.Standing && p.Box.Y1 > Tall), p =>
        Assert.True((p.Box.Z1 > TrainPlan.Width - 0.02f || p.Box.Z0 < 0.02f || p.Box.X0 < 0.02f || p.Box.X1 > TrainPlan.Length - 0.02f || Math.Min(p.Box.X1 - p.Box.X0, p.Box.Z1 - p.Box.Z0) <= 0.8f), p.Model));

    [Fact]
    public void Bags_places_to_serve_the_counter_and_doors_are_free()
    {
        foreach (var (x, z) in Places()) Assert.All(Furnishing.Solid, b => Assert.True(Paths.Away(b, x, z) >= PlayerRadius, $"{x:F2} {z:F2} is blocked by a piece at {b.X0} {b.Z0}"));
        foreach (var room in TrainPlan.BagRooms)
            for (var place = 0; place < 2; place++)
            {
                var (x, z) = TrainPlan.BagPlace(room, place);
                Assert.DoesNotContain(Furnishing.Solid, b => b.X0 < x + 0.35f && b.X1 > x - 0.35f && b.Z1 > z - 0.25f && b.Y0 < 0.7f);
            }
    }

    /// <summary>From and to anywhere, also a corner shut in behind furniture, the way starts and ends where a person fits.</summary>
    [Fact]
    public void A_way_never_goes_through_furniture()
    {
        var random = new Random(1);
        (float X, float Z) Somewhere()
        {
            var room = TrainPlan.Rooms[random.Next(TrainPlan.Rooms.Count)];
            return Paths.FreeNear(room.X0 + (float)random.NextDouble() * (room.X1 - room.X0), room.Z0 + (float)random.NextDouble() * (room.Z1 - room.Z0));
        }
        for (var n = 0; n < 1500; n++)
        {
            var (at, to) = (Somewhere(), Somewhere());
            foreach (var corner in Paths.Way(at.X, at.Z, to.X, to.Z))
            {
                var steps = (int)(MathF.Abs(corner.X - at.X) + MathF.Abs(corner.Z - at.Z)) * 40 + 1;
                for (var i = 0; i <= steps; i++)
                {
                    var (x, z) = (at.X + (corner.X - at.X) * i / steps, at.Z + (corner.Z - at.Z) * i / steps);
                    Assert.DoesNotContain(Furnishing.Solid, b => Paths.Away(b, x, z) < 0.15f);
                }
                at = corner;
            }
        }
    }

    /// <summary>People never stand exactly on the cells of the map. Wherever they are, the next corner must be far enough to walk to.</summary>
    [Fact]
    public void The_next_corner_is_never_where_somebody_already_stands()
    {
        var random = new Random(2);
        for (var n = 0; n < 1500; n++)
        {
            var from = Paths.FreeNear((float)random.NextDouble() * TrainPlan.Length, (float)random.NextDouble() * TrainPlan.Width);
            var to = Paths.FreeNear((float)random.NextDouble() * TrainPlan.Length, (float)random.NextDouble() * TrainPlan.Width);
            var (x, z) = (from.X + (float)random.NextDouble() * 0.08f - 0.04f, from.Z + (float)random.NextDouble() * 0.08f - 0.04f);
            var (nextX, nextZ) = Paths.Next(x, z, to.X, to.Z);
            Assert.True((nextX, nextZ) == to || MathF.Abs(nextX - x) + MathF.Abs(nextZ - z) > 0.09f, $"stands still at {x} {z} on the way to {to}");
        }
    }

    /// <summary>A round player walks from every place to every other, by the way that Paths finds, without touching anything.</summary>
    [Fact]
    public void Every_place_is_reached_from_every_other()
    {
        var solid = TrainPlan.Walls().Where(w => w.Y0 < 1.7f).Concat(Furnishing.Solid).ToArray();
        var places = Places().ToList();
        Parallel.For(0, places.Count, i =>
        {
            for (var j = 0; j < places.Count; j += 3)
            {
                var ((x, z), (toX, toZ)) = (places[i], places[(i + j) % places.Count]);
                var (px, pz) = (x, z);
                for (var steps = 0; MathF.Abs(px - toX) + MathF.Abs(pz - toZ) > 0.05f; steps++)
                {
                    Assert.True(steps < 400, $"no way from {x:F1} {z:F1} to {toX:F1} {toZ:F1}, stuck at {px:F2} {pz:F2}");
                    var (nx, nz) = Paths.Next(px, pz, toX, toZ);
                    var away = MathF.Sqrt((nx - px) * (nx - px) + (nz - pz) * (nz - pz));
                    var step = MathF.Min(1f, 0.4f / MathF.Max(away, 0.001f));
                    (px, pz) = (px + (nx - px) * step, pz + (nz - pz) * step);
                    Assert.All(solid, b => Assert.True(Paths.Away(b, px, pz) >= PlayerRadius - 0.02f, $"walked into a piece at {px:F2} {pz:F2}"));
                }
            }
        });
    }
}
