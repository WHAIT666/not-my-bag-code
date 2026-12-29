#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace NotMyBag.Client
{
    /// <summary>
    /// Which lamps light what. Each room has a rendering layer, and so has the night outside, and a lamp lights only the layer of its room.
    /// So walls stop the light even without shadows. The layers need their names in TagManager.asset, or URP ignores them.
    /// </summary>
    public static class LightZones
    {
        public const int MaxShadows = 6;
        private const float NearDoorway = 0.5f, Skin = 0.01f;
        // Somebody who comes to a door has the lamp of their room behind them, and whoever looks from the next room would see them black. So
        // the lamps of the next room reach people this far in, where the light that comes through an open door spreads.
        private const float Coming = 2.2f, Spread = 0.35f;

        // Layer 0 is what Unity gives to everything. No light of ours uses it, so whatever was left without a room shows up black.
        public static uint Outside => Of(TrainPlan.Rooms.Count);
        /// <summary>The outside, for a room of -1.</summary>
        public static uint Of(int room) => room < 0 ? Outside : 2u << room;

        /// <summary>The layers of something at this place. In an open doorway, those of both rooms.</summary>
        /// <param name="closedDoors">One bit per doorway. Nothing passes those: light must never tell of a room that is shut.</param>
        /// <param name="moves">For people and what they carry. What stays in its place would keep the light of the next room when the door closes.</param>
        public static uint At(float x, float y, float z, int closedDoors, bool moves = false)
        {
            // Feet may sink a little into the floor.
            var room = y < -0.5f || y > TrainPlan.CeilingHeight ? -1 : TrainPlan.RoomAt(x, z);
            var layers = Of(room);
            if (room < 0) return layers;
            for (var i = 0; i < TrainPlan.Doorways.Count; i++)
            {
                var d = TrainPlan.Doorways[i];
                if ((d.A != room && d.B != room) || (closedDoors >> i & 1) != 0) continue;
                float across = Math.Abs(d.WallAlongX ? z - d.Z : x - d.X), along = Math.Abs(d.WallAlongX ? x - d.X : z - d.Z);
                if (across < (moves ? Coming : NearDoorway) && along < TrainPlan.DoorWidth / 2 + (moves ? Spread * across : 0f)) layers |= Of(d.A) | Of(d.B);
            }
            return layers;
        }

        /// <summary>The room, and those that its light reaches through open doorways. An arch is part of the room before it.</summary>
        public static uint Reach(int room, int closedDoors)
        {
            var layers = Of(room);
            for (var i = 0; i < TrainPlan.Doorways.Count; i++)
            {
                var d = TrainPlan.Doorways[i];
                if ((d.A != room && d.B != room) || (closedDoors >> i & 1) != 0) continue;
                var next = d.Other(room);
                layers |= Of(next);
                foreach (var arch in TrainPlan.Doorways)
                    if (!arch.HasDoor && (arch.A == next || arch.B == next)) layers |= Of(arch.Other(next));
            }
            return layers;
        }

        /// <summary>Every wall in two halves, one for each side, cut where the room of that side changes. Room is -1 for the outer side.</summary>
        public static List<(Box Box, int Room)> WallFaces()
        {
            var faces = new List<(Box, int)>();
            var cuts = TrainPlan.Rooms.SelectMany(r => new[] { (r.X0, r.Z0), (r.X1, r.Z1) }).ToList();
            foreach (var wall in TrainPlan.Walls())
            {
                var alongX = wall.X1 - wall.X0 > wall.Z1 - wall.Z0;
                float from = alongX ? wall.X0 : wall.Z0, to = alongX ? wall.X1 : wall.Z1;
                float side0 = alongX ? wall.Z0 : wall.X0, side1 = alongX ? wall.Z1 : wall.X1, middle = (side0 + side1) / 2;
                var stops = cuts.Select(c => alongX ? c.Item1 : c.Item2).Where(at => at > from + Skin && at < to - Skin).Append(to).Distinct().OrderBy(at => at).ToList();
                foreach (var (near, far, beyond) in new[] { (side0, middle, side0 - Skin), (middle, side1, side1 + Skin) })
                {
                    var start = from;
                    for (var i = 0; i < stops.Count; i++)
                    {
                        var before = i == 0 ? from : stops[i - 1];
                        var room = RoomBeside((before + stops[i]) / 2, beyond);
                        if (i + 1 < stops.Count && RoomBeside((stops[i] + stops[i + 1]) / 2, beyond) == room) continue;
                        faces.Add((alongX ? new Box(start, wall.Y0, near, stops[i], wall.Y1, far) : new Box(near, wall.Y0, start, far, wall.Y1, stops[i]), room));
                        start = stops[i];
                    }
                }

                int RoomBeside(float along, float across) => alongX ? TrainPlan.RoomAt(along, across) : TrainPlan.RoomAt(across, along);
            }
            return faces;
        }
    }

    /// <summary>
    /// Chooses which lamps cast shadows: the nearest to the camera, walking through open doors. Shadows fade, and one that leaves
    /// finishes before another takes its place, so there are never more than the limit, not even in between.
    /// </summary>
    public sealed class ShadowPicker
    {
        public const float FadeSeconds = 0.3f;
        // Metres. Without it, two lamps as far as each other would swap at every step.
        private const float Loyalty = 0.5f;

        private readonly (int Room, float X, float Z)[] _lamps;
        private readonly float[] _strength, _far;
        private readonly bool[] _wanted;
        private readonly float[] _toDoor = new float[TrainPlan.Doorways.Count];

        public ShadowPicker(IEnumerable<(int Room, float X, float Z)> lamps)
        {
            _lamps = lamps.ToArray();
            (_strength, _far, _wanted) = (new float[_lamps.Length], new float[_lamps.Length], new bool[_lamps.Length]);
        }

        /// <summary>0 for a lamp without shadows, up to 1.</summary>
        public float Strength(int lamp) => _strength[lamp];
        /// <summary>Metres from the camera, walking through open doors. Infinite when there is no way.</summary>
        public float Distance(int lamp) => _far[lamp];
        public int Count
        {
            get
            {
                var count = 0;
                foreach (var strength in _strength) if (strength > 0) count++;
                return count;
            }
        }

        public void Step(float x, float z, int closedDoors, int limit, float seconds)
        {
            Measure(x, z, closedDoors);
            Array.Clear(_wanted, 0, _wanted.Length);
            for (var n = 0; n < limit; n++)
            {
                var best = -1;
                for (var i = 0; i < _lamps.Length; i++)
                    if (!_wanted[i] && !float.IsInfinity(_far[i]) && (best < 0 || Score(i) < Score(best))) best = i;
                if (best < 0) break;
                _wanted[best] = true;
            }
            for (var i = 0; i < _lamps.Length; i++) if (!_wanted[i]) _strength[i] = Math.Max(0, _strength[i] - seconds / FadeSeconds);
            var count = Count;
            for (var i = 0; i < _lamps.Length; i++)
            {
                if (!_wanted[i] || (_strength[i] == 0 && count >= limit)) continue;
                if (_strength[i] == 0) count++;
                _strength[i] = Math.Min(1, _strength[i] + seconds / FadeSeconds);
            }
        }

        private float Score(int lamp) => _far[lamp] - (_strength[lamp] > 0 ? Loyalty : 0);

        private void Measure(float x, float z, int closedDoors)
        {
            var doors = TrainPlan.Doorways;
            var here = TrainPlan.RoomAt(x, z);
            for (var d = 0; d < doors.Count; d++)
                _toDoor[d] = IsOpen(d) && (doors[d].A == here || doors[d].B == here) ? Between(x, z, doors[d].X, doors[d].Z) : float.PositiveInfinity;
            for (var changed = true; changed;)
            {
                changed = false;
                for (var a = 0; a < doors.Count; a++)
                    for (var b = 0; b < doors.Count; b++)
                    {
                        if (!IsOpen(b) || (doors[a].A != doors[b].A && doors[a].A != doors[b].B && doors[a].B != doors[b].A && doors[a].B != doors[b].B)) continue;
                        var far = _toDoor[a] + Between(doors[a].X, doors[a].Z, doors[b].X, doors[b].Z);
                        if (far >= _toDoor[b]) continue;
                        _toDoor[b] = far;
                        changed = true;
                    }
            }
            for (var i = 0; i < _lamps.Length; i++)
            {
                var lamp = _lamps[i];
                _far[i] = lamp.Room == here ? Between(x, z, lamp.X, lamp.Z) : float.PositiveInfinity;
                for (var d = 0; d < doors.Count; d++)
                    if (doors[d].A == lamp.Room || doors[d].B == lamp.Room) _far[i] = Math.Min(_far[i], _toDoor[d] + Between(doors[d].X, doors[d].Z, lamp.X, lamp.Z));
            }

            bool IsOpen(int d) => (closedDoors >> d & 1) == 0;
        }

        private static float Between(float x0, float z0, float x1, float z1) => (float)Math.Sqrt((x1 - x0) * (x1 - x0) + (z1 - z0) * (z1 - z0));
    }
}
