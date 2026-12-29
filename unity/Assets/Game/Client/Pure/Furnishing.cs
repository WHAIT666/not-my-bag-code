#nullable enable
using System;
using System.Linq;

namespace NotMyBag.Client
{
    /// <summary>Standing pieces stop people. The others hang on a wall, hang high, or lie flat on the floor.</summary>
    public enum FurnitureKind : byte { Standing, OnWall, High, Flat }

    public readonly struct Piece
    {
        public Piece(string model, FurnitureKind kind, Box box) { Model = model; Kind = kind; Box = box; }
        /// <summary>The name of the model in Resources/Art/Furniture.</summary>
        public string Model { get; }
        public FurnitureKind Kind { get; }
        public Box Box { get; }
        public int Room => TrainPlan.RoomAt((Box.X0 + Box.X1) / 2, Math.Min(Math.Max((Box.Z0 + Box.Z1) / 2, 0.01f), TrainPlan.Width - 0.01f));

        /// <summary>Degrees around the vertical for the front of the model, which looks away from its wall. 0 looks at the windows of the rooms.</summary>
        public float Yaw
        {
            get
            {
                const float near = 0.16f;
                var room = TrainPlan.Rooms[Room];
                if (room.Z1 - Box.Z1 < near) return 180f;
                if (Box.Z0 - room.Z0 < near) return 0f;
                if (Box.X0 - room.X0 < near) return 90f;
                return room.X1 - Box.X1 < near ? 270f : 180f;
            }
        }
    }

    /// <summary>What stands in the rooms. Free of UnityEngine, so that a test can see that nothing blocks the way.</summary>
    public static class Furnishing
    {
        public static System.Collections.Generic.IReadOnlyList<Piece> All => FurnitureList.All;

        /// <summary>What a player bumps into.</summary>
        public static Box[] Solid { get; } = FurnitureList.All.Where(p => p.Kind == FurnitureKind.Standing).Select(p => p.Box).ToArray();
    }
}
