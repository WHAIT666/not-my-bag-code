using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Scripting;

namespace NotMyBag.Client
{
    /// <summary>
    /// Puts the pieces of TrainDressing in the train. The grey boxes of Train stay to stop people and to stop the light, but nobody sees
    /// them any more. The shell of each room is joined into one mesh, and every piece takes the wood from another place of the texture.
    /// </summary>
    [StartsWithGame, Preserve]
    public sealed class TrainModels : MonoBehaviour
    {
        private const string Folder = "Art/Train/";
        private const int ProbeSize = 128;
        private const float EyeHeight = 1.5f, ProbeEdge = 0.06f;
        // These shine as much as the lamps of their room. A ceiling does it only a little, in place of the light that a floor throws back, and signs a little, to be read from both ends of a corridor.
        private static readonly string[] Glowing =
        {
            "glass_glow", "glass_frosted", "ceiling", "sign_ink", "sign_green", "sign_bordeaux", "sign_petrol", "sign_cream", "sign_ochre", "sign_slate", "sign_violet"
        };

        private static readonly Dictionary<string, Material> Swatches = new Dictionary<string, Material>();
        private static readonly Dictionary<(int Room, string Name), Material> Owned = new Dictionary<(int, string), Material>();
        private static readonly List<Vector3> Points = new List<Vector3>(), Normals = new List<Vector3>();
        private static readonly List<Vector4> Tangents = new List<Vector4>();
        private static readonly List<Vector2> Maps = new List<Vector2>();
        private static readonly List<int> Corners = new List<int>();

        private readonly List<Transform> _leaves = new List<Transform>();
        private readonly List<Transform> _panels = new List<Transform>();
        private readonly List<(int Room, Light Light, float Full)> _lights = new List<(int, Light, float)>();
        private readonly ReflectionProbe[] _probes = new ReflectionProbe[TrainPlan.Rooms.Count];
        private readonly float[] _glow = new float[TrainPlan.Rooms.Count];
        private Train _train;

        /// <summary>Everything that these models draw, and the room whose light it has.</summary>
        public static List<(Renderer Part, int Room)> Drawn { get; } = new List<(Renderer, int)>();

        private IEnumerator Start()
        {
            _train = FindAnyObjectByType<Train>();
            Build(_train.transform, TrainDressing.All, _leaves);
            // The other components make their boxes in Start too.
            yield return null;
            var names = new HashSet<string>(TrainPlan.Rooms.Select(r => r.Name)) { "Wall", "Ceiling" };
            foreach (Transform part in _train.transform)
            {
                if (names.Contains(part.name) && part.TryGetComponent<MeshRenderer>(out var grey)) grey.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                // The bulb of Lights is inside the glass of ours.
                if (part.name == "Lamp") part.GetComponent<Renderer>().enabled = false;
                if (part.name != "Door") continue;
                _panels.Add(part);
                part.GetComponent<Renderer>().enabled = false;
                // A door is seen from both of its rooms.
                foreach (var leaf in _leaves[_panels.Count - 1].GetComponentsInChildren<Renderer>()) leaf.renderingLayerMask = part.GetComponent<Renderer>().renderingLayerMask;
            }
            foreach (var lamp in _train.GetComponentsInChildren<Light>(true))
                if (TrainPlan.RoomAt(lamp.transform.position.x, lamp.transform.position.z) is var room and >= 0) _lights.Add((room, lamp, lamp.intensity));
            // The checks run without a graphics card, and there is nothing to photograph.
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) yield break;
            for (var i = 0; i < _probes.Length; i++) _probes[i] = Probe(_train.transform, i);
        }

        // After Doors has moved its panels, and after the lamps have shaken.
        private void LateUpdate()
        {
            for (var i = 0; i < _panels.Count && i < _leaves.Count; i++) _leaves[i].position = _panels[i].position + Vector3.down * (TrainPlan.DoorHeight / 2);
            if (_lights.Count == 0) return;
            for (var i = 0; i < _glow.Length; i++) _glow[i] = 0f;
            foreach (var (room, lamp, full) in _lights) if (lamp != null && lamp.isActiveAndEnabled) _glow[room] = Mathf.Max(_glow[room], lamp.intensity / full);
            for (var i = 0; i < _glow.Length; i++) Glow(i, _glow[i]);
            // Without this, the brass would shine in a tunnel.
            for (var i = 0; i < _glow.Length; i++) if (_probes[i] != null) _probes[i].intensity = _glow[i] > 0f ? 1f : 0f;
        }

