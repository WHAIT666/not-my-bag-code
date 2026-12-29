using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NotMyBag.Client;
using NotMyBag.Host;
using NotMyBag.Match;
using NotMyBag.Net;
using NotMyBag.Rules;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Scripting;

namespace NotMyBag.Bootstrap
{
    /// <summary>
    /// Measures the picture with six people in it, against docs/DESENHO.md, section 9. It needs a real window: see tools/perf.ps1.
    /// One host and five copies of the body in the same game, because six windows would share the graphics card and spoil the numbers.
    /// </summary>
    [Check("checkPerf", "performance")]
    [Preserve]
    public sealed class PerfCheck : MonoBehaviour, ICheck
    {
        private const int Others = 5, WarmUpSeconds = 4, SecondsEach = 16;
        private const float SlowMs = 10f;

        [Serializable]
        public sealed class Result
        {
            public string place, device, size;
            public int frames;
            // Milliseconds. The processor is the slower of its two threads, without waits.
            public float gpu, cpu, frame99, worst;
            public long triangles, drawCalls, shadowCasters, memoryMb, garbagePerFrame;
        }

        [Serializable]
        private sealed class All { public List<Result> results = new List<Result>(); }

        private readonly List<Transform> _people = new List<Transform>();
        private readonly List<Puppet> _puppets = new List<Puppet>();
        private readonly List<string> _slow = new List<string>();
        private Vector3 _middle;
        private float _along;

        public string Problem { get; private set; }
        public string Report { get; private set; } = "";

        public IEnumerator Run(string argument)
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            GetComponent<TableHost>().DealAtOnce = true;
            GetComponent<Session>().HostAlone();
            var end = Time.realtimeSinceStartup + 20f;
            while (PlayerLink.View.Bags.Count == 0 && Time.realtimeSinceStartup < end) yield return null;
            if (PlayerLink.View.Bags.Count == 0) { Problem = "the bags were not dealt"; yield break; }
            for (var i = 1; i <= Others; i++)
            {
                var body = Puppet.Create(Puppet.Passengers[i % Puppet.Passengers.Length], new GameObject("Person").transform, i);
                _puppets.Add(body);
                _people.Add(body.transform.parent);
                foreach (var part in body.GetComponentsInChildren<Renderer>(true)) FindAnyObjectByType<Lights>().Follow(part);
                // Each with another large item, which is the most that a round can show.
                var kind = Enumerable.Range(0, ItemKinds.All.Count).Where(k => ItemKinds.All[k].Size == ItemSize.Large).ElementAt(i);
                ItemModels.Hold(ItemModels.Item(kind, FindAnyObjectByType<Train>()), kind, body.Bone("Prop.R"), false);
            }
            var all = new All();
            var restaurant = TrainPlan.Rooms[TrainPlan.Restaurant];
            yield return Measure(all, "corridor", new Vector3(0.6f, 0f, 1f), 90f, new Vector3(9f, 0f, 1f), 6f);
            yield return Parts();
            yield return Measure(all, "restaurant", new Vector3(restaurant.X0 + 0.6f, 0f, restaurant.CentreZ), 90f, new Vector3(restaurant.CentreX + 0.5f, 0f, restaurant.CentreZ), 2f);
            yield return Measure(all, "bunks", new Vector3(TrainPlan.Rooms[TrainPlan.Bunks].X0 + 0.5f, 0f, 2.6f), 60f, new Vector3(TrainPlan.Rooms[TrainPlan.Bunks].CentreX, 0f, 3.9f), 1.5f);
            File.WriteAllText(Path.Combine(Application.dataPath, "..", "perf.json"), JsonUtility.ToJson(all, true));
            File.WriteAllLines(Path.Combine(Application.dataPath, "..", "perf-lentas.csv"), _slow);
            foreach (var r in all.results)
            {
                Report += $"{r.place}: gpu {r.gpu:F2} cpu {r.cpu:F2} 99% {r.frame99:F1} worst {r.worst:F1} ms, {r.triangles / 1000} k triangles, {r.shadowCasters} shadow casters, {r.memoryMb} MB, {r.garbagePerFrame} B/frame; ";
                Limit(r, "gpu", r.gpu, 4f);
                Limit(r, "cpu", r.cpu, 5f);
                Limit(r, "99%", r.frame99, 7f);
                Limit(r, "worst", r.worst, 25f);
                Limit(r, "triangles", r.triangles, 800_000);
                Limit(r, "memory", r.memoryMb, 2048);
            }
            if (Problem != null) Problem += " | " + Report;
        }

