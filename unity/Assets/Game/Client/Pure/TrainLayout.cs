#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace NotMyBag.Client
{
    /// <summary>A carriage before it joins a train: a corridor, and rooms along it.</summary>
    public sealed class CarPiece
    {
        public CarPiece(string corridor, params (string Name, float Share, bool HasBags)[] rooms) { Corridor = corridor; Rooms = rooms; }
        public string Corridor { get; }
        /// <summary>Share is the part of the carriage that the room takes. They add up to 1.</summary>
        public IReadOnlyList<(string Name, float Share, bool HasBags)> Rooms { get; }
    }

    /// <summary>
    /// A train put together from carriages. Each room opens to the corridor and to the next room, and carriages join twice, so
    /// there are no dead ends in any order. The first room of a carriage also takes the gap behind it. Free of UnityEngine.
    /// </summary>
    public sealed class TrainLayout
    {
        public const float CarLength = 11f, GapLength = 1.2f, CorridorWidth = 2f, RoomDepth = 3.6f, Width = CorridorWidth + RoomDepth;
        public const float DoorWidth = 0.9f, DoorHeight = 2f, CeilingHeight = 2.8f, WallThickness = 0.1f;
        public const float WindowWidth = 1.6f, WindowSill = 0.95f, WindowTop = 2.2f;
        private const float WallPerWindow = 2.6f, Middle = CorridorWidth + RoomDepth / 2;

        private readonly List<Room> _rooms = new List<Room>();
        private readonly List<Doorway> _doorways = new List<Doorway>();
        private readonly List<int> _bagRooms = new List<int>();

        public TrainLayout(params CarPiece[] cars)
        {
            Length = cars.Length * CarLength + (cars.Length - 1) * GapLength;
            int corridorBefore = -1, roomBefore = -1;
            for (var c = 0; c < cars.Length; c++)
            {
                var start = c * (CarLength + GapLength);
                var end = start + CarLength;
                var isFirst = c == 0;
                int corridor = -1, passage = -1;
                if (isFirst) corridor = Add(new Room(cars[c].Corridor, start, 0, end, CorridorWidth));
                else passage = Add(new Room("geral.room_passage", start - GapLength, 0, start, CorridorWidth));

                var rooms = new List<int>();
                var doors = new List<float>();
                var done = 0f;
                foreach (var (name, share, hasBags) in cars[c].Rooms)
                {
                    var from = start + CarLength * done;
                    done += share;
                    var to = rooms.Count == cars[c].Rooms.Count - 1 ? end : start + CarLength * done;
                    doors.Add((from + to) / 2);
                    rooms.Add(Add(new Room(name, rooms.Count == 0 && !isFirst ? start - GapLength : from, CorridorWidth, to, Width)));
                    if (hasBags) _bagRooms.Add(rooms[^1]);
                }
                if (!isFirst)
                {
                    corridor = Add(new Room(cars[c].Corridor, start, 0, end, CorridorWidth));
                    _doorways.Add(new Doorway(corridorBefore, passage, start - GapLength, CorridorWidth / 2, false));
                    _doorways.Add(new Doorway(passage, corridor, start, CorridorWidth / 2, false, false));
                    _doorways.Add(new Doorway(roomBefore, rooms[0], start - GapLength, Middle, false));
                }
                // The order of the doorways is part of what the host sends. The first carriage was numbered before there were pieces.
                if (isFirst) ToCorridor();
                for (var r = 1; r < rooms.Count; r++) _doorways.Add(new Doorway(rooms[r - 1], rooms[r], _rooms[rooms[r]].X0, Middle, false));
                if (!isFirst) ToCorridor();
                (corridorBefore, roomBefore) = (corridor, rooms[^1]);

                void ToCorridor()
                {
                    for (var r = 0; r < rooms.Count; r++) _doorways.Add(new Doorway(corridor, rooms[r], doors[r], CorridorWidth, true));
                }
            }
            if (_doorways.Count > 32) throw new ArgumentException("The closed doors are sent in 32 bits.");
        }

        private int Add(Room room)
        {
            _rooms.Add(room);
            return _rooms.Count - 1;
        }

        public float Length { get; }
        public IReadOnlyList<Room> Rooms => _rooms;
        public IReadOnlyList<Doorway> Doorways => _doorways;
        /// <summary>Rooms where bags may be. Each has two places for them.</summary>
        public IReadOnlyList<int> BagRooms => _bagRooms;

        /// <summary>The rooms joined to this one by doorways that are open, itself included. One bit per room.</summary>
        /// <param name="closedDoors">One bit per doorway.</param>
        public int OpenTo(int room, int closedDoors)
        {
            if (room < 0) return 0;
            var reached = 1 << room;
            for (var before = 0; before != reached;)
            {
                before = reached;
                for (var d = 0; d < Doorways.Count; d++)
                {
                    if ((closedDoors >> d & 1) != 0) continue;
                    var both = 1 << Doorways[d].A | 1 << Doorways[d].B;
                    if ((reached & both) != 0) reached |= both;
                }
            }
            return reached;
        }

        /// <summary>Whether no wall and no closed door is in the way. Furniture is not counted.</summary>
        public bool Sees(float x, float z, float x2, float z2, int closedDoors)
        {
            _inner ??= Walls().Where(w => w.Y0 == 0 && w.Y1 == CeilingHeight && w.X0 >= 0 && w.X1 <= Length && w.Z0 >= 0 && w.Z1 <= Width).ToList();
            foreach (var wall in _inner)
                if (Crosses(x, z, x2, z2, wall.X0, wall.Z0, wall.X1, wall.Z1)) return false;
            // A closed door goes a little into the wall, or a line would pass exactly between the two.
            const float half = WallThickness / 2, leaf = DoorWidth / 2 + 0.02f;
            for (var d = 0; d < _doorways.Count; d++)
            {
                if ((closedDoors >> d & 1) == 0) continue;
                var (along, across) = _doorways[d].WallAlongX ? (leaf, half) : (half, leaf);
                if (Crosses(x, z, x2, z2, _doorways[d].X - along, _doorways[d].Z - across, _doorways[d].X + along, _doorways[d].Z + across)) return false;
            }
            return true;
        }

        /// <summary>
        /// The same with some room to spare: half a metre to each side of what is looked at, and a step to each side of who looks. What the
        /// host tells is late by a moment, and nothing may appear in a hand after its owner came around a corner.
        /// </summary>
        public bool MaySee(float x, float z, float x2, float z2, int closedDoors)
        {
            var (dx, dz) = (x2 - x, z2 - z);
            var length = (float)Math.Sqrt(dx * dx + dz * dz);
            // Rooms have no corners.
            if (length < 0.01f || (RoomAt(x, z) is var room && room >= 0 && room == RoomAt(x2, z2))) return true;
            var (sideX, sideZ) = (-dz / length, dx / length);
            foreach (var step in Steps)
            {
                var (fromX, fromZ) = (x + sideX * step, z + sideZ * step);
                // Nobody leans through a wall, or out of a window and around.
                if (step != 0 && (RoomAt(fromX, fromZ) < 0 || !Sees(x, z, fromX, fromZ, closedDoors))) continue;
                foreach (var width in Widths)
                {
                    var (toX, toZ) = (x2 + sideX * width, z2 + sideZ * width);
                    if ((width == 0 || (RoomAt(toX, toZ) >= 0 && Sees(x2, z2, toX, toZ, closedDoors))) && Sees(fromX, fromZ, toX, toZ, closedDoors)) return true;
                }
            }
            return false;
        }

        private static readonly float[] Steps = { 0, -0.4f, 0.4f }, Widths = { 0, -0.5f, 0.5f };
        private List<Box>? _inner;

        // Whether a line touches a rectangle on the floor.
        private static bool Crosses(float x, float z, float x2, float z2, float left, float near, float right, float far)
        {
            float from = 0, to = 1;
            return Cut(x, x2 - x, left, right) && Cut(z, z2 - z, near, far);

            bool Cut(float at, float move, float low, float high)
            {
                if (Math.Abs(move) < 1e-6f) return at > low && at < high;
                var (a, b) = ((low - at) / move, (high - at) / move);
                (from, to) = (Math.Max(from, Math.Min(a, b)), Math.Min(to, Math.Max(a, b)));
                return from < to;
            }
        }

        /// <returns>The index of the room, or -1 outside the train.</returns>
        public int RoomAt(float x, float z)
        {
            for (var i = 0; i < Rooms.Count; i++)
                if (Rooms[i].Contains(x, z)) return i;
            return -1;
        }

        /// <returns>The doorways to cross, in order, by the route with the fewest.</returns>
        public List<int> Route(int from, int to)
        {
            var cameBy = new Dictionary<int, int> { [from] = -1 };
            var queue = new Queue<int>();
            queue.Enqueue(from);
            while (!cameBy.ContainsKey(to))
            {
                var room = queue.Dequeue();
                for (var d = 0; d < Doorways.Count; d++)
                {
                    if (Doorways[d].A != room && Doorways[d].B != room) continue;
                    if (cameBy.TryAdd(Doorways[d].Other(room), d)) queue.Enqueue(Doorways[d].Other(room));
                }
            }
            var route = new List<int>();
            for (var room = to; room != from; room = Doorways[cameBy[room]].Other(room)) route.Insert(0, cameBy[room]);
            return route;
        }

        /// <summary>Every wall, with the doorways left open.</summary>
        public List<Box> Walls()
        {
            const float half = WallThickness / 2;
            var walls = new List<Box>();
            // The outer walls stand outside the rooms, so that they do not make the corridor narrower.
            WindowWall(walls, -half, Rooms.Where(r => r.Z0 == 0));
            WindowWall(walls, Width + half, Rooms.Where(r => r.Z1 == Width));
            Wall(walls, false, -half, 0, Width);
            Wall(walls, false, Length + half, 0, Width);

            Wall(walls, true, CorridorWidth, 0, Length);
            foreach (var ends in Rooms.Where(r => r.X1 < Length).GroupBy(r => r.X1)) Wall(walls, false, ends.Key, ends.Min(r => r.Z0), ends.Max(r => r.Z1));
            return walls;
        }

        // A wall along the whole train, with windows spread over each room but the passage.
        private void WindowWall(List<Box> walls, float line, IEnumerable<Room> rooms)
        {
            var start = -WallThickness;
            foreach (var room in rooms.OrderBy(r => r.X0))
            {
                var length = room.X1 - room.X0;
                var windows = (int)Math.Round(length / WallPerWindow);
                if (length < WindowWidth) continue;
                for (var i = 0; i < windows; i++)
                {
                    var centre = room.X0 + length * (i + 0.5f) / windows;
                    Piece(start, centre - WindowWidth / 2, 0, CeilingHeight);
                    Piece(centre - WindowWidth / 2, centre + WindowWidth / 2, 0, WindowSill);
                    Piece(centre - WindowWidth / 2, centre + WindowWidth / 2, WindowTop, CeilingHeight);
                    start = centre + WindowWidth / 2;
                }
            }
            Piece(start, Length + WallThickness, 0, CeilingHeight);

            void Piece(float a, float b, float bottom, float top) =>
                walls.Add(new Box(a, bottom, line - WallThickness / 2, b, top, line + WallThickness / 2));
        }

        private void Wall(List<Box> walls, bool alongX, float line, float from, float to)
        {
            var doors = Doorways.Where(d => d.WallAlongX == alongX && Math.Abs((alongX ? d.Z : d.X) - line) < 0.01f)
                .Select(d => alongX ? d.X : d.Z).Where(at => at > from && at < to).OrderBy(at => at);
            var start = from;
            foreach (var at in doors)
            {
                Piece(start, at - DoorWidth / 2, 0);
                Piece(at - DoorWidth / 2, at + DoorWidth / 2, DoorHeight);
                start = at + DoorWidth / 2;
            }
            Piece(start, to, 0);

            void Piece(float a, float b, float bottom)
            {
                const float half = WallThickness / 2;
                walls.Add(alongX
                    ? new Box(a, bottom, line - half, b, CeilingHeight, line + half)
                    : new Box(line - half, bottom, a, line + half, CeilingHeight, b));
            }
        }
    }
}
