using System;
using System.Collections;
using System.IO;
using System.Linq;
using NotMyBag.Client;
using NotMyBag.Match;
using NotMyBag.Net;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Scripting;

namespace NotMyBag.Bootstrap
{
    /// <summary>
    /// The dressed train inside the built game: every piece has its model and stays in its box, the grey boxes still stop people but are
    /// not seen, and a tunnel turns off all that glows. With -photos and a folder, and a real window, it also takes pictures.
    /// </summary>
    [Check("checkDressing", "dressed train")]
    [Preserve]
    public sealed class DressingCheck : MonoBehaviour, ICheck
    {
        private const float Slack = 0.003f, Eyes = 1.58f;
        private const int Width = 1920, Height = 1080;

        public string Problem { get; private set; }
        public string Report { get; private set; } = "";

        public IEnumerator Run(string argument)
        {
            GetComponent<Session>().HostAlone();
            var end = Time.realtimeSinceStartup + 20f;
            while (Walker.Mine == null && Time.realtimeSinceStartup < end) yield return null;
            for (var i = 0; i < 10; i++) yield return null;
            var train = FindAnyObjectByType<Train>().transform;

            var missing = TrainDressing.All.Select(d => "Train/" + d.Model).Concat(Furnishing.All.Select(p => "Furniture/" + p.Model)).Distinct().Where(m => Resources.Load<GameObject>("Art/" + m) == null).ToList();
            if (missing.Count > 0) { Problem = "no model for " + string.Join(", ", missing); yield break; }
            foreach (var piece in Furnishing.All)
            {
                var b = piece.Box;
                var room = new Bounds();
                room.SetMinMax(new Vector3(b.X0 - Slack, b.Y0 - Slack, b.Z0 - Slack), new Vector3(b.X1 + Slack, b.Y1 + Slack, b.Z1 + Slack));
                var copies = train.Cast<Transform>().Where(t => t.name == piece.Model + "(Clone)" && room.Contains(t.position)).ToList();
                if (copies.Count == 0) { Problem = $"{piece.Model} at {b.X0} is not in the train"; yield break; }
                foreach (var part in copies.SelectMany(c => c.GetComponentsInChildren<Renderer>()))
                    if (!room.Contains(part.bounds.min) || !room.Contains(part.bounds.max)) { Problem = $"{piece.Model} at {b.X0} leaves its box: {part.bounds}"; yield break; }
            }
            var walls = train.Cast<Transform>().Where(t => t.name == "Wall").ToList();
            if (walls.Any(w => w.GetComponent<Renderer>().shadowCastingMode != ShadowCastingMode.ShadowsOnly || !w.GetComponent<Collider>().enabled)) { Problem = "a grey wall is seen, or does not stop people"; yield break; }
            var leaves = train.Cast<Transform>().Count(t => t.name == "door_leaf(Clone)" && t.position.y == 0f);
            if (leaves != TrainPlan.Doorways.Count(d => d.HasDoor)) { Problem = $"{leaves} doors"; yield break; }

            var args = Environment.GetCommandLineArgs();
            var photos = Array.IndexOf(args, "-photos");
            if (photos >= 0) yield return Photos(args[photos + 1]);

            Report = $"{Furnishing.All.Count} pieces in their boxes, {TrainDressing.All.Count} on the walls, {walls.Count} hidden walls, {leaves} doors";
            // Without a graphics card every material is black.
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) { Report += ", glow not tried"; yield break; }
            if (Glowing().Length == 0) { Problem = "nothing glows with the lamps on"; yield break; }
            // It says every frame that there is no tunnel.
            GetComponent<RoundView>().enabled = false;
            GetComponent<Outside>().Dark = true;
            // The lamps take a third of a second to go out.
            yield return new WaitForSeconds(0.6f);
            if (Glowing() is { Length: > 0 } left) { Problem = "in a tunnel these still glow: " + left; yield break; }
            Report += ", all dark in a tunnel";
        }

        private static string Glowing() => string.Join(", ", TrainModels.Drawn.Where(d => d.Part != null).SelectMany(d => d.Part.sharedMaterials).Distinct()
            .Where(m => m.GetColor("_EmissionColor").maxColorComponent > 0.001f).Select(m => m.name));

        private static IEnumerator Photos(string folder)
        {
            Directory.CreateDirectory(folder);
            // The player would stand in their own pictures.
            foreach (var part in Walker.Mine.Body.GetComponentsInChildren<Renderer>()) part.forceRenderingOff = true;
            var target = new RenderTexture(Width, Height, 32, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            for (var i = 0; i < TrainPlan.Rooms.Count; i++)
            {
                var r = TrainDressing.Inside(TrainPlan.Rooms, i);
                var name = $"{i:00}-{TrainPlan.Rooms[i].Name.Split('_', 2)[^1]}";
                if (r.X1 - r.X0 < 2f)
                {
                    yield return Take(target, Path.Combine(folder, name), new Vector3(r.X0 - 1.2f, Eyes, 1f), new Vector3(r.X1, 1.35f, 1f));
                    continue;
                }
                if (r.Z0 < 1f)
                {
                    yield return Take(target, Path.Combine(folder, name + "-1"), new Vector3(r.X0 + 0.5f, Eyes, 0.9f), new Vector3(r.X1, 1.35f, 1.05f));
                    yield return Take(target, Path.Combine(folder, name + "-2"), new Vector3(r.X1 - 0.5f, Eyes, 0.9f), new Vector3(r.X0, 1.35f, 1.05f));
                    continue;
                }
                var (x, z) = Paths.FreeNear(r.X0 + 0.4f, r.Z0 + 0.35f);
                yield return Take(target, Path.Combine(folder, name + "-1"), new Vector3(x, Eyes, z), new Vector3(r.X0 + Mathf.Min(3.4f, r.X1 - r.X0), 0.95f, r.Z1 - 0.3f));
                (x, z) = Paths.FreeNear(r.X1 - 0.4f, r.Z1 - 0.85f);
                yield return Take(target, Path.Combine(folder, name + "-2"), new Vector3(x, Eyes, z), new Vector3(r.X1 - Mathf.Min(3.4f, r.X1 - r.X0), 1f, r.Z0 + 0.5f));
            }
            // Where TrialView puts its camera.
            var hall = TrainPlan.Rooms[TrainPlan.Restaurant];
            yield return Take(target, Path.Combine(folder, "julgamento"), new Vector3(hall.CentreX, 1.6f, hall.Z0 + 0.15f), new Vector3(hall.CentreX, 1.6f, hall.Z1));
            Walker.Watching = null;
        }

        private static IEnumerator Take(RenderTexture target, string file, Vector3 eye, Vector3 look)
        {
            Camera.main.fieldOfView = Walker.FieldOfView;
            Walker.Watching = new Pose(eye, Quaternion.LookRotation(look - eye));
            for (var i = 0; i < 30; i++) yield return null;
            Debug.Log($"[dressing] {Path.GetFileName(file)}: {Camera.main.fieldOfView} degrees at {Camera.main.transform.position:F2}");
            Camera.main.targetTexture = target;
            yield return null;
            yield return new WaitForEndOfFrame();
            var picture = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            RenderTexture.active = target;
            picture.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            (RenderTexture.active, Camera.main.targetTexture) = (null, null);
            File.WriteAllBytes(file + ".png", picture.EncodeToPNG());
            Destroy(picture);
        }
    }
}