        /// <summary>What the triangles of the corridor are made of: how many go away with each group of things. In the same place, right after measuring it.</summary>
        private IEnumerator Parts()
        {
            var lights = FindAnyObjectByType<Lights>();
            var drawn = FindObjectsByType<Renderer>().Where(r => r.enabled && !r.forceRenderingOff).ToList();
            var people = drawn.Where(r => r.GetComponentInParent<Puppet>() != null).ToList();
            var outside = drawn.Where(r => LightZones.Of(-1) == r.renderingLayerMask).ToList();
            var rest = drawn.Except(people).Except(outside).ToList();
            long all = 0, now = 0;
            yield return Count(n => all = n);
            foreach (var (name, group) in new[] { ("people", people), ("outside", outside), ("train and things", rest) })
            {
                foreach (var part in group) part.forceRenderingOff = true;
                yield return Count(n => now = n);
                foreach (var part in group) part.forceRenderingOff = false;
                Report += $"{name} {(all - now) / 1000} k of {all / 1000}, ";
            }
            var limit = lights.ShadowLimit;
            lights.ShadowLimit = 0;
            yield return Count(n => now = n);
            lights.ShadowLimit = limit;
            Report += $"shadows {(all - now) / 1000} k; ";
        }

        private static IEnumerator Count(Action<long> tell)
        {
            using var triangles = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
            yield return new WaitForSecondsRealtime(0.6f);
            long sum = 0;
            for (var i = 0; i < 20; i++)
            {
                yield return null;
                sum += triangles.LastValue;
            }
            tell(sum / 20);
        }

        private void Limit(Result r, string what, float got, float most)
        {
            // Zero means that the driver told nothing, and that must not pass for fast.
            if (got > most || (got <= 0f && what != "memory")) Problem = (Problem == null ? "" : Problem + ", ") + $"{r.place} {what} {got:F2} of {most}";
        }

        private IEnumerator Measure(All all, string place, Vector3 eye, float yaw, Vector3 middle, float along)
        {
            (_middle, _along) = (middle, along);
            Walker.Mine.PlaceAt(eye.x, eye.z, yaw, 8f);
            Walker.Mine.Driver = () => new WalkInput { Yaw = yaw, Pitch = 8f };
            yield return new WaitForSecondsRealtime(WarmUpSeconds);
            using var triangles = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
            using var calls = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            using var casters = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Shadow Casters Count");
            using var memory = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "System Used Memory");
            using var garbage = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            List<float> gpu = new List<float>(60000), cpu = new List<float>(60000), frames = new List<float>(60000);
            long shadows = 0, drawn = 0, waste = 0;
            // The counter sometimes adds up two pictures, so the highest number would be twice the truth.
            var counted = new List<float>(60000);
            var timing = new FrameTiming[1];
            var end = Time.realtimeSinceStartup + SecondsEach;
            while (Time.realtimeSinceStartup < end)
            {
                yield return null;
                FrameTimingManager.CaptureFrameTimings();
                frames.Add(Time.unscaledDeltaTime * 1000f);
                // By the clock that every program of this PC shares, for tools/perf-testemunha.ps1.
                if (Time.unscaledDeltaTime > SlowMs / 1000f) _slow.Add($"{System.Diagnostics.Stopwatch.GetTimestamp()};{(Time.unscaledDeltaTime * 1000f).ToString("F1", System.Globalization.CultureInfo.InvariantCulture)};{place}");
                if (FrameTimingManager.GetLatestTimings(1, timing) == 0) continue;
                gpu.Add((float)timing[0].gpuFrameTime);
                cpu.Add((float)Math.Max(timing[0].cpuMainThreadFrameTime, timing[0].cpuRenderThreadFrameTime));
                counted.Add(triangles.LastValue);
                shadows = Math.Max(shadows, casters.LastValue);
                drawn = Math.Max(drawn, calls.LastValue);
                waste += garbage.LastValue;
            }
            all.results.Add(new Result
            {
                place = place, device = SystemInfo.graphicsDeviceName, size = $"{Screen.width}x{Screen.height}", frames = frames.Count,
                gpu = At(gpu, 0.5f), cpu = At(cpu, 0.5f), frame99 = At(frames, 0.99f), worst = At(frames, 1f),
                triangles = (long)At(counted, 0.5f), drawCalls = drawn, shadowCasters = shadows, memoryMb = memory.LastValue >> 20, garbagePerFrame = waste / Math.Max(1, frames.Count)
            });
        }

        private static float At(List<float> values, float part)
        {
            if (values.Count == 0) return 0f;
            var sorted = values.OrderBy(v => v).ToList();
            return sorted[Mathf.Min(sorted.Count - 1, (int)(sorted.Count * part))];
        }

        // They walk to and fro, so that shadows and lights cannot rest.
        private void Update()
        {
            for (var i = 0; i < _people.Count; i++)
            {
                var phase = Time.time * 0.6f + i * 1.3f;
                _people[i].SetPositionAndRotation(_middle + new Vector3(Mathf.Sin(phase) * _along / 2f, 0f, Mathf.Lerp(-0.7f, 0.7f, i / (Others - 1f))), Quaternion.Euler(0f, Mathf.Cos(phase) > 0f ? 90f : 270f, 0f));
                _puppets[i].Show(new PuppetState { HasLarge = true, Velocity = new Vector3(Mathf.Cos(phase) * 0.6f * _along / 2f, 0f, 0f) }, Time.deltaTime);
            }
        }
    }
}
