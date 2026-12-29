#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace NotMyBag.Client
{
    /// <summary>The way around walls and furniture, for bots and checks. People never need it. Doors count as open.</summary>
    public static class Paths
    {
        private const float Cell = 0.1f, Clearance = Radius + 0.05f, Radius = 0.25f;
        private static readonly int Wide = (int)(TrainPlan.Length / Cell) + 1, Deep = (int)(TrainPlan.Width / Cell) + 1;
        private static readonly Lazy<bool[]> Free = new Lazy<bool[]>(Map);

        /// <summary>Works out the map now, on whatever thread this is, so that the first passenger who walks does not stop the picture for it.</summary>
        public static void Prepare() => _ = Free.Value;

        private static bool[] Map()
        {
            var solid = TrainPlan.Walls().Where(w => w.Y0 < 1.7f).Concat(Furnishing.Solid).ToArray();
            var free = new bool[Wide * Deep];
            for (var i = 0; i < free.Length; i++) free[i] = solid.All(b => Away(b, i % Wide * Cell, i / Wide * Cell) >= Clearance);
            // Only what can be reached from the corridor. A free spot shut in behind furniture has no way to it.
            var reached = new bool[free.Length];
            var open = new Stack<int>();
            open.Push((int)(TrainPlan.CorridorWidth / 2 / Cell) * Wide + (int)(2f / Cell));
            while (open.Count > 0)
            {
                var at = open.Pop();
                if (at < 0 || at >= free.Length || !free[at] || reached[at]) continue;
                reached[at] = true;
                if (at % Wide > 0) open.Push(at - 1);
                if (at % Wide < Wide - 1) open.Push(at + 1);
                open.Push(at - Wide);
                open.Push(at + Wide);
            }
            return reached;
        }

        /// <summary>From a place to the nearest point of a box.</summary>
        public static float Away(Box b, float x, float z)
        {
            var dx = Math.Max(Math.Max(b.X0 - x, x - b.X1), 0);
            var dz = Math.Max(Math.Max(b.Z0 - z, z - b.Z1), 0);
            return MathF.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>The next place to walk straight to. The goal itself when nothing is in between, or when there is no way.</summary>
        public static (float X, float Z) Next(float x, float z, float toX, float toZ)
        {
            if (IsClear(x, z, toX, toZ)) return (toX, toZ);
            // The first corner can be where they already stand, and whoever walks to it would stop there for ever.
            foreach (var (cornerX, cornerZ) in Way(x, z, toX, toZ))
                if (MathF.Abs(cornerX - x) + MathF.Abs(cornerZ - z) > Cell) return (cornerX, cornerZ);
            return (toX, toZ);
        }

        /// <summary>The corners of the way, the goal included.</summary>
        public static List<(float X, float Z)> Way(float x, float z, float toX, float toZ)
        {
            var way = new List<(float, float)>();
            if (!IsClear(x, z, toX, toZ) && Cells(Nearest(x, z), Nearest(toX, toZ)) is { Count: > 0 } cells)
            {
                for (var at = 0; at < cells.Count;)
                {
                    // The furthest cell in a straight line from here. The first may be in a tight corner, where nothing is in a clear line.
                    var best = at;
                    for (var i = at; i < cells.Count && (i == at || IsClear(x, z, cells[i] % Wide * Cell, cells[i] / Wide * Cell)); i++) best = i;
                    (x, z) = (cells[best] % Wide * Cell, cells[best] / Wide * Cell);
                    way.Add((x, z));
                    at = best + 1;
                }
            }
            way.Add((toX, toZ));
            return way;
        }

        // The cells from one to the other, or none. Searched backwards, so that the links lead forwards.
        private static List<int> Cells(int from, int goal)
        {
            var size = Wide * Deep;
            var cost = new float[size];
            var next = new int[size];
            Array.Fill(cost, float.MaxValue);
            cost[goal] = 0f;
            next[goal] = goal;
            var open = new SortedSet<(float Guess, int Cell)> { (0f, goal) };
            while (open.Count > 0)
            {
                var top = open.Min;
                open.Remove(top);
                var at = top.Cell;
                if (at == from) break;
                for (var d = 0; d < 9; d++)
                {
                    int dx = d % 3 - 1, dz = d / 3 - 1, nx = at % Wide + dx, nz = at / Wide + dz;
                    var cell = nz * Wide + nx;
                    if (d == 4 || nx < 0 || nz < 0 || nx >= Wide || nz >= Deep || !Free.Value[cell]) continue;
                    var so = cost[at] + (dx != 0 && dz != 0 ? 1.414f : 1f);
                    if (cost[cell] <= so) continue;
                    (cost[cell], next[cell]) = (so, at);
                    int ax = Math.Abs(nx - from % Wide), az = Math.Abs(nz - from / Wide);
                    open.Add((so + Math.Max(ax, az) + 0.414f * Math.Min(ax, az), cell));
                }
            }
            var cells = new List<int>();
            if (cost[from] == float.MaxValue) return cells;
            for (var cell = from; ; cell = next[cell])
            {
                cells.Add(cell);
                if (cell == goal) return cells;
            }
        }

        /// <summary>The nearest place where a person fits.</summary>
        public static (float X, float Z) FreeNear(float x, float z)
        {
            var cell = Nearest(x, z);
            return (cell % Wide * Cell, cell / Wide * Cell);
        }

        private static bool IsClear(float x, float z, float toX, float toZ)
        {
            var steps = (int)(MathF.Sqrt((toX - x) * (toX - x) + (toZ - z) * (toZ - z)) / (Cell / 2)) + 1;
            for (var i = 1; i <= steps; i++)
            {
                int cx = (int)MathF.Round((x + (toX - x) * i / steps) / Cell), cz = (int)MathF.Round((z + (toZ - z) * i / steps) / Cell);
                if (cx < 0 || cz < 0 || cx >= Wide || cz >= Deep || !Free.Value[cz * Wide + cx]) return false;
            }
            return true;
        }

        private static int Nearest(float x, float z)
        {
            int cx = Math.Clamp((int)MathF.Round(x / Cell), 0, Wide - 1), cz = Math.Clamp((int)MathF.Round(z / Cell), 0, Deep - 1);
            // Wider and wider, because a corner behind furniture can be more than a metre from where a person fits.
            for (var reach = 8; ; reach *= 2)
            {
                var best = -1;
                var least = float.MaxValue;
                for (var nz = Math.Max(0, cz - reach); nz <= Math.Min(Deep - 1, cz + reach); nz++)
                    for (var nx = Math.Max(0, cx - reach); nx <= Math.Min(Wide - 1, cx + reach); nx++)
                    {
                        var away = (nx * Cell - x) * (nx * Cell - x) + (nz * Cell - z) * (nz * Cell - z);
                        if (away < least && Free.Value[nz * Wide + nx]) (least, best) = (away, nz * Wide + nx);
                    }
                if (best >= 0) return best;
            }
        }
    }
}
