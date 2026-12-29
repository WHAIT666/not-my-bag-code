#nullable enable
using System;
using System.Collections.Generic;

namespace NotMyBag.Client
{
    /// <summary>What goes by, by the name of its model in Resources/Art/Outside. Those from Platform on belong to stations.</summary>
    public enum Thing
    {
        TreePineA, TreePineB, TreeBareA, TreeBareB, TreeBroad, TreePoplar, Bush, Hedge, Fence, Haystack, TelegraphPole, TelegraphWires, HouseA, HouseB, HouseC, Church, StreetLamp, Signal, BridgeTruss, BridgeDeck,
        Platform, Canopy, StationLamp, StationHouse, StationBench, StationTrolley, StationClock, StationName
    }

    /// <summary>One model in its place. X runs along the line, and Z is the same as in the train.</summary>
    public readonly struct Placed
    {
        public Placed(Thing thing, float x, float z, float yaw, float scale = 1f, float y = 0f, bool isExtra = false)
        {
            Thing = thing; X = x; Y = y; Z = z; Yaw = yaw; Scale = scale; IsExtra = isExtra;
        }

        public Thing Thing { get; }
        public float X { get; }
        /// <summary>Over the ground.</summary>
        public float Y { get; }
        public float Z { get; }
        public float Yaw { get; }
        public float Scale { get; }
        /// <summary>Left out at the lowest picture quality.</summary>
        public bool IsExtra { get; }
    }

    /// <summary>
    /// The land beside the line. Any stretch of it can be worked out by itself from the number of the station, so it never ends and never
    /// repeats. Every slot has one thing to look at, in turns a village and a river, but where the train may brake there is no river. Nothing here knows when the train will brake: the
    /// station comes from outside, once everybody has been told. Free of UnityEngine.
    /// </summary>
    public sealed class Landscape
    {
        public const float Stretch = 80f, Slot = 480f;
        /// <summary>Nothing comes nearer to the walls of the train than this.</summary>
        public const float Clearance = 0.3f;
        /// <summary>The slot where every journey ends, however long it is. No station may stand in the water.</summary>
        public const int LastSlot = 2;
        public const float RiverHalf = 21f, BankWidth = 9f, StationHalf = 30f;
        /// <summary>Metres from the middle of the other track to the wall of the corridors.</summary>
        public const float OtherTrack = 3f;
        /// <summary>How many models of station_name there are: art/paisagem.py.</summary>
        public const int Names = 8;
        /// <summary>What those models say, in their order.</summary>
        public static readonly string[] StationNames = { "Orlava", "Velmond", "Santa Bruma", "Miravel", "Korvina", "Ponte Surda", "Tarnholm", "Aldebruk" };
        private const float Bay = 6f, PoleGap = 40f, RoomPoles = 6.2f, CorridorPoles = 8.6f, RoomEdge = 0.42f, CorridorEdge = 5.3f, VillageHalf = 62f;

        private readonly int _seed;
        private readonly bool _riverFirst;

        public Landscape(int night, int station)
        {
            _seed = night * 64 + station;
            _riverFirst = WeatherDraw.Draw(_seed, 1, 0) < 0.5f;
        }

        /// <summary>The station where the train arrives at the end of this one. The next one leaves from it.</summary>
        public static int NameOf(int night, int station) => (int)((long)night + 3L * station) % Names;

        public bool IsRiver(int slot) => slot != LastSlot && slot % 2 != 0 != _riverFirst;
        /// <summary>The middle of what this slot has to show.</summary>
        public float MiddleOf(int slot) => slot * Slot + 230f + 60f * WeatherDraw.Draw(_seed, 2, slot);
        /// <summary>How far aside the river is at this distance across. The shader draws it with the same line.</summary>
        public static float Bend(float z) => 16f * (float)Math.Sin((z - TrainPlan.Width / 2f) * 0.021f);

        private static int SlotOf(float x) => (int)Math.Floor(x / Slot);

        public bool IsWater(float x, float z, float margin = 0f)
        {
            var slot = SlotOf(x);
            return slot >= 0 && IsRiver(slot) && Math.Abs(x - MiddleOf(slot) - Bend(z)) < RiverHalf + BankWidth + margin;
        }

