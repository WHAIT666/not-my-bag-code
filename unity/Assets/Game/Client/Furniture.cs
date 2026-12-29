using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Scripting;

namespace NotMyBag.Client
{
    /// <summary>Puts every piece of Furnishing in its place: its model, or a plain box while there is none. What people bump into is always the box.</summary>
    [StartsWithGame, Preserve]
    public sealed class Furniture : MonoBehaviour
    {
        /// <summary>Pieces that carry this in their name are laid one after another along their box.</summary>
        private const string Repeated = "_2m";
        private const float Repeat = 2f, Thin = 0.2f;
        /// <summary>Parts that show only while somebody calls: the hand of the passenger, and the lamp in the bell.</summary>
        private static readonly string[] Asleep = { "hand", "lit" };

        private void Start()
        {
            var train = FindAnyObjectByType<Train>();
            foreach (var piece in Furnishing.All)
            {
                var box = train.Add(piece.Model, piece.Box, ColourOf(piece.Kind));
                Lights.Put(box, piece.Room);
                if (piece.Kind != FurnitureKind.Standing) Destroy(box.GetComponent<Collider>());
                if (Put(piece, train.transform).Count > 0) box.GetComponent<Renderer>().enabled = false;
            }
        }

        /// <returns>The copies of the model, or nothing while there is no model.</returns>
        public static List<GameObject> Put(Piece piece, Transform parent)
        {
            var made = new List<GameObject>();
            var model = Resources.Load<GameObject>("Art/Furniture/" + piece.Model);
            if (model == null) return made;
            var (b, yaw) = (piece.Box, piece.Yaw);
            // Two of the same are never alike: each shows the part called only_0 or the one called only_1.
            var twin = Furnishing.All.Count(p => p.Model == piece.Model && p.Box.X0 < b.X0);
            var alongX = b.X1 - b.X0 > b.Z1 - b.Z0;
            var (from, length) = alongX ? (b.X0, b.X1 - b.X0) : (b.Z0, b.Z1 - b.Z0);
            var count = piece.Model.EndsWith(Repeated, StringComparison.Ordinal) ? Mathf.Max(1, Mathf.RoundToInt(length / Repeat)) : 1;
            for (var i = 0; i < count; i++)
            {
                float start = from + length * i / count, end = from + length * (i + 1) / count;
                var (x0, x1, z0, z1) = alongX ? (start, end, b.Z0, b.Z1) : (b.X0, b.X1, start, end);
                // A model has its origin on the floor, in the middle of the edge that touches the wall.
                var at = new Vector3(yaw == 90f ? x0 : yaw == 270f ? x1 : (x0 + x1) / 2, b.Y0, yaw == 180f ? z1 : yaw == 0f ? z0 : (z0 + z1) / 2);
                var copy = Instantiate(model, at, Quaternion.Euler(0f, yaw, 0f), parent);
                if (count > 1) copy.transform.localScale = alongX == (yaw == 0f || yaw == 180f) ? new Vector3(length / count / Repeat, 1f, 1f) : new Vector3(1f, 1f, length / count / Repeat);
                // A sign has the colour of the room that it names, and the light of the corridor.
                var named = piece.Model == "room_plaque" ? TrainDressing.RoomOfSign(at.x) : piece.Room;
                TrainModels.Dress(copy, piece.Room, named);
                // What stands in an open doorway, as the glass over a door does, has the light of both rooms.
                foreach (var part in copy.GetComponentsInChildren<Renderer>(true)) part.renderingLayerMask = LightZones.At((x0 + x1) / 2, (b.Y0 + b.Y1) / 2, (z0 + z1) / 2, 0);
                // What is flat, on a wall or on the floor, has no shadow worth its price.
                if (piece.Kind == FurnitureKind.Flat || Mathf.Min(b.X1 - b.X0, b.Z1 - b.Z0) < Thin) foreach (var part in copy.GetComponentsInChildren<Renderer>(true)) part.shadowCastingMode = ShadowCastingMode.Off;
                foreach (Transform part in copy.transform)
                    if (part.name.StartsWith("sign_", StringComparison.Ordinal)) part.gameObject.SetActive(part.name == "sign_" + TrainDressing.LookOf(TrainPlan.Rooms[named]).Sign);
                    else if (part.name.StartsWith("only_", StringComparison.Ordinal)) part.gameObject.SetActive(part.name == "only_" + twin % 2);
                    else if (Array.IndexOf(Asleep, part.name) >= 0) part.gameObject.SetActive(false);
                made.Add(copy);
            }
            return made;
        }

        private static Color ColourOf(FurnitureKind kind) => kind switch
        {
            FurnitureKind.Standing => new Color(0.36f, 0.24f, 0.16f), FurnitureKind.OnWall => new Color(0.42f, 0.14f, 0.18f),
            FurnitureKind.High => new Color(0.3f, 0.26f, 0.2f), _ => new Color(0.38f, 0.12f, 0.16f)
        };
    }
}
