using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace NotMyBag.Client
{
    /// <summary>
    /// Draws all that is outside, with one shader that no light touches, and only for the camera of the player: not for the reflections of
    /// the rooms, which would keep the weather of that moment. Models are drawn in groups from lists that change only every few seconds.
    /// </summary>
    public sealed class Scenery : IDisposable
    {
        // Which part of Outside.shader draws it. The same numbers are there.
        private enum Kind { Model, Ground, Hills, Water, Sky, Mist, Halo, Fall, Pane, Stone, Skin }

        private const float Seen = 110f, Below = -1.2f, From = -210f, To = 250f, GroundStep = 2.5f;
        private const int Transparent = 2900, Solid = 2450, Drops = 1300, HillLayers = 4, HillSteps = 240, MistLayers = 3, NoiseSize = 256;
        private static readonly float[] Rows = { 0.15f, 1f, 2.2f, 4f, 7f, 11f, 17f, 26f, 38f, 56f, 82f, 120f, 180f, 270f, 400f };
        private static readonly int KindId = Shader.PropertyToID("_Kind"), PlacesId = Shader.PropertyToID("_Places"), ShiftId = Shader.PropertyToID("_Shift"), SideId = Shader.PropertyToID("_Side");

        /// <summary>Two rows for each one: place and turn, and then size and what is lit.</summary>
        private sealed class Group
        {
            public readonly List<Vector4> Rows = new List<Vector4>();
            public readonly MaterialPropertyBlock Block = new MaterialPropertyBlock();
            public Mesh Mesh;
            public GraphicsBuffer Buffer;
            public Kind Kind;
            public int Count => Rows.Count / 2;
        }

        // The same, but what is seen through does not hide what comes after it.
        private readonly Material _solid = new Material(Resources.Load<Shader>("Outside")), _veil;
        private readonly Dictionary<string, Mesh> _models = new Dictionary<string, Mesh>();
        private readonly Dictionary<(string, int), Group> _groups = new Dictionary<(string, int), Group>();
        private readonly List<Placed> _near = new List<Placed>();
        private readonly Dictionary<int, MaterialPropertyBlock> _blocks = new Dictionary<int, MaterialPropertyBlock>();
        // A place at 0, for the parts that have no list.
        private readonly GraphicsBuffer _one = new GraphicsBuffer(GraphicsBuffer.Target.Structured, 2, 16);
        private readonly Mesh _quad = Quad(), _hills = Grid(HillSteps, 1), _ground = Grid((int)((To - From) / GroundStep), Rows.Length - 1), _stone = Grid(1, 1), _panes = Panes(), _rails = Rails(), _skin = Skin();
        private readonly Texture2D _noise = Noise(), _windows = Windows();

        public Scenery()
        {
            _veil = new Material(_solid) { renderQueue = Transparent };
            _veil.SetFloat("_DepthWrite", 0f);
            _one.SetData(new[] { Vector4.zero, new Vector4(1f, 0f) });
            Shader.SetGlobalTexture("_OutsideNoise", _noise);
            Shader.SetGlobalTexture("_OutsideWindows", _windows);
            Shader.SetGlobalVector("_OutsideTrain", new Vector4(TrainPlan.Length, TrainPlan.Width, Below, Landscape.OtherTrack));
            Shader.SetGlobalVector("_OutsideRiver", new Vector4(Landscape.RiverHalf, Landscape.BankWidth));
            Shader.SetGlobalFloatArray("_OutsideRows", Rows);
            Shader.SetGlobalVector("_OutsideGrid", new Vector4(From, GroundStep, HillSteps, Seen));
            // All of them now. The first bridge, and the first station right after the brake, would otherwise stop the picture.
            foreach (Thing thing in Enum.GetValues(typeof(Thing)))
                for (var name = 0; name < (thing == Thing.StationName ? Landscape.Names : 1); name++) _models[NameOf(thing, name)] = Baked(NameOf(thing, name));
        }

        /// <summary>How many things are in the lists now.</summary>
        public int Count => _groups.Where(g => g.Value.Kind == Kind.Model).Sum(g => g.Value.Count);
        public long Triangles => _groups.Where(g => g.Value.Kind == Kind.Model).Sum(g => g.Value.Count * (long)g.Value.Mesh.GetIndexCount(0) / 3);

        /// <summary>The land around the train, and the station if there is one.</summary>
        /// <param name="origin">Where X is 0 in the lists, along the line. The shader moves them from there.</param>
        /// <param name="station">Its middle along the line, or null.</param>
        public void Gather(Landscape land, float origin, float? station, int name, bool isPoor)
        {
            foreach (var group in _groups.Values) group.Rows.Clear();
            _near.Clear();
            for (var i = Mathf.FloorToInt((origin - Seen) / Landscape.Stretch); i * Landscape.Stretch < origin + Landscape.Stretch + TrainPlan.Length + Seen; i++) land.Fill(i, _near);
            foreach (var one in _near)
                if (!(isPoor && one.IsExtra) && !(station is { } at && Landscape.IsUnderStation(one, at))) Add(one, one.X - origin, NameOf(one.Thing, 0));
            if (station is { } middle) foreach (var one in Landscape.Station()) Add(one, one.X + middle - origin, NameOf(one.Thing, name));
            foreach (var group in _groups.Values)
            {
                if (group.Count == 0) continue;
                if (group.Buffer == null || group.Buffer.count < group.Rows.Count)
                {
                    group.Buffer?.Release();
                    group.Buffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, Mathf.NextPowerOfTwo(group.Rows.Count), 16);
                    group.Block.SetBuffer(PlacesId, group.Buffer);
                }
                group.Buffer.SetData(group.Rows);
            }
        }

        public void Draw(Camera eye, float shift, bool isDark, Weather weather, bool isPoor)
        {
            // In a tunnel its black needs to know how far the stone is, and only solid things are in that picture.
            _solid.renderQueue = isDark ? Solid : Transparent;
            for (var side = -1; side <= 1; side += 2)
            {
                if (!Sees(eye, side)) continue;
                Show(eye, Kind.Skin, side, _skin, 1, 950f);
                if (isDark)
                {
                    Show(eye, Kind.Stone, side, _stone, 1, 900f);
                    continue;
                }
                foreach (var ((_, at), group) in _groups)
                {
                    if (at != side || group.Count == 0) continue;
                    group.Block.SetFloat(ShiftId, shift);
                    group.Block.SetFloat(KindId, (float)group.Kind);
                    Show(eye, group.Block, group.Mesh, group.Count, group.Kind == Kind.Halo ? 450f : 900f);
                }
                if (side < 0) Show(eye, Kind.Model, side, _rails, 1, 880f);
                Show(eye, Kind.Ground, side, _ground, 1, 860f);
                Show(eye, Kind.Hills, side, _hills, HillLayers, 840f);
                Show(eye, Kind.Water, side, _quad, 1, 820f);
                if (weather != Weather.Clear) Show(eye, Kind.Mist, side, _quad, isPoor ? 1 : MistLayers, 500f);
                if (weather is Weather.Rain or Weather.Snow or Weather.Storm) Show(eye, Kind.Fall, side, _quad, isPoor ? Drops / 2 : Drops, 300f);
                if (weather != Weather.Clear) Show(eye, Kind.Pane, side, _panes, 1, 200f);
            }
            if (!isDark && (Sees(eye, 1) || Sees(eye, -1))) Show(eye, Kind.Sky, 0, _quad, 1, 700f);
        }

        public void Dispose()
        {
            foreach (var group in _groups.Values) group.Buffer?.Release();
            _one.Release();
            foreach (var mesh in _models.Values.Concat(new[] { _quad, _hills, _ground, _stone, _panes, _rails, _skin })) UnityEngine.Object.Destroy(mesh);
            foreach (var made in new UnityEngine.Object[] { _solid, _veil, _noise, _windows }) UnityEngine.Object.Destroy(made);
        }

        // The windows of a side are what shows it, so a camera that has none in its picture needs nothing from there.
        private static bool Sees(Camera eye, int side)
        {
            var at = eye.transform;
            var wall = side > 0 ? TrainPlan.Width : 0f;
            if ((at.position.z - wall) * side > 0f) return true;
            // The widest angle of the picture, from its middle to a corner.
            var half = Mathf.Atan(Mathf.Tan(eye.fieldOfView * Mathf.Deg2Rad / 2f) * Mathf.Sqrt(1f + eye.aspect * eye.aspect)) * Mathf.Rad2Deg;
            return eye.orthographic || Vector3.Angle(at.forward, Vector3.forward * side) < 90f + half;
        }

        /// <summary>Of its model in Resources/Art/Outside.</summary>
        public static string NameOf(Thing thing, int name) =>
            string.Concat(thing.ToString().Select((c, i) => char.IsUpper(c) ? (i > 0 ? "_" : "") + char.ToLowerInvariant(c) : c.ToString())) + (thing == Thing.StationName ? "_" + name : "");

        private void Add(in Placed one, float x, string model)
        {
            var side = one.Z > TrainPlan.Width / 2f ? 1 : -1;
            // The last number says that a wire must stay at least as wide as a pixel.
            Add(model, side, Kind.Model, new Vector4(x, Below + one.Y, one.Z, one.Yaw * Mathf.Deg2Rad), new Vector4(one.Scale, one.Thing == Thing.TelegraphWires ? 1f : 0f));
            var (height, front, size, aside) = one.Thing switch
            {
                Thing.HouseA => (1.5f, 2.6f, 1.5f, -1.9f), Thing.HouseB => (3.5f, 2.9f, 1.4f, -1.3f), Thing.Church => (3f, 3.8f, 1.8f, 3f), Thing.StreetLamp => (3.5f, 0f, 1.6f, 0f), Thing.StationLamp => (-0.6f, 0f, 1.5f, 0f),
                Thing.Signal => (4.8f, 0.2f, 0.7f, 0f), Thing.StationHouse => (2.4f, -9f, 2.6f, 0f), _ => default
            };
            if (size == 0f) return;
            var turn = Quaternion.Euler(0f, one.Yaw, 0f) * new Vector3(aside, 0f, front);
            Add("halo", side, Kind.Halo, new Vector4(x + turn.x, Below + one.Y + height, one.Z + turn.z, 0f), new Vector4(size, 0f));
        }

        private void Add(string model, int side, Kind kind, Vector4 place, Vector4 size)
        {
            if (!_groups.TryGetValue((model, side), out var group))
            {
                if (kind == Kind.Model && !_models.ContainsKey(model)) _models[model] = Baked(model);
                _groups[(model, side)] = group = new Group { Kind = kind, Mesh = kind == Kind.Model ? _models[model] : _quad };
            }
            group.Rows.Add(place);
            group.Rows.Add(size);
        }

        private void Show(Camera eye, Kind kind, int side, Mesh mesh, int count, float order)
        {
            var key = (int)kind * 3 + side;
            if (!_blocks.TryGetValue(key, out var block))
            {
                _blocks[key] = block = new MaterialPropertyBlock();
                block.SetFloat(KindId, (float)kind);
                block.SetFloat(SideId, side);
                // Rails look the same all along, so they stay where they are. They are the only model without a list.
                block.SetFloat(ShiftId, 0f);
                // Unity draws nothing at all, and says nothing, when a list that the shader names is missing.
                block.SetBuffer(PlacesId, _one);
            }
            Show(eye, block, mesh, count, order);
        }

        /// <param name="order">Under 600 it is seen through. What is drawn later has a smaller one. Unity draws from far to near, by the middle of these bounds.</param>
        private void Show(Camera eye, MaterialPropertyBlock block, Mesh mesh, int count, float order)
        {
            var how = new RenderParams(order < 600f ? _veil : _solid)
            {
                camera = eye, matProps = block, worldBounds = new Bounds(eye.transform.position + eye.transform.forward * order, Vector3.one * 3000f),
                renderingLayerMask = LightZones.Outside, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false, lightProbeUsage = LightProbeUsage.Off
            };
            Graphics.RenderMeshPrimitives(how, mesh, 0, count);
        }

        /// <summary>One mesh for the whole model, with the colour of each material in its corners. The last number is how much it shines.</summary>
        private static Mesh Baked(string name)
        {
            var model = Resources.Load<GameObject>("Art/Outside/" + name);
            List<Vector3> points = new List<Vector3>(), normals = new List<Vector3>(), all = new List<Vector3>(), turned = new List<Vector3>();
            var colours = new List<Vector4>();
            var corners = new List<int>();
            foreach (var part in model.GetComponentsInChildren<MeshFilter>())
            {
                part.sharedMesh.GetVertices(all);
                part.sharedMesh.GetNormals(turned);
                var materials = part.GetComponent<Renderer>().sharedMaterials;
                for (var s = 0; s < part.sharedMesh.subMeshCount; s++)
                {
                    var colour = (Vector4)materials[s].GetColor("_BaseColor").linear;
                    colour.w = materials[s].GetColor("_EmissionColor").maxColorComponent;
                    var moved = new Dictionary<int, int>();
                    foreach (var corner in part.sharedMesh.GetTriangles(s))
                    {
                        if (!moved.TryGetValue(corner, out var to))
                        {
                            moved[corner] = to = points.Count;
                            points.Add(part.transform.localToWorldMatrix.MultiplyPoint3x4(all[corner]));
                            normals.Add(part.transform.localToWorldMatrix.MultiplyVector(turned[corner]).normalized);
                            colours.Add(colour);
                        }
                        corners.Add(to);
                    }
                }
            }
            return Made(name, points, colours, corners, normals);
        }

        private static Mesh Made(string name, List<Vector3> points, List<Vector4> extra, List<int> corners, List<Vector3> normals = null)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(points);
            if (normals != null) mesh.SetNormals(normals);
            mesh.SetUVs(0, extra);
            mesh.SetTriangles(corners, 0);
            return mesh;
        }

        private static Mesh Quad() => Made("Quad", new List<Vector3> { new Vector3(-1f, -1f), new Vector3(1f, -1f), new Vector3(1f, 1f), new Vector3(-1f, 1f) }, Enumerable.Repeat(Vector4.zero, 4).ToList(), new List<int> { 0, 1, 2, 0, 2, 3 });

        // X and Y of a corner are its column and its row. The shader puts it in its place.
        private static Mesh Grid(int columns, int rows)
        {
            var points = new List<Vector3>();
            var corners = new List<int>();
            for (var r = 0; r <= rows; r++)
                for (var c = 0; c <= columns; c++)
                {
                    points.Add(new Vector3(c, r));
                    if (r == rows || c == columns) continue;
                    var at = r * (columns + 1) + c;
                    corners.AddRange(new[] { at, at + 1, at + columns + 2, at, at + columns + 2, at + columns + 1 });
                }
            return Made("Grid", points, Enumerable.Repeat(Vector4.zero, points.Count).ToList(), corners);
        }

        // Just beyond the outer face of the walls, or it would cover the last of the wood around a window. The numbers say where in the window a corner is, in metres, and which window.
        private static Mesh Panes()
        {
            var points = new List<Vector3>();
            var where = new List<Vector4>();
            var corners = new List<int>();
            foreach (var (x, side) in Openings())
            {
                var at = points.Count;
                foreach (var (a, b) in new[] { (-1f, 0f), (1f, 0f), (1f, 1f), (-1f, 1f) })
                {
                    points.Add(new Vector3(x + a * TrainLayout.WindowWidth / 2f, Mathf.Lerp(TrainLayout.WindowSill, TrainLayout.WindowTop, b), side > 0 ? TrainPlan.Width + TrainLayout.WallThickness + 0.002f : -TrainLayout.WallThickness - 0.002f));
                    where.Add(new Vector4(a * TrainLayout.WindowWidth / 2f, b * (TrainLayout.WindowTop - TrainLayout.WindowSill), at / 4, side));
                }
                corners.AddRange(new[] { at, at + 1, at + 2, at, at + 2, at + 3 });
            }
            return Made("Panes", points, where, corners);
        }

        // The outside of the walls, black. The wood inside has seams as thin as a hair, and through them a storm would show.
        private static Mesh Skin()
        {
            var points = new List<Vector3>();
            var corners = new List<int>();
            foreach (var w in TrainPlan.Walls().Where(w => w.X1 - w.X0 > w.Z1 - w.Z0 && (w.Z0 < -0.01f || w.Z1 > TrainPlan.Width + 0.01f)))
            {
                var (at, z) = (points.Count, w.Z0 < 0f ? w.Z0 : w.Z1);
                points.AddRange(new[] { new Vector3(w.X0, w.Y0, z), new Vector3(w.X1, w.Y0, z), new Vector3(w.X1, w.Y1, z), new Vector3(w.X0, w.Y1, z) });
                corners.AddRange(new[] { at, at + 1, at + 2, at, at + 2, at + 3 });
            }
            void Upright(float x, float z0, float z1, float y0, float y1)
            {
                corners.AddRange(new[] { 0, 1, 2, 0, 2, 3 }.Select(c => points.Count + c));
                points.AddRange(new[] { new Vector3(x, y0, z0), new Vector3(x, y0, z1), new Vector3(x, y1, z1), new Vector3(x, y1, z0) });
            }
            // The two ends of the train.
            foreach (var x in new[] { -TrainLayout.WallThickness, TrainPlan.Length + TrainLayout.WallThickness }) Upright(x, 0f, TrainPlan.Width, 0f, TrainPlan.CeilingHeight);
            // Behind the wood at both sides of a window. Along a corridor the eye goes in by a seam and out by the next window.
            foreach (var (x, side) in Openings())
                foreach (var edge in new[] { -1f, 1f })
                    Upright(x + edge * (TrainLayout.WindowWidth / 2f + 0.004f), side > 0 ? TrainPlan.Width + 0.004f : -0.004f, side > 0 ? TrainPlan.Width + TrainLayout.WallThickness : -TrainLayout.WallThickness, TrainLayout.WindowSill, TrainLayout.WindowTop);
            return Made("Skin", points, Enumerable.Repeat(Vector4.zero, points.Count).ToList(), corners);
        }

        private static IEnumerable<(float X, int Side)> Openings() =>
            TrainPlan.Walls().Where(w => Mathf.Approximately(w.Y0, TrainLayout.WindowTop)).Select(w => ((w.X0 + w.X1) / 2f, w.Z0 > TrainPlan.Width / 2f ? 1 : -1));

        private static Mesh Rails()
        {
            var points = new List<Vector3>();
            var normals = new List<Vector3>();
            var corners = new List<int>();
            foreach (var z in new[] { -0.76f, 0.72f })
                foreach (var (a, b, up) in new[] { (new Vector2(0f, 0.15f), new Vector2(0.06f, 0.15f), Vector3.up), (new Vector2(0.06f, 0.15f), new Vector2(0.06f, 0f), Vector3.forward) })
                {
                    var at = points.Count;
                    foreach (var (x, p) in new[] { (From, a), (To, a), (To, b), (From, b) })
                    {
                        points.Add(new Vector3(x, Below + p.y, -Landscape.OtherTrack + z + p.x));
                        normals.Add(up);
                    }
                    corners.AddRange(new[] { at, at + 1, at + 2, at, at + 2, at + 3 });
                }
            return Made("Rails", points, Enumerable.Repeat(new Vector4(0.16f, 0.17f, 0.19f, 0f), points.Count).ToList(), corners, normals);
        }

        /// <summary>How much light the windows throw on what is beside them: sharp and soft, for each side. It never changes, so it says nothing about any room.</summary>
        private static Texture2D Windows()
        {
            const int size = 512;
            var made = new Texture2D(size, 1, TextureFormat.RGBAHalf, false, true) { wrapMode = TextureWrapMode.Clamp };
            var openings = Openings().ToList();
            for (var i = 0; i < size; i++)
            {
                var x = Mathf.Lerp(-16f, TrainPlan.Length + 16f, (i + 0.5f) / size);
                float Sum(int side, float soft) => openings.Where(o => o.Side == side).Sum(o => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.85f + soft, 0.85f - Mathf.Min(soft, 0.6f), Mathf.Abs(x - o.X))) * 0.85f / (0.85f + soft * 0.6f));
                made.SetPixel(i, 0, new Color(Sum(1, 0.25f), Sum(1, 2.4f), Sum(-1, 0.25f), Sum(-1, 2.4f)));
            }
            made.Apply(false, true);
            return made;
        }

        /// <summary>Four different clouds of numbers from 0 to 1 that repeat without a seam. Each is finer than the one before.</summary>
        private static Texture2D Noise()
        {
            var made = new Texture2D(NoiseSize, NoiseSize, TextureFormat.RGBAHalf, true, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            var pixels = new Color[NoiseSize * NoiseSize];
            for (var channel = 0; channel < 4; channel++)
                for (var i = 0; i < pixels.Length; i++)
                {
                    float sum = 0f, weight = 0f;
                    for (int cells = 4 << channel, octave = 0; octave < 4; octave++, cells *= 2)
                    {
                        sum += Cell((float)(i % NoiseSize) / NoiseSize * cells, (float)(i / NoiseSize) / NoiseSize * cells, cells, channel * 8 + octave) / (1 << octave);
                        weight += 1f / (1 << octave);
                    }
                    pixels[i][channel] = Mathf.Clamp01((sum / weight - 0.5f) * 1.7f + 0.5f);
                }
            made.SetPixels(pixels);
            made.Apply(true, true);
            return made;

            static float Cell(float x, float y, int cells, int seed)
            {
                int x0 = (int)x, y0 = (int)y;
                float At(int a, int b) => WeatherDraw.Draw(seed, a % cells, b % cells);
                float u = Mathf.SmoothStep(0f, 1f, x - x0), v = Mathf.SmoothStep(0f, 1f, y - y0);
                return Mathf.Lerp(Mathf.Lerp(At(x0, y0), At(x0 + 1, y0), u), Mathf.Lerp(At(x0, y0 + 1), At(x0 + 1, y0 + 1), u), v);
            }
        }
    }
}