        /// <summary>Everything between index * Stretch and the next one, on both sides.</summary>
        public void Fill(int index, List<Placed> into)
        {
            var random = new Random(unchecked(_seed * 7919 + index));
            float from = index * Stretch;
            float Between(float a, float b) => a + (b - a) * (float)random.NextDouble();
            var slot = SlotOf(from + Stretch / 2f);
            var middle = MiddleOf(slot);
            var isVillage = slot >= 0 && !IsRiver(slot);
            // The church is on the side of the rooms or of the corridors.
            var villageSide = WeatherDraw.Draw(_seed, 3, slot) < 0.65f ? 1 : -1;
            for (var side = -1; side <= 1; side += 2)
            {
                var count = 0;
                float Z(float away) => side > 0 ? TrainPlan.Width + away : -away;
                var facing = side > 0 ? 180f : 0f;
                void Put(Thing thing, float x, float away, float yaw, float scale = 1f, float room = 2f)
                {
                    if (!IsWater(x, Z(away), room)) into.Add(new Placed(thing, x, Z(away), yaw, scale, 0f, count++ % 2 != 0));
                }

                var poles = side > 0 ? RoomPoles : CorridorPoles;
                for (var x = from + (side > 0 ? 10f : 30f); x < from + Stretch; x += PoleGap)
                {
                    if (!IsWater(x, Z(poles))) into.Add(new Placed(Thing.TelegraphPole, x, Z(poles), facing));
                    if (!IsWater(x, Z(poles)) && !IsWater(x + PoleGap, Z(poles)) && !IsWater(x + PoleGap / 2f, Z(poles))) into.Add(new Placed(Thing.TelegraphWires, x + PoleGap / 2f, Z(poles), facing));
                }

                var near = side > 0 ? 2.6f : 6.2f;
                for (var i = 0; i < 9; i++) Put(Thing.Bush, Between(from, from + Stretch), Between(near, near + 7f), Between(0f, 360f), Between(0.45f, 1.05f));

                bool InVillage(float x) => isVillage && Math.Abs(x - middle) < VillageHalf + 8f;
                // The land changes every two stretches.
                var land = WeatherDraw.Draw(_seed, side > 0 ? 4 : 5, index >> 1);
                var (pines, bare, broad, poplars, hay) = land < 0.3f ? (0, 3, 2, 0, 3) : land < 0.55f ? (2, 9, 8, 0, 0) : land < 0.8f ? (46, 3, 0, 0, 0) : (0, 3, 3, 8, 1);
                for (var i = 0; i < pines + bare + broad + hay; i++)
                {
                    float x = Between(from, from + Stretch), part = Between(0f, 1f), yaw = Between(0f, 360f), scale = Between(0.72f, 1.2f), away = 12f + 68f * part * (float)Math.Sqrt(part);
                    var twin = random.Next(2);
                    if (InVillage(x) && i % 3 != 0) continue;
                    var thing = i < pines ? Thing.TreePineA + twin : i < pines + bare ? Thing.TreeBareA + twin : i < pines + bare + broad ? Thing.TreeBroad : Thing.Haystack;
                    Put(thing, x, thing == Thing.Haystack ? away + 6f : away, yaw, thing == Thing.Haystack ? 1f : scale);
                }
                // Along a road that goes away from the line.
                var road = Between(from + 10f, from + Stretch - 10f);
                for (var i = 0; i < poplars; i++) Put(Thing.TreePoplar, road + i * 1.4f, 14f + i * 7.5f, Between(0f, 360f), Between(0.8f, 1.1f));
                if (land < 0.55f || land >= 0.8f)
                    for (var x = from + 2f; x < from + Stretch; x += 4f)
                    {
                        if (InVillage(x)) continue;
                        if (land < 0.3f) Put(Thing.Hedge, x, 24f, 0f, 1f, 5f);
                        else Put(Thing.Fence, x, side > 0 ? 9.5f : 12f, facing, 1f, 5f);
                    }
                if (!InVillage(from + Stretch / 2f) && random.NextDouble() < 0.34)
                {
                    var (x, away, which) = (Between(from + 12f, from + Stretch - 12f), Between(24f, 52f), random.Next(3));
                    Put(Thing.HouseA + which, x, away, facing + Between(-25f, 25f), 1f, 8f);
                    if (which != 2) Put(Thing.HouseC, x + Between(13f, 17f), away + Between(2f, 9f), facing + Between(30f, 90f), 0.8f, 8f);
                }
                if (isVillage) Village(side, side == villageSide);

                void Village(int at, bool isMain)
                {
                    if (isMain && IsHere(middle)) into.Add(new Placed(Thing.Church, middle, Z(58f), facing + 12f));
                    var houses = isMain ? 15 : 5;
                    for (var i = 0; i < houses; i++)
                    {
                        float x = middle - VillageHalf + (i + 0.5f) * 2f * VillageHalf / houses, back = WeatherDraw.Draw(_seed, 6 + at, i), turn = WeatherDraw.Draw(_seed, 9 + at, i);
                        if (IsHere(x)) into.Add(new Placed(i % 5 == 4 ? Thing.HouseC : Thing.HouseA + i % 2, x, Z((i % 2 == 0 ? 27f : 41f) + 7f * back), facing + 40f * (turn - 0.5f), 0.92f + 0.16f * turn));
                        if (i % 3 == 1 && IsHere(x + 5f)) into.Add(new Placed(Thing.StreetLamp, x + 5f, Z(22.5f), facing));
                    }
                }
            }
            if (slot < 0 || !IsRiver(slot)) return;
            for (var x = middle - 5f * Bay; x <= middle + 5.1f * Bay; x += Bay)
            {
                if (!IsHere(x)) continue;
                into.Add(new Placed(Thing.BridgeTruss, x, TrainPlan.Width + 0.6f, 180f));
                into.Add(new Placed(Thing.BridgeTruss, x, -(OtherTrack + 2.2f), 0f));
                into.Add(new Placed(Thing.BridgeDeck, x, -OtherTrack, 0f));
            }

            bool IsHere(float x) => x >= from && x < from + Stretch;
        }

