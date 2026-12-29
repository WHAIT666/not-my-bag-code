using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NotMyBag.Client;
using NotMyBag.Match;
using NotMyBag.Net;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Scripting;

namespace NotMyBag.Bootstrap
{
    /// <summary>
    /// What is outside stays outside. Without a graphics card: no model of the land reaches the train. With one: the inside of the train is
    /// the same, pixel by pixel, in all five kinds of weather, with and without lightning, and darker things are always outside.
    /// With -photos and a folder it also takes the pictures of tools/fora.ps1, and with -only just those whose name starts like that.
    /// </summary>
    [Check("checkOutside", "outside")]
    [Preserve]
    public sealed class OutsideCheck : MonoBehaviour, ICheck
    {
        private const int Width = 1920, Height = 1080, Night = 5, Station = 2, MostTriangles = 100_000;

        private static readonly Weather[] All = (Weather[])Enum.GetValues(typeof(Weather));
        private static readonly int Flat = Shader.PropertyToID("_OutsideFlat");

        private Outside _outside;
        private RenderTexture _target;
        private Color32[] _pixels;
        private string _folder, _only;

        public string Problem { get; private set; }
        public string Report { get; private set; } = "";

        public IEnumerator Run(string argument)
        {
            Clearance();
            if (Problem != null || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) yield break;
            GetComponent<Session>().HostAlone();
            for (var end = Time.realtimeSinceStartup + 20f; Walker.Mine == null && Time.realtimeSinceStartup < end;) yield return null;
            for (var i = 0; i < 30; i++) yield return null;
            // It says in every frame which station it is.
            GetComponent<RoundView>().enabled = false;
            // They breathe, so they stand where no picture looks: through open doors a corridor shows its other end.
            var last = TrainPlan.Rooms[TrainPlan.Bunks];
            Walker.Mine.PlaceAt(last.X1 - 0.6f, last.Z0 + 0.6f, 90f, 0f);
            SteadyShade();
            _outside = GetComponent<Outside>();
            _outside.Go(Night, Station);
            _target = new RenderTexture(Width, Height, 32, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var args = Environment.GetCommandLineArgs();
            string After(string key) => Array.IndexOf(args, key) is var at and >= 0 ? args[at + 1] : null;
            (_folder, _only) = (After("-photos"), After("-only"));
            if (_only == null)
            {
                yield return OtherCameras();
                foreach (var (name, eye, look) in Views()) yield return SameInside(name, eye, look);
                QualitySettings.vSyncCount = 0;
                yield return Cost();
            }
            if (_folder != null) yield return Photos();
            Debug.Log("[outside] " + Report);
        }

        // The shade in the corners has another pattern in each frame, so no two pictures would be the same. The other pattern stays still.
        private static void SteadyShade()
        {
            var volume = new GameObject("Steady shade").AddComponent<Volume>();
            (volume.isGlobal, volume.priority, volume.profile) = (true, 1000f, ScriptableObject.CreateInstance<VolumeProfile>());
            var shade = volume.profile.Add<ScreenSpaceAmbientOcclusionVolumeOverride>();
            shade.method = ScreenSpaceAmbientOcclusionNoiseMethod.InterleavedGradient;
            shade.parameters.First(p => p is ScreenSpaceAmbientOcclusionNoiseMethodParameter).overrideState = true;
        }

        // With the real models, for the numbers in LandscapeTests are only written by hand.
        private void Clearance()
        {
            var bounds = new Dictionary<string, List<Bounds>>();
            var all = new List<Placed>(Landscape.Station());
            for (var night = 1; night < 30; night++)
                for (var i = -3; i < 18; i++) new Landscape(night, 1 + night % 5).Fill(i, all);
            var nearest = float.PositiveInfinity;
            foreach (var one in all)
            {
                var name = Scenery.NameOf(one.Thing, one.Thing == Thing.StationName ? 2 : 0);
                if (!bounds.TryGetValue(name, out var parts))
                {
                    var model = Resources.Load<GameObject>("Art/Outside/" + name);
                    if (model == null) { Problem = "no model " + name; return; }
                    bounds[name] = parts = model.GetComponentsInChildren<MeshFilter>().Select(m => m.sharedMesh.bounds).ToList();
                }
                var turn = Quaternion.Euler(0f, one.Yaw, 0f);
                foreach (var part in parts)
                    for (var corner = 0; corner < 8; corner++)
                    {
                        var at = turn * (part.center + Vector3.Scale(part.extents, new Vector3((corner & 1) * 2 - 1, (corner & 2) - 1, (corner >> 1 & 2) - 1))) * one.Scale;
                        var z = one.Z + at.z;
                        var away = one.Z > 0f ? z - TrainPlan.Width - TrainLayout.WallThickness : -z - TrainLayout.WallThickness;
                        if (away < nearest) nearest = away;
                        if (away < Landscape.Clearance - 0.1f && Problem == null) Problem = $"{one.Thing} is {away:F2} m from the train";
                    }
            }
            Report = $"{all.Count} things, the nearest {nearest:F2} m from the train";
        }

        private static IEnumerable<(string Name, Vector3 Eye, Vector3 Look)> Views()
        {
            yield return ("corridor", new Vector3(0.5f, 1.58f, 0.9f), new Vector3(11f, 1.35f, 1.05f));
            var one = TrainPlan.Rooms[TrainPlan.Cabin1];
            yield return ("cabin", new Vector3(one.X0 + 0.5f, 1.58f, one.Z0 + 0.5f), new Vector3(one.CentreX + 0.4f, 1.45f, one.Z1));
            var hall = TrainPlan.Rooms[TrainPlan.Restaurant];
            yield return ("trial", new Vector3(hall.CentreX, 1.6f, hall.Z0 + 0.15f), new Vector3(hall.CentreX, 1.6f, hall.Z1));
            // Brass, varnish and curtains around one window.
            yield return ("frame", new Vector3(one.CentreX - 0.2f, 1.5f, one.Z1 - 0.9f), new Vector3(one.CentreX + 0.75f, 1.75f, one.Z1));
        }

        // The reflections of the rooms are taken by another camera, and would keep the weather of that moment for ever.
        private IEnumerator OtherCameras()
        {
            _outside.Pose(Weather.Storm, 300f, 16f, 1f);
            var other = new GameObject("Other").AddComponent<Camera>();
            other.transform.position = new Vector3(8f, 3f, 25f);
            (other.clearFlags, other.backgroundColor, other.targetTexture) = (CameraClearFlags.SolidColor, Color.black, _target);
            yield return null;
            yield return new WaitForEndOfFrame();
            Read();
            if (_pixels.Any(p => p.r + p.g + p.b > 0)) Fail("another camera sees the land");
            Destroy(other.gameObject);
        }

        private IEnumerator SameInside(string name, Vector3 eye, Vector3 look)
        {
            Walker.Watching = new Pose(eye, Quaternion.LookRotation(look - eye));
            Camera.main.targetTexture = _target;
            // Shadows fade by the time of the game, which goes slower than the clock while pictures are read.
            yield return new WaitForSeconds(2f);
            // What stays the same when all that is outside is black or white is inside.
            _outside.Pose(Weather.Clear, 300f, 16f);
            Shader.SetGlobalVector(Flat, new Vector4(0f, 0f, 0f, 1f));
            yield return Shoot();
            var black = _pixels;
            Shader.SetGlobalVector(Flat, new Vector4(0.46f, 0.46f, 0.46f, 1f));
            yield return Shoot();
            var isInside = new bool[_pixels.Length];
            int inside = 0, spilt = 0;
            for (var i = 0; i < isInside.Length; i++)
            {
                isInside[i] = Same(black[i], _pixels[i]);
                if (isInside[i]) inside++;
                else if (!ThroughWindow(i - 1) && !ThroughWindow(i + 1) && spilt++ < 6) Debug.Log($"[outside] {name}: seen at {i % Width} {Height - 1 - i / Width}, {black[i]} or {_pixels[i]}, {AtWall(i):F2} on the wall");
            }
            Shader.SetGlobalVector(Flat, Vector4.zero);
            if (spilt > 0) Fail($"{name}: the outside spills over {spilt} pixels that are not behind a window");
            if (inside < isInside.Length / 5 || inside > isInside.Length * 0.99f) Fail($"{name}: {inside} pixels inside prove little");

            var first = (Color32[])null;
            var least = float.PositiveInfinity;
            var most = 0f;
            var kinds = new HashSet<int>();
            // The first one again at the end: if that changed, something inside moves by itself.
            foreach (var weather in All.Append(Weather.Clear))
                foreach (var flash in new[] { 0f, 1f })
                {
                    _outside.Pose(weather, 300f, 16f, flash);
                    yield return Shoot();
                    first ??= _pixels;
                    int changed = 0, window = 0;
                    double light = 0, dark = 0;
                    for (var i = 0; i < _pixels.Length; i++)
                    {
                        if (isInside[i]) light += Grey(_pixels[i]);
                        else (dark, window) = (dark + Grey(_pixels[i]), unchecked(window * 31 + _pixels[i].r + _pixels[i].b * 7));
                        if (isInside[i] && !Same(first[i], _pixels[i])) changed++;
                    }
                    kinds.Add(window);
                    if (changed > 0) Fail($"{name}: {changed} pixels inside change with {weather}, lightning {flash}");
                    (light, dark) = (light / inside, dark / (isInside.Length - inside));
                    (least, most) = (Mathf.Min(least, (float)light), flash == 0f || weather == Weather.Storm ? Mathf.Max(most, (float)dark) : most);
                    // Only a storm has lightning. The others are here because nothing may change even so.
                    if (dark > light && (flash == 0f || weather == Weather.Storm)) Fail($"{name}: outside is brighter than inside with {weather}, lightning {flash}: {dark:F0} of {light:F0}");
                }
            if (kinds.Count != All.Length * 2) Fail($"{name}: only {kinds.Count} different windows, so this proves nothing");
            Report += $"; {name}: {inside} pixels inside the same 12 times, light {least:F0} inside and at most {most:F0} outside";
            Camera.main.targetTexture = null;
        }

        private static float Grey(Color32 c) => 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;
        private static bool Same(Color32 a, Color32 b) => a.r == b.r && a.g == b.g && a.b == b.b;

        // Asked for both neighbours, because far along a corridor one pixel is wider than the edge of a window.
        private static bool ThroughWindow(int pixel)
        {
            var at = AtWall(pixel);
            const float edge = 0.01f;
            return at.y > TrainLayout.WindowSill - edge && at.y < TrainLayout.WindowTop + edge && TrainPlan.Walls().Any(w => Mathf.Approximately(w.Y0, TrainLayout.WindowTop) && Mathf.Abs((w.Z0 + w.Z1) / 2f - at.z) < 0.2f && at.x > w.X0 - edge && at.x < w.X1 + edge);
        }

        // Where the line from the eye through this pixel meets the inner face of an outer wall.
        private static Vector3 AtWall(int pixel)
        {
            var ray = Camera.main.ViewportPointToRay(new Vector3((pixel % Width + 0.5f) / Width, (pixel / Width + 0.5f) / Height, 0f));
            return ray.GetPoint(((ray.direction.z > 0f ? TrainPlan.Width : 0f) - ray.origin.z) / ray.direction.z);
        }

        // The middle of many frames, with and without all that is outside, in turns, because other programs use the same card.
        private IEnumerator Cost()
        {
            foreach (var (name, eye, look) in Views().Take(3))
            {
                Walker.Watching = new Pose(eye, Quaternion.LookRotation(look - eye));
                foreach (var weather in new[] { Weather.Clear, Weather.Storm, Weather.Snow })
                {
                    using var drawn = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
                    var most = new long[2];
                    var times = new[] { new List<double>(), new List<double>() };
                    for (var turn = 0; turn < 6; turn++)
                    {
                        _outside.Pose(weather, 300f, 16f);
                        _outside.Hidden = turn % 2 != 0;
                        yield return LightShots.Measure(ms => times[turn % 2].Add(ms));
                        most[turn % 2] = Math.Max(most[turn % 2], drawn.LastValue);
                    }
                    _outside.Hidden = false;
                    Report += $"; {name} {weather} {times[0].Average():F2} ms, {times[1].Average():F2} without the outside, {most[0] / 1000} k triangles and {most[1] / 1000}";
                }
            }
            // The fullest place of a whole journey counts, not the one of the pictures.
            var fullest = 0L;
            for (var at = 0f; at < 1400f; at += Landscape.Stretch)
            {
                _outside.Pose(Weather.Clear, at, 16f, 0f, at == 0f);
                yield return null;
                yield return null;
                fullest = Math.Max(fullest, _outside.Scenery.Triangles);
            }
            if (fullest > MostTriangles) Fail($"{fullest} triangles outside at once");
            Report += $"; at most {fullest} triangles in a journey";
            _outside.Pose(Weather.Clear, 300f, 16f);
            yield return null;
            yield return null;
            var (things, triangles, high) = (_outside.Scenery.Count, _outside.Scenery.Triangles, Settings.Now.Quality);
            // Not saved: only this window sees it.
            Settings.Now.Quality = PictureQuality.Low;
            _outside.Pose(Weather.Snow, 300f, 16f);
            yield return null;
            yield return null;
            Report += $"; {things} things and {triangles} triangles on both sides, {_outside.Scenery.Count} and {_outside.Scenery.Triangles} at the lowest quality";
            if (_outside.Scenery.Count > things * 0.65f) Fail($"the lowest quality still has {_outside.Scenery.Count} of {things} things");
            Settings.Now.Quality = high;
        }

        private IEnumerator Photos()
        {
            Directory.CreateDirectory(_folder);
            var land = new Landscape(Night, Station);
            var river = Enumerable.Range(0, 2).First(land.IsRiver);
            var half = TrainPlan.Length / 2f;
            float bridge = land.MiddleOf(river) - half, village = land.MiddleOf(1 - river) - half;
            var one = TrainPlan.Rooms[TrainPlan.Cabin1];
            var bunks = TrainPlan.Rooms[TrainPlan.Luggage];
            var hall = TrainPlan.Rooms[TrainPlan.Restaurant];
            var corridor = (new Vector3(0.5f, 1.58f, 1.15f), new Vector3(9f, 1.4f, 0.1f));
            var aside = (new Vector3(5.6f, 1.6f, 1.5f), new Vector3(7.2f, 1.45f, -1.2f));
            var rails = (new Vector3(6.1f, 1.62f, 0.55f), new Vector3(7.0f, -0.4f, -3f));
            var cabin = (new Vector3(one.X0 + 0.5f, 1.58f, one.Z0 + 0.5f), new Vector3(one.CentreX + 0.4f, 1.45f, one.Z1));
            var glass = (new Vector3(one.CentreX - 0.5f, 1.55f, one.Z1 - 1.0f), new Vector3(one.CentreX + 0.25f, 1.56f, one.Z1 + 1.5f));
            var trial = (new Vector3(hall.CentreX, 1.6f, hall.Z0 + 0.15f), new Vector3(hall.CentreX, 1.6f, hall.Z1));
            foreach (var weather in All)
            {
                var name = weather.ToString().ToLowerInvariant();
                _outside.Pose(weather, 330f, 16f);
                yield return Take("tempo-" + name + "-corredor", corridor);
                yield return Take("tempo-" + name + "-sala", cabin);
                yield return Take("tempo-" + name + "-vidro", glass);
                yield return Take("tempo-" + name + "-linha", aside);
                yield return Take("tempo-" + name + "-carris", rails);
            }
            // The bolt itself, from where it is seen.
            var strike = Mathf.Rad2Deg * (WeatherDraw.Draw(Night, 72, WeatherDraw.Strike(40f)) - 0.5f) * 1.7f;
            var way = Quaternion.Euler(-4f, strike, 0f) * Vector3.forward;
            _outside.Pose(Weather.Storm, 60f, 16f, 1f);
            yield return Take("relampago-raio", (new Vector3(one.CentreX, 1.55f, one.Z1) - way * 0.8f, new Vector3(one.CentreX, 1.55f, one.Z1) + way));
            _outside.Pose(Weather.Storm, 330f, 16f, 1f);
            yield return Take("relampago-sala", cabin);
            yield return Take("relampago-vidro", glass);
            yield return Take("relampago-corredor", corridor);
            foreach (var weather in new[] { Weather.Clear, Weather.Snow })
            {
                var name = weather.ToString().ToLowerInvariant();
                _outside.Pose(weather, village, 16f);
                yield return Take($"aldeia-{name}-vidro", glass);
                yield return Take($"aldeia-{name}-julgamento", trial);
                yield return Take($"aldeia-{name}-linha", aside);
                _outside.Pose(weather, bridge, 16f);
                yield return Take($"ponte-{name}-vidro", glass);
                yield return Take($"ponte-{name}-julgamento", trial);
                yield return Take($"ponte-{name}-linha", aside);
                _outside.Pose(weather, 0f, 0f, 0f, true);
                yield return Take($"estacao-{name}-sala", cabin);
                yield return Take($"estacao-{name}-vidro", glass);
                yield return Take($"estacao-{name}-julgamento", trial);
                yield return Take($"estacao-{name}-linha", aside);
                yield return Take($"estacao-{name}-corredor", corridor);
            }
            _outside.Pose(Weather.Rain, 0f, 0f, 0f, true);
            yield return Take("estacao-rain-julgamento", trial);
            _outside.Pose(Weather.Fog, 0f, 0f, 0f, true);
            yield return Take("estacao-fog-julgamento", trial);
            for (var i = 0; i < 6; i++)
            {
                _outside.Pose(Weather.Clear, 60f + i * 137f, 16f);
                yield return Take($"viagem-{i}-vidro", glass);
                yield return Take($"viagem-{i}-linha", aside);
            }
            _outside.Dark = true;
            _outside.Pose(Weather.Clear, 330f, 16f);
            yield return Take("tunel-vidro", glass);
            yield return Take("tunel-corredor", corridor);
            _outside.Dark = false;
        }

        private IEnumerator Take(string name, (Vector3 Eye, Vector3 Look) from)
        {
            if (_only != null && !_only.Split(',').Any(name.StartsWith)) yield break;
            Walker.Watching = new Pose(from.Eye, Quaternion.LookRotation(from.Look - from.Eye));
            Camera.main.targetTexture = _target;
            yield return new WaitForSeconds(0.6f);
            yield return Shoot();
            var picture = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            picture.SetPixels32(_pixels);
            File.WriteAllBytes(Path.Combine(_folder, name + ".png"), picture.EncodeToPNG());
            Destroy(picture);
            Camera.main.targetTexture = null;
        }

        private IEnumerator Shoot()
        {
            // The first frame draws with what was told in this one.
            yield return null;
            yield return null;
            yield return new WaitForEndOfFrame();
            Read();
        }

        private void Read()
        {
            var picture = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            RenderTexture.active = _target;
            picture.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            RenderTexture.active = null;
            _pixels = picture.GetPixels32();
            Destroy(picture);
        }

        private void Fail(string problem)
        {
            if (Problem == null) Problem = problem;
            else Debug.Log($"[outside] also: {problem}");
        }
    }
}
