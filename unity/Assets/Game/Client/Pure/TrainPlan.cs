#nullable enable
using System.Collections.Generic;
using NotMyBag.Rules;

namespace NotMyBag.Client
{
    /// <summary>A rectangle on the floor, in metres. X runs along the train, Z across it.</summary>
    public readonly struct Room
    {
        public Room(string name, float x0, float z0, float x1, float z1)
        {
            Name = name; X0 = x0; Z0 = z0; X1 = x1; Z1 = z1;
        }

        /// <summary>The key of its name, for Say.Of.</summary>
        public string Name { get; }
        /// <summary>The key of "in the mail room", for the middle of a phrase.</summary>
        public string At => Name.Replace("room_", "at_");
        public float X0 { get; }
        public float Z0 { get; }
        public float X1 { get; }
        public float Z1 { get; }
        public float CentreX => (X0 + X1) / 2;
        public float CentreZ => (Z0 + Z1) / 2;

        public bool Contains(float x, float z) => x >= X0 && x < X1 && z >= Z0 && z < Z1;
    }

    /// <summary>An opening between two rooms. X and Z are its centre.</summary>
    public readonly struct Doorway
    {
        public Doorway(int a, int b, float x, float z, bool wallAlongX, bool hasDoor = true)
        {
            A = a; B = b; X = x; Z = z; WallAlongX = wallAlongX; HasDoor = hasDoor;
        }

        public int A { get; }
        public int B { get; }
        public float X { get; }
        public float Z { get; }
        public bool WallAlongX { get; }
        /// <summary>False for an arch, which never closes.</summary>
        public bool HasDoor { get; }

        public int Other(int room) => room == A ? B : A;
    }

    public readonly struct Box
    {
        public Box(float x0, float y0, float z0, float x1, float y1, float z1)
        {
            X0 = x0; Y0 = y0; Z0 = z0; X1 = x1; Y1 = y1; Z1 = z1;
        }

        public float X0 { get; }
        public float Y0 { get; }
        public float Z0 { get; }
        public float X1 { get; }
        public float Y1 { get; }
        public float Z1 { get; }
    }

    /// <summary>The train that is played: docs/MECANICAS.md, section 3. docs/pesquisa/20-simulacao-do-comboio.py simulated it.</summary>
    public static class TrainPlan
    {
        public const float CorridorWidth = TrainLayout.CorridorWidth, Width = TrainLayout.Width;
        public const float DoorWidth = TrainLayout.DoorWidth, DoorHeight = TrainLayout.DoorHeight, CeilingHeight = TrainLayout.CeilingHeight;
        /// <summary>Bags are never in more rooms than this in one station: with 5 and 6 players it cost justice.</summary>
        public const int BagRoomsInUse = 4;

        public static readonly CarPiece Cabins = new CarPiece("geral.room_corridor_front", ("geral.room_one", 1 / 3f, true), ("geral.room_two", 1 / 3f, true), ("geral.room_three", 1 / 3f, true));
        public static readonly CarPiece Dining = new CarPiece("geral.room_corridor_middle", ("geral.room_restaurant", 4 / 7f, false), ("geral.room_luggage", 3 / 7f, true));
        public static readonly CarPiece Mail = new CarPiece("geral.room_corridor_back", ("geral.room_mail", 4.9f / 11f, true), ("geral.room_bunks", 6.1f / 11f, true));

        private static readonly TrainLayout Layout = new TrainLayout(Cabins, Dining, Mail);

        // The order in which TrainLayout numbers them. A test holds these names to the rooms.
        public const int CorridorA = 0, Cabin1 = 1, Cabin2 = 2, Cabin3 = 3, PassageA = 4, Restaurant = 5, Luggage = 6, CorridorB = 7, PassageB = 8, MailRoom = 9, Bunks = 10, CorridorC = 11;

        public static float Length => Layout.Length;
        public static IReadOnlyList<Room> Rooms => Layout.Rooms;
        public static IReadOnlyList<Doorway> Doorways => Layout.Doorways;
        public static IReadOnlyList<int> BagRooms => Layout.BagRooms;
        /// <summary>Where the trays are, on the corridor side of the restaurant.</summary>
        public static (float X, float Z) Counter => (Rooms[Restaurant].X1 - 1.3f, CorridorWidth + 0.45f);

        /// <param name="place">0 or 1.</param>
        public static (float X, float Z) BagPlace(int room, int place) => (Rooms[room].CentreX + (place == 0 ? -1.1f : 1.1f), Width - 0.3f);

        /// <summary>Where people stand to serve: the curtain and the little window at the corridor wall, facing away from the bags, and the bed in the middle.</summary>
        public static (float X, float Z) ServicePlace(int room, BellKind kind)
        {
            if (kind == BellKind.Together) return (Rooms[room].CentreX, Rooms[room].CentreZ);
            var door = 0f;
            foreach (var d in Doorways) if (d.WallAlongX && d.B == room) door = d.X;
            return (door + (kind == BellKind.Soup ? -1.2f : 1.2f), CorridorWidth + 0.4f);
        }

        public static int OpenTo(int room, int closedDoors) => Layout.OpenTo(room, closedDoors);
        public static bool Sees(float x, float z, float x2, float z2, int closedDoors) => Layout.Sees(x, z, x2, z2, closedDoors);
        public static bool MaySee(float x, float z, float x2, float z2, int closedDoors) => Layout.MaySee(x, z, x2, z2, closedDoors);
        public static int RoomAt(float x, float z) => Layout.RoomAt(x, z);
        public static List<int> Route(int from, int to) => Layout.Route(from, to);
        public static List<Box> Walls() => Layout.Walls();
    }
}
