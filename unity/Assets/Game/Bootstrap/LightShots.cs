using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using NotMyBag.Client;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace NotMyBag.Bootstrap
{
    /// <summary>Still pictures of the train, read back from the graphics card, and the time that the card takes for each.</summary>
    public sealed class LightShots
    {
        public const int Width = 1920, Height = 1080;
        private const int TimedFrames = 400;
        // Shadows fade by time, and a simple picture may take only a millisecond.
        private const float SettleSeconds = 0.9f;

        /// <summary>The same places before and after a change, so that the numbers can be compared.</summary>
        public static readonly (string Name, Vector3 From, float Yaw, float Pitch)[] Places =
        {
            ("corredor", new Vector3(0.5f, 1.58f, 0.8f), 88f, 3f),
            ("sala", At(TrainPlan.Cabin2, -1.5f, -1.4f), 42f, 12f),
            ("restaurante", At(TrainPlan.Restaurant, -3.4f, -1.45f), 66f, 7f),
            ("passagem", new Vector3(8.5f, 1.58f, 1f), 90f, 3f)
        };

        private readonly string _folder;
        private readonly RenderTexture _target;

        public LightShots(string folder)
        {
            _folder = folder;
            // As smooth as the window: a camera that draws into a texture takes the number of samples from it.
            _target = new RenderTexture(Width, Height, 32, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset asset ? asset.msaaSampleCount : 1 };
            if (folder != null) Directory.CreateDirectory(folder);
        }

        public static Vector3 At(int room, float x, float z) => new Vector3(TrainPlan.Rooms[room].CentreX + x, 1.58f, TrainPlan.Rooms[room].CentreZ + z);

        public static void Look(Vector3 from, float yaw, float pitch) => Walker.Watching = new Pose(from, Quaternion.Euler(pitch, yaw, 0f));

        /// <summary>The picture of the camera as it is now, also in a file when there is a name.</summary>
        public IEnumerator Take(string name, Action<Color32[]> use = null)
        {
            yield return new WaitForSecondsRealtime(SettleSeconds);
            Camera.main.targetTexture = _target;
            yield return null;
            yield return new WaitForEndOfFrame();
            var picture = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            RenderTexture.active = _target;
            picture.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            picture.Apply();
            RenderTexture.active = null;
            if (_folder != null && name != null) File.WriteAllBytes(Path.Combine(_folder, name + ".png"), picture.EncodeToPNG());
            // Whoever looks for a place in the picture needs the camera to have its shape still, and in the Editor the window has another.
            use?.Invoke(picture.GetPixels32());
            Camera.main.targetTexture = null;
            UnityEngine.Object.Destroy(picture);
        }

        /// <summary>The middle of the times of many frames, in milliseconds. 0 when the build does not measure them.</summary>
        public static IEnumerator Measure(Action<double> use)
        {
            yield return new WaitForSecondsRealtime(SettleSeconds);
            var times = new List<double>();
            var last = new FrameTiming[1];
            for (var i = 0; i < TimedFrames; i++)
            {
                FrameTimingManager.CaptureFrameTimings();
                if (FrameTimingManager.GetLatestTimings(1, last) > 0 && last[0].gpuFrameTime > 0) times.Add(last[0].gpuFrameTime);
                yield return null;
            }
            times.Sort();
            use(times.Count == 0 ? 0 : times[times.Count / 2]);
        }
    }
}