        /// <summary>A station with its middle at 0. The side of the rooms has the house, because the trial looks out there.</summary>
        public static List<Placed> Station()
        {
            var all = new List<Placed>();
            foreach (var side in new[] { 1, -1 })
            {
                var facing = side > 0 ? 180f : 0f;
                void Put(Thing thing, float x, float back, float y = 0f, float yaw = 0f) =>
                    all.Add(new Placed(thing, x, side > 0 ? TrainPlan.Width + RoomEdge + back : -CorridorEdge - back, facing + yaw, 1f, y));
                for (var x = -27f; x < 28f; x += Bay) Put(Thing.Platform, x, 0f);
                var roofs = side > 0 ? 2 : 1;
                for (var i = -roofs; i <= roofs; i++) Put(Thing.Canopy, i * Bay, 0f);
                for (var x = Bay / 2f; x < roofs * Bay + 3f; x += Bay)
                {
                    Put(Thing.StationLamp, x, 2.7f, 4.05f);
                    Put(Thing.StationLamp, -x, 2.7f, 4.05f);
                }
                foreach (var x in new[] { -24f, 24f }) Put(Thing.StreetLamp, x, 4.5f, 1f);
                // Across from the first cabins, from the camera of the trial, and from the last carriage.
                foreach (var x in side > 0 ? new[] { -14.2f, TrainPlan.Rooms[TrainPlan.Restaurant].CentreX - TrainPlan.Length / 2f, 14.4f } : new[] { -9f, 9f }) Put(Thing.StationName, x, Math.Abs(x) < 5f ? 6.6f : 3.1f);
                Put(Thing.StationClock, side > 0 ? 1.9f : 0f, 3.6f, -0.42f);
                foreach (var x in side > 0 ? new[] { -5.2f, 5.2f } : new[] { -15f, 15f }) Put(Thing.StationBench, x, side > 0 ? 9f : 6.8f);
                Put(Thing.StationTrolley, side > 0 ? 7.6f : -21f, 3.4f, 0f, 14f);
                if (side > 0) Put(Thing.StationHouse, 0f, 0f);
                Put(Thing.Signal, StationHalf + 4f, 1.9f);
            }
            return all;
        }

        /// <summary>Where the station stands there is nothing else.</summary>
        public static bool IsUnderStation(in Placed one, float station)
        {
            var away = one.Z > 0 ? one.Z - TrainPlan.Width : -one.Z;
            var reach = one.Thing == Thing.TelegraphWires ? PoleGap / 2f : 2f;
            return Math.Abs(one.X - station) < StationHalf + reach && away < (one.Z > 0 ? 24f : 17f);
        }
    }
}
