using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace NotMyBag.Editor
{
    /// <summary>What art/esqueleto.py promises about puppets and their clips, measured on what Unity imported.</summary>
    public static class RigLine
    {
        const string People = "/People/", Clips = ArtImport.Root + "Resources/Art/Clips/puppet.fbx";
        const int Bones = 30, MostTriangles = 12000;

        // Metres each second at which the game moves people. A clip that walks was made for one of these.
        static readonly Dictionary<string, float> Speeds = new() { ["walk"] = 3.5f, ["run"] = 5.5f, ["crouch"] = 1.8f };

        internal static AnimationClip[] AllClips() => AssetDatabase.LoadAllAssetsAtPath(Clips).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__")).OrderBy(c => c.name, StringComparer.Ordinal).ToArray();

        internal static void Check(string[] models, Action<bool, string> expect)
        {
            var clips = AllClips();
            Debug.Log($"[art] clips: {string.Join(", ", clips.Select(c => $"{c.name} {c.length:F2}s"))}");
            foreach (var path in models.Where(p => p.Contains(People)))
            {
                var puppet = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path));
                var bones = puppet.transform.Find("Puppet/Root").GetComponentsInChildren<Transform>().ToDictionary(t => t.name);
                expect(bones.Count == Bones, $"{path}: {bones.Count} bones");
                foreach (var bone in bones.Values) expect(Quaternion.Angle(bone.rotation, Quaternion.identity) < .1f, $"{path}: '{bone.name}' rests turned by {bone.rotation.eulerAngles}");
                expect(bones["Jaw"].position.z > bones["Head"].position.z && bones["Hand.L"].position.x < 0 && bones["Head"].position.y > 1, $"{path}: does not stand facing +Z");
                var body = puppet.transform.Find("body").GetComponent<SkinnedMeshRenderer>();
                var (low, high) = Reach(body);
                var triangles = puppet.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(s => s.name != "shadow").Sum(s => s.sharedMesh.triangles.Length / 3);
                expect(triangles <= MostTriangles, $"{path}: {triangles} triangles");
                Debug.Log($"[art] {path}: stands from {low:F3} to {high:F3} m, {triangles} triangles in all, {body.sharedMaterials.Length} materials");
                foreach (var clip in clips)
                {
                    foreach (var binding in AnimationUtility.GetCurveBindings(clip).Select(b => b.path).Distinct())
                        expect(puppet.transform.Find(binding), $"{path}: clip {clip.name} moves '{binding}', which is not there");
                    if (Speeds.TryGetValue(clip.name, out var speed)) expect(Slide(puppet, bones, clip, speed) < .05f, $"{path}: the feet slide in {clip.name}");
                }
                // The widest one hides the most.
                if (path.EndsWith("salesman.fbx")) foreach (var clip in clips) expect(HandsInSight(puppet, body, clip) > .3f, $"{path}: {clip.name} hides both hands");
                UnityEngine.Object.DestroyImmediate(puppet);
            }
        }

        /// <summary>
        /// The part of the better hand that shows, at the worst instant and from the worst side: from the front and from both sides of it, at
        /// 35 degrees. A point of a hand shows when nothing but the same hand stands between it and who looks.
        /// </summary>
        static float HandsInSight(GameObject puppet, SkinnedMeshRenderer body, AnimationClip clip)
        {
            const int instants = 8, points = 24;
            var (worst, where) = (1f, "");
            var side = body.sharedMesh.boneWeights.Select(w => body.bones[w.boneIndex0].name).Select(n => n is "Hand.L" or "Fingers.L" or "Index.L" ? 1 : n is "Hand.R" or "Fingers.R" or "Index.R" ? 2 : 0).ToArray();
            var triangles = body.sharedMesh.triangles;
            var mesh = new Mesh();
            for (var i = 0; i < instants; i++)
            {
                clip.SampleAnimation(puppet, clip.length * .999f * i / (instants - 1));
                body.BakeMesh(mesh, true);
                var at = mesh.vertices.Select(body.transform.TransformPoint).ToArray();
                foreach (var yaw in new[] { -35f, 0, 35 })
                {
                    var turn = Quaternion.Euler(0, -yaw, 0);
                    var seen = at.Select(p => turn * p).ToArray(); // Whoever looks is at +Z.
                    var best = new[] { 1, 2 }.Max(hand =>
                    {
                        var own = Enumerable.Range(0, seen.Length).Where(v => side[v] == hand).ToArray();
                        var picked = Enumerable.Range(0, points).Select(k => seen[own[k * own.Length / points]]).ToArray();
                        return picked.Count(p => !Covered(p, seen, triangles, side, hand)) / (float)points;
                    });
                    if (best < worst) (worst, where) = (best, $"{i * 100 / (instants - 1)}% seen from {yaw} degrees");
                }
            }
            UnityEngine.Object.DestroyImmediate(mesh);
            Debug.Log($"[art] {clip.name}: at least {worst * 100:F0}% of one hand shows, at worst at {where}");
            return worst;
        }

        static bool Covered(Vector3 p, Vector3[] at, int[] triangles, int[] side, int hand)
        {
            for (var t = 0; t < triangles.Length; t += 3)
            {
                if (side[triangles[t]] == hand) continue;
                var (a, b, c) = (at[triangles[t]], at[triangles[t + 1]], at[triangles[t + 2]]);
                if (a.z < p.z && b.z < p.z && c.z < p.z) continue;
                float u = (b.x - a.x) * (p.y - a.y) - (b.y - a.y) * (p.x - a.x), v = (c.x - b.x) * (p.y - b.y) - (c.y - b.y) * (p.x - b.x), w = (a.x - c.x) * (p.y - c.y) - (a.y - c.y) * (p.x - c.x);
                if ((u > 0 || v > 0 || w > 0) && (u < 0 || v < 0 || w < 0) || Mathf.Abs(u + v + w) < 1e-12f) continue;
                if ((v * a.z + w * b.z + u * c.z) / (u + v + w) > p.z + .004f) return true;
            }
            return false;
        }

        static (float, float) Reach(SkinnedMeshRenderer body)
        {
            var mesh = new Mesh();
            body.BakeMesh(mesh);
            var heights = mesh.vertices.Select(v => body.transform.TransformPoint(v).y).ToArray();
            return (heights.Min(), heights.Max());
        }

        /// <summary>The farthest that a sole goes over the floor while it touches it, with the body moving at the speed of the game.</summary>
        static float Slide(GameObject puppet, Dictionary<string, Transform> bones, AnimationClip clip, float speed)
        {
            const int steps = 400;
            var (worst, deepest) = (0f, 0f);
            foreach (var foot in new[] { bones["Foot.L"], bones["Foot.R"] })
            foreach (var point in new[] { new Vector3(0, -.085f, -.05f), new Vector3(0, -.085f, .13f) })
            {
                Vector3? landed = null;
                for (var i = 0; i <= steps * 2; i++)
                {
                    var time = clip.length * i / steps;
                    clip.SampleAnimation(puppet, Mathf.Repeat(time, clip.length));
                    var at = foot.TransformPoint(point) + Vector3.forward * (speed * time);
                    deepest = Mathf.Min(deepest, at.y);
                    if (at.y > .012f) { landed = null; continue; }
                    landed ??= at;
                    worst = Mathf.Max(worst, Vector3.ProjectOnPlane(at - landed.Value, Vector3.up).magnitude);
                }
            }
            Debug.Log($"[art] {clip.name} at {speed} m/s: the sole slides {worst * 100:F1} cm at most and goes {-deepest * 100:F1} cm into the floor");
            return worst;
        }
    }

    /// <summary>Pictures of the puppets as the game draws them, and one film of each clip. Opened by tools/bonecos.ps1.</summary>
    public static partial class RigPhotos
    {
        static readonly string[] Passengers = { "widow", "salesman", "conductor", "nurse" };
        static readonly Color[] Seats = { new Color32(0x14, 0x98, 0xF8, 255), new Color32(0x2C, 0x80, 0x68, 255), new Color32(0xF8, 0xEC, 0x74, 255), new Color32(0xE6, 0x74, 0x14, 255), new Color32(0x80, 0x5C, 0x8C, 255), new Color32(0xF8, 0xB0, 0xC8, 255) };

        // The instant of each clip that says what it is.
        static readonly (string Clip, float At)[] Poses =
        {
            ("idle", 0), ("walk", .02f), ("run", .02f), ("crouch", 0), ("open_bag", .62f), ("bag_put_take", .5f), ("carry_large", 0), ("carry_tray", 0),
            ("serve", .5f), ("hand_over", .5f), ("point", .8f), ("show_hands", .45f), ("shrug", .5f), ("sit", 0), ("convicted", 1), ("lantern", 0)
        };

        static string _folder;
        static Dictionary<string, AnimationClip> _clips;
        static Camera _camera;

        public static void Run()
        {
            var code = 1;
            try
            {
                var args = Environment.GetCommandLineArgs();
                string Arg(string key) => Array.IndexOf(args, key) is var i && i >= 0 ? args[i + 1] : "";
                _folder = Arg("-artPhotos");
                _clips = RigLine.AllClips().ToDictionary(c => c.name);
                var only = Arg("-only").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
                foreach (var (name, take) in new (string, Action)[] { ("lado", SideBySide), ("caras", Faces), ("silhuetas", Outlines), ("poses", Sheet), ("maos", Hands), ("fiscal", Inspector), ("clipes", Films) })
                    if (only.Length == 0 || only.Contains(name)) take();
                code = 0;
            }
            catch (Exception e) { Debug.LogException(e); }
            EditorApplication.Exit(code);
        }

        static void Stage(Vector3 at, float reach, bool room = true)
        {
            ShaderUtil.allowAsyncCompilation = false;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            var pipeline = new SerializedObject(GraphicsSettings.currentRenderPipeline);
            pipeline.FindProperty("m_AdditionalLightsShadowResolutionTierHigh").intValue = 2048;
            pipeline.FindProperty("m_AdditionalLightsShadowmapResolution").intValue = 4096;
            pipeline.ApplyModifiedPropertiesWithoutUndo();
            _camera = new GameObject("camera").AddComponent<Camera>();
            (_camera.nearClipPlane, _camera.clearFlags, _camera.backgroundColor) = (.05f, CameraClearFlags.SolidColor, new Color(.75f, .74f, .72f));
            if (!room) return;
            ArtPhoto.Slab(new Vector3(0, -.05f, 0), new Vector3(14, .1f, 14), "wood_dark");
            ArtPhoto.Slab(new Vector3(0, 3, -1.6f), new Vector3(14, 6, .1f), "paint_green");
            ArtPhoto.Slab(new Vector3(0, .5f, -1.53f), new Vector3(14, 1, .06f), "wood_walnut");
            ArtPhoto.Slab(new Vector3(0, 1.02f, -1.5f), new Vector3(14, .05f, .12f), "wood_dark");
            ArtPhoto.Panel(at + new Vector3(-3, 2.2f, 3) * reach, at, reach * 1.6f, new Color(1, .72f, .42f) * 4);
            ArtPhoto.Panel(at + new Vector3(3, 1.2f, 3) * reach, at, reach * 1.2f, new Color(.45f, .6f, 1) * 1.5f);
            ArtPhoto.Spot(at + new Vector3(-1.5f, 1.9f, 2.6f) * reach, at, new Color(1, .87f, .72f), 34 * reach * reach);
            ArtPhoto.Spot(at + new Vector3(2.6f, 1.6f, -.6f) * reach, at, new Color(.55f, .7f, 1), 15 * reach * reach);
            (RenderSettings.ambientMode, RenderSettings.ambientSkyColor) = (AmbientMode.Trilight, new Color(.42f, .38f, .35f));
            (RenderSettings.ambientEquatorColor, RenderSettings.ambientGroundColor) = (new Color(.30f, .26f, .23f), new Color(.16f, .12f, .10f));
            var probe = new GameObject("probe").AddComponent<ReflectionProbe>();
            probe.transform.position = at + Vector3.up * .6f;
            (probe.size, probe.resolution, probe.hdr) = (Vector3.one * 30, 256, true);
            (probe.mode, probe.refreshMode, probe.timeSlicingMode) = (ReflectionProbeMode.Realtime, ReflectionProbeRefreshMode.ViaScripting, ReflectionProbeTimeSlicingMode.NoTimeSlicing);
            probe.RenderProbe();
        }

        static GameObject Put(string who, int seat, Vector3 at, float yaw, string clip = "idle", float when = 0, bool dirty = false)
        {
            var model = Resources.Load<GameObject>("Art/People/" + who);
            var puppet = UnityEngine.Object.Instantiate(model, at, Quaternion.Euler(0, yaw, 0));
            foreach (var skin in puppet.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                skin.forceMatrixRecalculationPerRender = true;
                skin.updateWhenOffscreen = true;
                skin.gameObject.SetActive(skin.name.StartsWith("stain_") ? dirty : !skin.name.StartsWith("badge_") || skin.name == "badge_" + seat);
                skin.sharedMaterials = skin.sharedMaterials.Select(m => m.name == "player" ? new Material(m) { color = (Seats[seat].linear / .6f).gamma } : m).ToArray();
            }
            Pose(puppet, clip, when);
            return puppet;
        }

        static void Pose(GameObject puppet, string clip, float when) => _clips[clip].SampleAnimation(puppet, Mathf.Min(when, .9999f) * _clips[clip].length);

        static void Look(Vector3 from, Vector3 to, float view)
        {
            _camera.transform.position = from;
            _camera.transform.LookAt(to);
            _camera.fieldOfView = view;
        }

        static Texture2D Shoot(int width, int height)
        {
            var big = RenderTexture.GetTemporary(width * 2, height * 2, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB, 4);
            var small = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            _camera.targetTexture = big;
            _camera.Render();
            _camera.targetTexture = null;
            Graphics.Blit(big, small);
            var picture = new Texture2D(width, height, TextureFormat.RGB24, false);
            RenderTexture.active = small;
            picture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            RenderTexture.active = null;
            RenderTexture.ReleaseTemporary(big);
            RenderTexture.ReleaseTemporary(small);
            return picture;
        }

        static void Save(Texture2D picture, string name)
        {
            var file = Path.Combine(_folder, name + ".png");
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.WriteAllBytes(file, picture.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(picture);
            Debug.Log($"[art] photo {file}");
        }

        /// <summary>A piece of a picture, each pixel drawn several times so that people see what a player sees.</summary>
        static Texture2D Crop(Texture2D from, int x, int y, int width, int height, int times)
        {
            var piece = new Texture2D(width * times, height * times, TextureFormat.RGB24, false);
            for (var i = 0; i < piece.width; i++)
            for (var j = 0; j < piece.height; j++) piece.SetPixel(i, j, from.GetPixel(x + i / times, y + j / times));
            piece.Apply();
            return piece;
        }

        static void SideBySide()
        {
            foreach (var (name, yaw) in new[] { ("bonecos-frente", 0f), ("bonecos-34", -38f), ("bonecos-costas", 160f) })
            {
                Stage(new Vector3(0, .9f, 0), 1.7f);
                for (var i = 0; i < 4; i++) Put("puppet_" + Passengers[i], i, new Vector3(1.2f - i * .8f, 0, 0), yaw, "idle", i * .23f);
                Look(new Vector3(0, 1.25f, 5.4f), new Vector3(0, .84f, 0), 24);
                Save(Shoot(2000, 1200), name);
            }
        }

        static void Faces()
        {
            foreach (var (name, yaw, open) in new[] { ("caras-frente", 0f, false), ("caras-34", -40f, false), ("caras-boca", -20f, true) })
            {
                Stage(new Vector3(0, 1.4f, 0), 1.2f);
                for (var i = 0; i < 4; i++)
                {
                    var bones = Put("puppet_" + Passengers[i], i, new Vector3(.93f - i * .62f, 0, 0), yaw, "idle", .1f).GetComponentsInChildren<Transform>().ToDictionary(t => t.name);
                    if (!open) continue;
                    // As far as Puppet.cs opens a mouth, and two of them in the middle of a blink.
                    bones["Jaw"].localRotation = Quaternion.Euler(15, 0, 0);
                    if (i % 2 == 0) bones["Lids"].localRotation = Quaternion.Euler(65, 0, 0);
                }
                Look(new Vector3(0, 1.5f, 4.2f), new Vector3(0, 1.42f, 0), 11);
                Save(Shoot(2400, 760), name);
            }
        }

        /// <summary>At 10 m with the game's camera: black on grey, and with their colours.</summary>
        static void Outlines()
        {
            foreach (var black in new[] { true, false })
            {
                Stage(new Vector3(0, .9f, 0), 1.7f, !black);
                for (var i = 0; i < 4; i++)
                {
                    var puppet = Put("puppet_" + Passengers[i], i, new Vector3(1.35f - i * .9f, 0, 0), 25, "idle");
                    if (black) foreach (var skin in puppet.GetComponentsInChildren<SkinnedMeshRenderer>()) skin.sharedMaterials = skin.sharedMaterials.Select(_ => new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = Color.black }).ToArray();
                }
                Look(new Vector3(0, 1.58f, 10), new Vector3(0, 1.58f, 0), 70);
                var seen = Shoot(1920, 1080);
                Save(Crop(seen, 960 - 200, 540 - 135, 400, 170, 4), black ? "silhuetas-10m" : "bonecos-10m");
            }
        }

        static void Sheet()
        {
            const int wide = 400, high = 500, across = 8;
            Stage(new Vector3(0, .9f, 0), 1.5f);
            var sheet = new Texture2D(wide * across, high * 2, TextureFormat.RGB24, false);
            for (var i = 0; i < Poses.Length; i++)
            {
                var (clip, at) = Poses[i];
                var puppet = Put("puppet_" + Passengers[i % 4], i % 4, Vector3.zero, -28, clip, at);
                Look(new Vector3(0, 1.15f, 5), new Vector3(0, .85f, 0), 24);
                var one = Shoot(wide, high);
                sheet.SetPixels(i % across * wide, (1 - i / across) * high, wide, high, one.GetPixels());
                UnityEngine.Object.DestroyImmediate(one);
                UnityEngine.Object.DestroyImmediate(puppet);
            }
            Save(sheet, "poses");
        }

        /// <summary>Clean and dirty at 5 m, cut from a picture of 1920 by 1080 with the game's camera.</summary>
        static void Hands()
        {
            Stage(new Vector3(0, 1, 0), 1.6f);
            for (var i = 0; i < 4; i++) Put("puppet_" + Passengers[i], i, new Vector3(1.35f - i * .9f, 0, 0), 0, "show_hands", .45f + .5f * (i / 2), i % 2 == 1);
            Look(new Vector3(0, 1.58f, 5), new Vector3(0, 1.3f, 0), 70);
            var seen = Shoot(1920, 1080);
            Save(Crop(seen, 960 - 340, 540 - 120, 680, 300, 3), "maos-5m");
            Look(new Vector3(0, 1.2f, 3.2f), new Vector3(0, 1.12f, 0), 40);
            Save(Shoot(2000, 1000), "maos-perto");
        }

        static void Inspector()
        {
            // As tall as the game makes him, behind a door of the train, with no light but his own.
            const float large = 1.235f, wide = .45f, high = 2, wall = 3;
            foreach (var night in new[] { true, false })
            {
                Stage(new Vector3(0, 1.1f, 0), 1.7f, false);
                foreach (var (at, size, look) in new[]
                {
                    (new Vector3(-1.5f - wide, wall / 2, 0), new Vector3(3, wall, .12f), "paint_green"), (new Vector3(1.5f + wide, wall / 2, 0), new Vector3(3, wall, .12f), "paint_green"), (new Vector3(0, (wall + high) / 2, 0), new Vector3(wide * 2, wall - high, .12f), "paint_green"),
                    (new Vector3(-wide - .04f, high / 2, .02f), new Vector3(.09f, high, .16f), "wood_walnut"), (new Vector3(wide + .04f, high / 2, .02f), new Vector3(.09f, high, .16f), "wood_walnut"), (new Vector3(0, high + .05f, .02f), new Vector3(wide * 2 + .18f, .1f, .16f), "wood_walnut"),
                    (new Vector3(-1.5f - wide, .5f, .04f), new Vector3(2.9f, 1, .12f), "wood_walnut"), (new Vector3(1.5f + wide, .5f, .04f), new Vector3(2.9f, 1, .12f), "wood_walnut"), (new Vector3(0, -.05f, 0), new Vector3(8, .1f, 8), "wood_dark"), (new Vector3(0, 1.5f, -2.4f), new Vector3(8, 3, .1f), "paint_green")
                }) ArtPhoto.Slab(at, size, look);
                var man = Put("inspector", 0, new Vector3(0, 0, night ? -.32f : .45f), 0, "lantern");
                man.transform.localScale = Vector3.one * large;
                if (!night) Put("puppet_widow", 0, new Vector3(-.95f, 0, .75f), 35);
                var flame = man.GetComponentsInChildren<Transform>().First(t => t.name == "Prop.L");
                var light = new GameObject("flame").AddComponent<Light>();
                (light.type, light.color, light.intensity, light.range, light.shadows) = (LightType.Point, new Color(1, .72f, .42f), night ? 3.2f : 2, 8, LightShadows.Soft);
                light.transform.position = flame.position + new Vector3(-.04f, -.24f, .16f);
                ArtPhoto.Spot(new Vector3(-1.8f, 2.6f, 3.5f), new Vector3(0, 1.1f, 0), night ? new Color(.5f, .62f, 1) : new Color(1, .87f, .72f), night ? 5 : 60);
                (RenderSettings.ambientMode, RenderSettings.ambientLight) = (AmbientMode.Flat, night ? new Color(.05f, .06f, .09f) : new Color(.3f, .27f, .25f));
                Look(new Vector3(.25f, 1.5f, 4.1f), new Vector3(0, 1.12f, 0), 38);
                Save(Shoot(1400, 1400), night ? "fiscal-porta" : "fiscal-tamanho");
            }
        }

        static void Films()
        {
            const int rate = 30;
            Stage(new Vector3(0, .9f, 0), 1.5f);
            Look(new Vector3(0, 1.15f, 5), new Vector3(0, .85f, 0), 24);
            foreach (var clip in _clips.Values)
            {
                var puppet = Put(clip.name == "lantern" ? "inspector" : "puppet_" + Passengers[Array.FindIndex(Poses, p => p.Clip == clip.name) % 4], Array.FindIndex(Poses, p => p.Clip == clip.name) % 4, Vector3.zero, -32);
                var folder = Path.Combine(_folder, "clipes", clip.name);
                Directory.CreateDirectory(folder);
                var frames = Mathf.RoundToInt(clip.length * rate);
                for (var i = 0; i <= frames; i++)
                {
                    clip.SampleAnimation(puppet, Mathf.Min(i / (float)rate, clip.length - .0001f));
                    var one = Shoot(560, 700);
                    File.WriteAllBytes(Path.Combine(folder, $"{i:000}.jpg"), one.EncodeToJPG(92));
                    UnityEngine.Object.DestroyImmediate(one);
                }
                UnityEngine.Object.DestroyImmediate(puppet);
            }
            Debug.Log("[art] films drawn");
        }
    }
}