        private void OnDestroy()
        {
            Drawn.Clear();
            Owned.Clear();
        }

        /// <summary>How bright the lamps of a room look, from 0 to 1. The frosted glass over its door shows the same, and so does the ceiling.</summary>
        public static void Glow(int room, float strength)
        {
            foreach (var name in Glowing)
                if (Owned.TryGetValue((room, name), out var own)) own.SetColor("_EmissionColor", Swatch(name).GetColor("_EmissionColor") * strength);
        }

        /// <summary>Gives a model the materials of its room, and remembers it for the light.</summary>
        /// <param name="look">Another room, for a model that only has the colours of that one.</param>
        public static void Dress(GameObject model, int room, int look = -1)
        {
            foreach (var part in model.GetComponentsInChildren<Renderer>(true))
            {
                part.sharedMaterials = part.sharedMaterials.Select(m => Of(m, look < 0 ? room : look, room)).ToArray();
                part.renderingLayerMask = LightZones.Of(room);
                Drawn.Add((part, room));
            }
        }

        /// <param name="leaves">The doors, in the order of TrainPlan.</param>
        public static void Build(Transform parent, IReadOnlyList<Dressing> pieces, List<Transform> leaves)
        {
            var models = pieces.Select(p => p.Model).Distinct().ToDictionary(n => n, n => Resources.Load<GameObject>(Folder + n));
            foreach (var room in pieces.Where(p => p.Role == Role.Shell).GroupBy(p => p.Room)) Join(parent, room.Key, room.Where(p => models[p.Model] != null), models);
            foreach (var piece in pieces.Where(p => p.Role != Role.Shell))
            {
                if (models[piece.Model] == null) continue;
                var copy = Instantiate(models[piece.Model], new Vector3(piece.X, piece.Y, piece.Z), Quaternion.Euler(0f, piece.Yaw, 0f), parent);
                Dress(copy, piece.Room);
                if (piece.Role == Role.Door) leaves.Add(copy.transform);
                // The light is inside the glass.
                else foreach (var part in copy.GetComponentsInChildren<Renderer>()) part.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        /// <summary>What polished things in a room show. It is taken once, with nobody there, so it can never give anybody away.</summary>
        public static ReflectionProbe Probe(Transform parent, int index)
        {
            var room = TrainPlan.Rooms[index];
            var probe = new GameObject("Reflection").AddComponent<ReflectionProbe>();
            probe.transform.SetParent(parent, false);
            probe.transform.localPosition = new Vector3(room.CentreX, EyeHeight, room.CentreZ);
            var seen = new RenderTexture(ProbeSize, ProbeSize, 24, RenderTextureFormat.DefaultHDR) { dimension = TextureDimension.Cube, useMipMap = true };
            // A probe that draws itself needs a setting that this project turns off, and says nothing when it does not work.
            var eye = new GameObject("Eye").AddComponent<Camera>();
            eye.enabled = false;
            eye.transform.position = probe.transform.position;
            (eye.nearClipPlane, eye.farClipPlane, eye.clearFlags, eye.backgroundColor) = (0.05f, 20f, CameraClearFlags.SolidColor, Color.black);
            eye.RenderToCubemap(seen);
            DestroyImmediate(eye.gameObject);
            (probe.mode, probe.customBakedTexture, probe.boxProjection) = (ReflectionProbeMode.Custom, seen, true);
            // It fades towards its edges, and what shines is at the walls: so it reaches to the middle of them, and fades only there.
            probe.size = new Vector3(room.X1 - room.X0 + ProbeEdge, TrainPlan.CeilingHeight + ProbeEdge, room.Z1 - room.Z0 + ProbeEdge);
            probe.blendDistance = ProbeEdge / 2;
            probe.center = Vector3.up * (TrainPlan.CeilingHeight / 2 - EyeHeight);
            return probe;
        }

        private static Material Of(Material from, int room, int lamp)
        {
            var name = TrainDressing.LookOf(TrainPlan.Rooms[room]).Materials.TryGetValue(from.name, out var own) ? own : from.name;
            if (Array.IndexOf(Glowing, name) < 0) return name == from.name ? from : Swatch(name);
            if (!Owned.TryGetValue((lamp, name), out var glass) || glass == null) Owned[(lamp, name)] = glass = new Material(Swatch(name)) { name = name };
            return glass;
        }

        // Materials are not in Resources by themselves. This model is made of one piece of each.
        private static Material Swatch(string name)
        {
            if (Swatches.Count == 0) foreach (var material in Resources.Load<GameObject>(Folder + "swatches").GetComponent<Renderer>().sharedMaterials) Swatches[material.name] = material;
            return Swatches[name];
        }

        private sealed class Heap
        {
            public readonly List<Vector3> Points = new List<Vector3>(), Normals = new List<Vector3>();
            public readonly List<Vector4> Tangents = new List<Vector4>();
            public readonly List<Vector2> Maps = new List<Vector2>();
            public readonly Dictionary<Material, List<int>> Corners = new Dictionary<Material, List<int>>();
        }

        private static void Join(Transform parent, int room, IEnumerable<Dressing> pieces, Dictionary<string, GameObject> models)
        {
            var heap = new Heap();
            var count = 0;
            foreach (var piece in pieces)
            {
                var place = Matrix4x4.TRS(new Vector3(piece.X, piece.Y, piece.Z), Quaternion.Euler(0f, piece.Yaw, 0f), new Vector3(piece.AlongX, 1f, piece.AlongZ));
                // Any numbers that are far apart will do, as long as they are the same in every game.
                var shift = new Vector2(Mathf.Repeat(++count * 0.618f, 1f), Mathf.Repeat(count * 0.414f, 1f));
                foreach (var part in models[piece.Model].GetComponentsInChildren<MeshFilter>())
                    Pour(heap, part.sharedMesh, place * part.transform.localToWorldMatrix, part.GetComponent<Renderer>().sharedMaterials.Select(m => Of(m, room, room)).ToArray(), shift);
            }
            if (heap.Points.Count == 0) return;
            var mesh = new Mesh { name = "Room", indexFormat = IndexFormat.UInt32, subMeshCount = heap.Corners.Count };
            mesh.SetVertices(heap.Points);
            mesh.SetNormals(heap.Normals);
            mesh.SetTangents(heap.Tangents);
            mesh.SetUVs(0, heap.Maps);
            var index = 0;
            foreach (var corners in heap.Corners.Values) mesh.SetTriangles(corners, index++);
            mesh.UploadMeshData(true);
            var shell = new GameObject("Shell of " + TrainPlan.Rooms[room].Name);
            shell.transform.SetParent(parent, false);
            shell.AddComponent<MeshFilter>().sharedMesh = mesh;
            var drawn = shell.AddComponent<MeshRenderer>();
            drawn.sharedMaterials = heap.Corners.Keys.ToArray();
            // The grey boxes behind it already stop the light.
            drawn.shadowCastingMode = ShadowCastingMode.Off;
            drawn.renderingLayerMask = LightZones.Of(room);
            Drawn.Add((drawn, room));
        }

        private static void Pour(Heap heap, Mesh mesh, Matrix4x4 place, Material[] materials, Vector2 shift)
        {
            var start = heap.Points.Count;
            var turn = place.inverse.transpose;
            mesh.GetVertices(Points);
            mesh.GetNormals(Normals);
            mesh.GetTangents(Tangents);
            mesh.GetUVs(0, Maps);
            var shifts = new Vector2[Points.Count];
            for (var s = 0; s < mesh.subMeshCount; s++)
            {
                mesh.GetTriangles(Corners, s, 0, true);
                if (!heap.Corners.TryGetValue(materials[s], out var into)) heap.Corners[materials[s]] = into = new List<int>();
                // A pattern has to go on from one piece to the next. Wood must not.
                var repeats = HasPattern(materials[s].name);
                foreach (var corner in Corners)
                {
                    into.Add(start + corner);
                    if (!repeats) shifts[corner] = shift;
                }
            }
            for (var i = 0; i < Points.Count; i++)
            {
                heap.Points.Add(place.MultiplyPoint3x4(Points[i]));
                heap.Normals.Add(turn.MultiplyVector(Normals[i]).normalized);
                var along = place.MultiplyVector(Tangents[i]).normalized;
                heap.Tangents.Add(new Vector4(along.x, along.y, along.z, Tangents[i].w));
                heap.Maps.Add(Maps[i] + shifts[i]);
            }
        }

        private static bool HasPattern(string material) => material.StartsWith("wall_") || material.StartsWith("tile_") || material == "ceiling";
    }
}
