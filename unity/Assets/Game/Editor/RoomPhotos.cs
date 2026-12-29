using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NotMyBag.Client;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace NotMyBag.Editor
{
    /// <summary>
    /// Opened by tools/salas.ps1: dresses the train with the same code as the game, measures every piece of furniture against its box and
    /// its triangles, and takes pictures at the height of the eyes. The lamps have the numbers of Lights.cs.
    /// </summary>
    public static class RoomPhotos
    {
        private const int Width = 1920, Height = 1080;
        private const float Eyes = 1.58f, Slack = 0.002f, Kelvin = 3700f;

        private static string _root, _folder;
        private static Camera _camera;
        private static readonly List<(int Room, Light Spot, Light Fill)> Lamps = new();

        public static void Run()
        {
            try
            {
                var args = Environment.GetCommandLineArgs();
                string Arg(string key) => Array.IndexOf(args, key) is var i and >= 0 ? args[i + 1] : "";
                (_root, _folder) = (Arg("-repo"), Arg("-photos"));
                var only = Arg("-only").Split(',', StringSplitOptions.RemoveEmptyEntries).Select(o => o.Trim()).Where(o => o.Length > 0).ToArray();
                ArtLine.WriteMaterials(JsonUtility.FromJson<ArtLine.Palette>(File.ReadAllText(Path.Combine(_root, "art/palette.json"))).materials);
                foreach (var path in Models())
                {
                    if (AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).Any(m => !m || !AssetDatabase.GetAssetPath(m).StartsWith(ArtImport.Materials)))
                        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                    ArtLine.Check(path);
                }
                AssetDatabase.SaveAssets();
                ShaderUtil.allowAsyncCompilation = false;
                Build();
                Directory.CreateDirectory(_folder);
                foreach (var (name, room, eye, look, fov) in Views())
                    if (only.Length == 0 ? !name.StartsWith("peca") : only.Any(o => name.StartsWith(o, StringComparison.Ordinal))) Take(name, room, eye, look, fov);
            }
            catch (Exception e) { ArtLine.Problems.Add(e.ToString()); }
            foreach (var problem in ArtLine.Problems) Debug.LogError($"[art] ERROR {problem}");
            Debug.Log($"[art] {ArtLine.Problems.Count} problems");
            EditorApplication.Exit(ArtLine.Problems.Count == 0 ? 0 : 1);
        }

        private static IEnumerable<string> Models() => AssetDatabase.FindAssets("t:Model", new[] { ArtImport.Root.TrimEnd('/') }).Select(AssetDatabase.GUIDToAssetPath)
            .Where(p => p.Contains("/Train/") || p.Contains("/Furniture/")).OrderBy(p => p, StringComparer.Ordinal).ToList();

        private static void Build()
        {
            EditorSceneManager.OpenScene(EditorBuildSettings.scenes[0].path);
            foreach (var light in UnityEngine.Object.FindObjectsByType<Light>()) light.enabled = false;
            var train = new GameObject("train").transform;
            var leaves = new List<Transform>();
            TrainModels.Drawn.Clear();
            TrainModels.Build(train, TrainDressing.All, leaves);
            foreach (var name in TrainDressing.All.Select(d => d.Model).Distinct().Where(n => !Resources.Load<GameObject>("Art/Train/" + n))) ArtLine.Problems.Add($"no model for {name}");
            // Doors stand open in the wall, but for that of the room in the picture: see Take.
            var doors = TrainPlan.Doorways.Where(d => d.HasDoor).ToList();
            for (var i = 0; i < leaves.Count; i++) leaves[i].position += (doors[i].WallAlongX ? Vector3.right : Vector3.forward) * (i % 3 == 1 ? 0f : TrainPlan.DoorWidth);
            Measure(train);
            foreach (var box in TrainPlan.Walls().Append(new Box(0, TrainPlan.CeilingHeight, 0, TrainPlan.Length, TrainPlan.CeilingHeight + 0.1f, TrainPlan.Width))) Blocker(train, box);
            Bags(train);

            foreach (var (part, room) in TrainModels.Drawn) if (part.name != "door_transom(Clone)") part.renderingLayerMask = LightZones.Of(room);
            for (var i = 0; i < TrainPlan.Rooms.Count; i++)
                foreach (var x in TrainDressing.CeilingLamps(TrainPlan.Rooms[i]))
                {
                    var at = new Vector3(x, TrainPlan.CeilingHeight - 0.12f, TrainPlan.Rooms[i].CentreZ);
                    var spot = Lamp(LightType.Spot, at, 6.5f, 7f, uint.MaxValue);
                    (spot.spotAngle, spot.innerSpotAngle, spot.shadows) = (130f, 75f, LightShadows.Soft);
                    spot.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                    Lamps.Add((i, spot, Lamp(LightType.Point, at, 1.5f, 6f, LightZones.Of(i))));
                }
            (RenderSettings.ambientMode, RenderSettings.ambientLight, RenderSettings.reflectionIntensity, RenderSettings.fog) = (AmbientMode.Flat, new Color(0.1f, 0.11f, 0.15f), 0f, false);
            _camera = Camera.main;
            (_camera.clearFlags, _camera.backgroundColor, _camera.nearClipPlane) = (CameraClearFlags.SolidColor, new Color32(0x0E, 0x16, 0x26, 255), 0.05f);
            for (var i = 0; i < TrainPlan.Rooms.Count; i++) { On(i); Look(TrainModels.Probe(train, i), i); }
        }

        /// <summary>A probe that saw nothing would leave the brass black, and no picture would say why.</summary>
        private static void Look(ReflectionProbe probe, int room)
        {
            var sum = Color.black;
            for (var face = 0; face < 6; face++)
            {
                var small = new Texture2D(1, 1, TextureFormat.RGBAFloat, false);
                var request = AsyncGPUReadback.Request(probe.texture, Mathf.RoundToInt(Mathf.Log(probe.texture.width, 2)), 0, 1, 0, 1, face, 1, TextureFormat.RGBAFloat);
                request.WaitForCompletion();
                small.LoadRawTextureData(request.GetData<Color>());
                sum += small.GetPixel(0, 0) / 6f;
            }
            Debug.Log($"[room] reflection in {TrainPlan.Rooms[room].Name}: {sum}");
            if (sum.maxColorComponent < 0.01f) ArtLine.Problems.Add($"the reflection of {TrainPlan.Rooms[room].Name} is black");
        }

        private static Light Lamp(LightType type, Vector3 at, float intensity, float range, uint layers)
        {
            var light = new GameObject("lamp").AddComponent<Light>();
            light.transform.position = at;
            (light.type, light.intensity, light.range, light.useColorTemperature, light.colorTemperature) = (type, intensity, range, true, Kelvin);
            var more = light.GetUniversalAdditionalLightData();
            more.renderingLayers = layers;
            (more.customShadowLayers, more.shadowRenderingLayers) = (true, uint.MaxValue);
            return light;
        }

        // The game lights the rooms around too, but only six lamps have shadows there.
        private static void On(int room)
        {
            var near = TrainPlan.Doorways.Where(d => d.A == room || d.B == room).Select(d => d.Other(room)).Append(room).ToHashSet();
            var eye = TrainPlan.Rooms[room];
            var lit = Lamps.Where(l => near.Contains(l.Room)).OrderBy(l => l.Room == room ? 0 : (l.Spot.transform.position - new Vector3(eye.CentreX, 2, eye.CentreZ)).sqrMagnitude).Take(6).ToHashSet();
            foreach (var lamp in Lamps) (lamp.Spot.enabled, lamp.Fill.enabled) = (lit.Contains(lamp), lit.Contains(lamp));
        }

        private static void Blocker(Transform parent, Box b)
        {
            var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.transform.SetParent(parent);
            part.transform.position = new Vector3(b.X0 + b.X1, b.Y0 + b.Y1, b.Z0 + b.Z1) / 2;
            part.transform.localScale = new Vector3(b.X1 - b.X0, b.Y1 - b.Y0, b.Z1 - b.Z0);
            part.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.ShadowsOnly;
        }

        // Only for size: in the game they are not part of the room.
        private static void Bags(Transform parent)
        {
            var bag = Resources.Load<GameObject>("Art/suitcase");
            foreach (var room in TrainPlan.BagRooms)
                for (var place = 0; place < 2; place++)
                {
                    var (x, z) = TrainPlan.BagPlace(room, place);
                    foreach (var part in UnityEngine.Object.Instantiate(bag, new Vector3(x, 0, z), Quaternion.Euler(0, 180, 0), parent).GetComponentsInChildren<Renderer>()) part.renderingLayerMask = LightZones.Of(room);
                }
        }

        private static void Measure(Transform train)
        {
            var limits = new Dictionary<string, int>();
            foreach (var line in File.ReadAllLines(Path.Combine(_root, "docs/MODELOS.md")))
                if (Regex.Match(line, @"^\|[^|]+\| `(\w+)\.fbx` \|.*\| (\d+) \| (novo|reutiliza) \|$") is { Success: true } row && int.Parse(row.Groups[2].Value) is var limit and > 0) limits.TryAdd(row.Groups[1].Value, limit);
            // These rows count all the copies of a corridor.
            (limits["handrail_2m"], limits["room_plaque"], limits["bell_light"]) = (80, 400, 150);
            // Round china, after the first review of the pictures: the list was made for plates of eight sides.
            (limits["trial_table"], limits["sideboard"], limits["soup_tureen"]) = (2800, 2700, 1500);
            foreach (var piece in Furnishing.All)
            {
                var copies = Furniture.Put(piece, train);
                if (copies.Count == 0) { Debug.Log($"[room] {piece.Model}: no model yet"); continue; }
                var bounds = copies.SelectMany(c => c.GetComponentsInChildren<Renderer>(true)).Select(r => r.bounds).Aggregate((a, b) => { a.Encapsulate(b); return a; });
                Vector3 low = new(piece.Box.X0, piece.Box.Y0, piece.Box.Z0), high = new(piece.Box.X1, piece.Box.Y1, piece.Box.Z1), under = low - bounds.min, over = bounds.max - high;
                var out_ = Mathf.Max(under.x, under.y, under.z, over.x, over.y, over.z);
                if (out_ > Slack) ArtLine.Problems.Add($"{piece.Model} in {TrainPlan.Rooms[piece.Room].Name} leaves its box by {out_:F3} m: {under:F3} {over:F3}");
                var triangles = copies[0].GetComponentsInChildren<MeshFilter>(true).Where(f => f.gameObject.activeInHierarchy || f.name is "hand" or "bell" or "lit").Sum(f => Enumerable.Range(0, f.sharedMesh.subMeshCount).Sum(s => (int)f.sharedMesh.GetLod(s, 0).indexCount) / 3);
                var most = limits.TryGetValue(piece.Model, out var number) ? number : -1;
                if (most > 0 && triangles > most) ArtLine.Problems.Add($"{piece.Model} has {triangles} triangles, and the list allows {most}");
                Debug.Log($"[room] {piece.Model} in {TrainPlan.Rooms[piece.Room].Name}: {bounds.size:F3} in a box of {high - low:F3}, yaw {piece.Yaw}, {triangles} of {most} triangles");
            }
            var shell = TrainModels.Drawn.Where(d => d.Part.name.StartsWith("Shell")).Select(d => d.Part.GetComponent<MeshFilter>().sharedMesh).ToList();
            Debug.Log($"[room] shell: {shell.Count} meshes, {shell.Sum(m => m.subMeshCount)} draws, {shell.Sum(m => Enumerable.Range(0, m.subMeshCount).Sum(s => (int)m.GetIndexCount(s))) / 3} triangles");
        }

        private static IEnumerable<(string Name, int Room, Vector3 Eye, Vector3 Look, float Fov)> Views()
        {
            for (var i = 0; i < TrainPlan.Rooms.Count; i++)
            {
                var r = TrainDressing.Inside(TrainPlan.Rooms, i);
                var name = TrainPlan.Rooms[i].Name.Split('_', 2)[^1];
                if (r.Z0 < 1f)
                {
                    if (r.X1 - r.X0 < 2f) continue;
                    yield return ($"{name}-1", i, new Vector3(r.X0 + 0.5f, Eyes, 0.9f), new Vector3(r.X1, 1.35f, 1.05f), 70f);
                    yield return ($"{name}-2", i, new Vector3(r.X1 - 0.5f, Eyes, 0.9f), new Vector3(r.X0, 1.35f, 1.05f), 70f);
                    yield return ($"{name}-3", i, new Vector3(r.CentreX - 1.4f, Eyes, 0.45f), new Vector3(r.CentreX + 0.6f, 1.45f, 2f), 70f);
                    continue;
                }
                yield return ($"{name}-1", i, Free(r.X0 + 0.4f, r.Z0 + 0.35f), new Vector3(r.X0 + Mathf.Min(3.4f, r.X1 - r.X0), 0.95f, r.Z1 - 0.3f), 70f);
                yield return ($"{name}-2", i, Free(r.X1 - 0.4f, r.Z1 - 0.85f), new Vector3(r.X1 - Mathf.Min(3.4f, r.X1 - r.X0), 1.0f, r.Z0 + 0.5f), 70f);
                yield return ($"{name}-3", i, Free(r.X1 - 0.4f, r.Z0 + 0.35f), new Vector3(r.X1 - Mathf.Min(3.4f, r.X1 - r.X0), 0.95f, r.Z1 - 0.3f), 70f);
            }
            // Close pictures of every piece, only when asked for.
            foreach (var piece in Furnishing.All.Where(p => p.Kind != FurnitureKind.Flat).GroupBy(p => p.Model).SelectMany(g => g.Take(2).Select((p, n) => (Piece: p, Name: $"peca-{p.Model}-{n + 1}"))))
            {
                var b = piece.Piece.Box;
                var centre = new Vector3(b.X0 + b.X1, b.Y0 + b.Y1, b.Z0 + b.Z1) / 2;
                var size = new Vector3(b.X1 - b.X0, b.Y1 - b.Y0, b.Z1 - b.Z0);
                var away = Mathf.Min(2.6f, 0.5f + size.magnitude);
                var inside = TrainDressing.Inside(TrainPlan.Rooms, piece.Piece.Room);
                // From the first side that is still in the room.
                var front = new[] { 24f, -24f, 0f }.Select(a => Quaternion.Euler(0, piece.Piece.Yaw + (piece.Piece.Model == "bunk_wall" ? 90 : a), 0) * Vector3.forward * away).OrderBy(f => inside.Contains(centre.x + f.x, centre.z + f.z) ? 0 : 1).First();
                yield return (piece.Name, piece.Piece.Room, centre + front + Vector3.up * Mathf.Clamp(1.45f - centre.y, -0.3f, 0.7f), centre, 50f);
            }
            var hall = TrainPlan.Rooms[TrainPlan.Restaurant];
            yield return ("julgamento", TrainPlan.Restaurant, new Vector3(hall.CentreX, 1.6f, hall.Z0 + 0.15f), new Vector3(hall.CentreX, 1.6f, hall.Z1), 70f);
        }

        // Where somebody can really stand.
        private static Vector3 Free(float x, float z) => Paths.FreeNear(x, z) is var (at, across) ? new Vector3(at, Eyes, across) : default;

        private static void Take(string name, int room, Vector3 eye, Vector3 look, float fov)
        {
            On(room);
            _camera.transform.position = eye;
            _camera.transform.LookAt(look);
            _camera.fieldOfView = fov;
            var target = new RenderTexture(Width, Height, 32, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            _camera.targetTexture = target;
            _camera.Render();
            _camera.Render();
            RenderTexture.active = target;
            var picture = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            picture.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            File.WriteAllBytes(Path.Combine(_folder, name + ".png"), picture.EncodeToPNG());
            (RenderTexture.active, _camera.targetTexture) = (null, null);
            Debug.Log($"[room] photo {name}");
        }
    }
}
