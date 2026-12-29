#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace NotMyBag.Client
{
    /// <summary>Shell pieces stay where they are and are drawn together. Lamps shake, and doors slide.</summary>
    public enum Role : byte { Shell, Lamp, Door }

    /// <summary>One model of Resources/Art/Train in its place. Its back is on a wall, and Yaw 0 looks at the windows of the rooms.</summary>
    public readonly struct Dressing
    {
        public Dressing(string model, Role role, int room, float x, float y, float z, float yaw, float alongX = 1f, float alongZ = 1f)
        {
            Model = model; Role = role; Room = room; X = x; Y = y; Z = z; Yaw = yaw; AlongX = alongX; AlongZ = alongZ;
        }

        public string Model { get; }
        public Role Role { get; }
        /// <summary>The room that sees it, for the light of that room.</summary>
        public int Room { get; }
        public float X { get; }
        public float Y { get; }
        public float Z { get; }
        public float Yaw { get; }
        /// <summary>How much the piece is stretched, before it is turned.</summary>
        public float AlongX { get; }
        public float AlongZ { get; }
    }

    /// <summary>How a room looks: which modules, and what the materials called room_* become.</summary>
    public sealed class Look
    {
        public Look(string wainscot, string upper, string floor, string ceiling, bool curtains, string wall, string paint, string wood, string edge, string cloth, string sign = "", string signPaint = "sign_bordeaux", string? rug = null)
        {
            Wainscot = wainscot; Upper = upper; Floor = floor; Ceiling = ceiling; Curtains = curtains; Sign = sign; HasRug = rug != null;
            Materials = new Dictionary<string, string> { ["room_wall"] = wall, ["room_paint"] = paint, ["room_wood"] = wood, ["room_edge"] = edge, ["room_cloth"] = cloth, ["room_rug"] = rug ?? "carpet", ["room_sign"] = signPaint };
        }

        public string Wainscot { get; }
        /// <summary>The wall above the chair rail: paper, veneer or board. The part over a window is called header_ and the same.</summary>
        public string Upper { get; }
        public string Floor { get; }
        public string Ceiling { get; }
        public bool Curtains { get; }
        /// <summary>The part of room_plaque that says which room this is.</summary>
        public string Sign { get; }
        public bool HasRug { get; }
        public IReadOnlyDictionary<string, string> Materials { get; }
    }

    /// <summary>
    /// Which piece goes where, worked out from the walls of a plan, so that a new carriage dresses itself. Each side of a wall between
    /// two rooms has its own pieces, in the room of that side. Free of UnityEngine. The measures are those of art/comboio.py.
    /// </summary>
    public static class TrainDressing
    {
        public const float Module = 0.6f, Tile = 1.2f, WallLampHeight = 1.75f, WallLampSpace = 0.3f;
        private const float Half = TrainLayout.WallThickness / 2, Near = 0.01f, CoveDepth = 0.28f, MetresPerCeilingLamp = 4f, Ceiling = TrainLayout.CeilingHeight;

        private static readonly Dictionary<string, Look> Looks = new Dictionary<string, Look>
        {
            ["geral.room_one"] = new Look("panel", "paper", "floor_boards", "ceiling_panel", true, "wall_green", "paint_green", "wood_walnut", "wood_worn_dark", "velvet_green", "1", "sign_green", "carpet_green"),
            ["geral.room_two"] = new Look("panel", "paper", "floor_boards", "ceiling_panel", true, "wall_bordeaux", "paint_bordeaux", "wood_rosewood", "wood_worn_dark", "velvet", "2", "sign_bordeaux", "carpet_sand"),
            ["geral.room_three"] = new Look("board", "paper", "floor_tiles", "ceiling_panel", true, "wall_petrol", "paint_petrol", "wood_walnut", "wood_worn_dark", "velvet_petrol", "3", "sign_petrol"),
            ["geral.room_restaurant"] = new Look("panel", "veneer", "floor_parquet", "ceiling_panel", true, "wall_cream", "paint_cream", "wood_light", "wood_worn", "velvet", "cutlery", "sign_cream"),
            ["geral.room_luggage"] = new Look("board", "board", "floor_worn", "ceiling_board", false, "paint_mustard", "paint_mustard", "wood_dark", "wood_worn_dark", "velvet_ochre", "suitcase", "sign_ochre"),
            ["geral.room_mail"] = new Look("board", "board", "floor_worn", "ceiling_board", false, "paint_slate", "paint_slate", "wood_walnut", "wood_worn_dark", "cloth_ash", "envelope", "sign_slate"),
            ["geral.room_bunks"] = new Look("panel", "paper", "floor_boards", "ceiling_panel", true, "wall_violet", "paint_violet", "wood_smoke", "wood_worn_dark", "velvet_violet", "moon", "sign_violet", "carpet_violet")
        };
        // Corridors, and rooms that nobody has given a look yet.
        private static readonly Look Common = new Look("panel", "veneer", "floor_boards", "ceiling_panel", false, "wood_mahogany", "paint_bordeaux", "wood_walnut", "wood_worn_dark", "velvet");

        public static IReadOnlyList<Dressing> All { get; } = For(TrainPlan.Rooms, TrainPlan.Doorways, TrainPlan.Walls(), Furnishing.All.Select(p => p.Box).ToList());

        public static Look LookOf(Room room) => Looks.TryGetValue(room.Name, out var look) ? look : Common;

        /// <summary>The room behind the nearest door of a corridor, for the sign that hangs beside it.</summary>
        public static int RoomOfSign(float x) => TrainPlan.Doorways.Where(d => d.WallAlongX).OrderBy(d => Math.Abs(d.X - x)).First().B;

        private static bool IsPassage(Room room) => room.X1 - room.X0 < 1.5f;

        /// <param name="taken">Furniture, so that no lamp ends up behind it.</param>
        public static List<Dressing> For(IReadOnlyList<Room> rooms, IReadOnlyList<Doorway> doorways, IReadOnlyList<Box> walls, IReadOnlyList<Box> taken)
        {
            var all = new List<Dressing>();
            foreach (var face in Faces(rooms, walls)) Dress(all, face, rooms, doorways, taken);
            for (var i = 0; i < rooms.Count; i++)
            {
                var (room, look, inside) = (rooms[i], LookOf(rooms[i]), Inside(rooms, i));
                if (IsPassage(room)) all.Add(new Dressing("gangway_bellows", Role.Shell, i, inside.CentreX, 0, inside.CentreZ, 0));
                else
                {
                    Cover(all, look.Floor, i, 0, inside);
                    if (look.HasRug) all.Add(new Dressing("rug", Role.Shell, i, room.CentreX, 0, room.CentreZ, 0));
                    Cover(all, look.Ceiling, i, Ceiling - 0.012f, new Room(room.Name, inside.X0 + CoveDepth, inside.Z0 + CoveDepth, inside.X1 - CoveDepth, inside.Z1 - CoveDepth));
                }
                foreach (var x in CeilingLamps(room)) all.Add(new Dressing("ceiling_lamp", Role.Lamp, i, x, Ceiling - 0.01f, room.CentreZ, 0));
            }
            for (var i = 0; i < doorways.Count; i++)
                if (doorways[i].HasDoor) all.Add(new Dressing("door_leaf", Role.Door, doorways[i].B, doorways[i].X, 0, doorways[i].Z, doorways[i].WallAlongX ? 0 : 90));
            return all;
        }

        /// <summary>Along the train. The same places as the lights of Train.</summary>
        public static IEnumerable<float> CeilingLamps(Room room)
        {
            var count = Math.Max(1, (int)Math.Round((room.X1 - room.X0) / MetresPerCeilingLamp));
            return Enumerable.Range(0, count).Select(i => room.X0 + (room.X1 - room.X0) * (i + 0.5f) / count);
        }

        /// <summary>The part of a room between its walls. Walls between rooms take half their thickness from each. The outer ones stand outside.</summary>
        public static Room Inside(IReadOnlyList<Room> rooms, int index)
        {
            var r = rooms[index];
            float right = rooms.Max(o => o.X1), far = rooms.Max(o => o.Z1);
            return new Room(r.Name, r.X0 + (r.X0 > Near ? Half : 0), r.Z0 + (r.Z0 > Near ? Half : 0), r.X1 - (r.X1 < right - Near ? Half : 0), r.Z1 - (r.Z1 < far - Near ? Half : 0));
        }

        /// <summary>A flat part of a wall as one room sees it.</summary>
        public readonly struct Face
        {
            public Face(int room, bool alongX, float line, float from, float to, float bottom, float top, bool looksUp)
            {
                Room = room; AlongX = alongX; Line = line; From = from; To = to; Bottom = bottom; Top = top; LooksUp = looksUp;
            }

            public int Room { get; }
            public bool AlongX { get; }
            /// <summary>Where the surface is: Z for a wall along X.</summary>
            public float Line { get; }
            public float From { get; }
            public float To { get; }
            public float Bottom { get; }
            public float Top { get; }
            /// <summary>Looks at growing Z or X.</summary>
            public bool LooksUp { get; }
            public float Yaw => AlongX ? (LooksUp ? 0 : 180) : LooksUp ? 90 : 270;
            /// <summary>At this distance along the wall, on its surface.</summary>
            public Dressing Put(string model, float at, float y = 0, float stretch = 1, Role role = Role.Shell) =>
                new Dressing(model, role, Room, AlongX ? at : Line, y, AlongX ? Line : at, Yaw, stretch);
        }

        /// <summary>Both sides of every wall, cut where the room changes, without what stands inside another wall. The outside is left out.</summary>
        public static List<Face> Faces(IReadOnlyList<Room> rooms, IReadOnlyList<Box> walls)
        {
            var faces = new List<Face>();
            foreach (var wall in walls)
            {
                // A wall is 10 cm thick, and the part over a doorway or a window is wider than that.
                var alongX = wall.X1 - wall.X0 > wall.Z1 - wall.Z0;
                foreach (var up in new[] { false, true })
                {
                    var line = alongX ? (up ? wall.Z1 : wall.Z0) : up ? wall.X1 : wall.X0;
                    for (var i = 0; i < rooms.Count; i++)
                    {
                        var inside = Inside(rooms, i);
                        var edge = alongX ? (up ? inside.Z0 : inside.Z1) : up ? inside.X0 : inside.X1;
                        if (Math.Abs(edge - line) > Near) continue;
                        float from = Math.Max(alongX ? wall.X0 : wall.Z0, alongX ? inside.X0 : inside.Z0), to = Math.Min(alongX ? wall.X1 : wall.Z1, alongX ? inside.X1 : inside.Z1);
                        if (to - from > Near) faces.Add(new Face(i, alongX, line, from, to, wall.Y0, wall.Y1, up));
                    }
                }
            }
            return faces;
        }

        private static void Dress(List<Dressing> all, Face face, IReadOnlyList<Room> rooms, IReadOnlyList<Doorway> doorways, IReadOnlyList<Box> taken)
        {
            var room = rooms[face.Room];
            var look = LookOf(room);
            var (length, middle) = (face.To - face.From, (face.From + face.To) / 2);
            var isDoor = Math.Abs(face.Bottom - TrainLayout.DoorHeight) < Near;
            if (isDoor)
            {
                var door = doorways.First(d => d.WallAlongX == face.AlongX && Math.Abs((d.WallAlongX ? d.X : d.Z) - middle) < Near && Math.Abs((d.WallAlongX ? d.Z : d.X) - face.Line) < 2 * Half);
                all.Add(face.Put(!door.HasDoor ? "arch_frame" : door.WallAlongX ? "door_frame_room" : "door_frame_plain", middle));
            }
            if (IsPassage(room)) return;
            var modules = Math.Max(1, (int)Math.Round(length / Module));
            var width = length / modules;
            for (var i = 0; i < modules; i++)
            {
                // A module starts at its origin and goes to the right of who looks at it.
                var at = face.LooksUp == face.AlongX ? face.To - i * width : face.From + i * width;
                if (face.Bottom == 0) all.Add(face.Put("wainscot_" + look.Wainscot, at, 0, width / Module));
                if (face.Top < Ceiling) continue;
                all.Add(face.Put("cornice", at, 0, width / Module));
                if (isDoor) continue;
                var upper = (face.Bottom > 0 ? "header_" : "upper_") + look.Upper;
                all.Add(face.Put(upper == "upper_paper" && i % 2 == 1 ? "upper_paper_open" : upper, at, 0, width / Module));
            }
            if (Math.Abs(face.Bottom - TrainLayout.WindowTop) < Near)
            {
                all.Add(face.Put("window_frame", middle));
                if (look.Curtains) all.Add(face.Put("window_curtains", middle));
            }
            if (look.Upper != "board" && face.Bottom == 0 && face.Top == Ceiling && length > 1f && !taken.Any(b => Covers(b, face, middle))) all.Add(face.Put("wall_lamp", middle, WallLampHeight, 1, Role.Lamp));
        }

        private static bool Covers(Box b, Face face, float at)
        {
            float from = face.AlongX ? b.X0 : b.Z0, to = face.AlongX ? b.X1 : b.Z1, near = face.AlongX ? b.Z0 : b.X0, far = face.AlongX ? b.Z1 : b.X1;
            return from < at + WallLampSpace && to > at - WallLampSpace && near < face.Line + WallLampSpace && far > face.Line - WallLampSpace && b.Y0 < WallLampHeight + WallLampSpace && b.Y1 > WallLampHeight - WallLampSpace;
        }

        // Floors and ceilings, in tiles stretched to fit.
        private static void Cover(List<Dressing> all, string model, int room, float y, Room area)
        {
            float length = area.X1 - area.X0, depth = area.Z1 - area.Z0;
            int across = Math.Max(1, (int)Math.Round(length / Tile)), deep = Math.Max(1, (int)Math.Round(depth / Tile));
            for (var i = 0; i < across; i++)
                for (var j = 0; j < deep; j++)
                    all.Add(new Dressing(model, Role.Shell, room, area.X0 + length * (i + 0.5f) / across, y, area.Z0 + depth * (j + 0.5f) / deep, 0, length / across / Tile, depth / deep / Tile));
        }
    }
}
