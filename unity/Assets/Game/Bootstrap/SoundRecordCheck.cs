using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NotMyBag.Audio;
using NotMyBag.Client;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Scripting;

namespace NotMyBag.Bootstrap
{
    /// <summary>
    /// Plays every sound of the list through the game's own player and records what comes out, with nothing on the loudspeakers. Each must be as loud
    /// as docs/SONS.md says, and a loop must go around without a jump or a hole. The recording stays beside the game, in sound.wav.
    /// </summary>
    [Check("checkSound", "sound")]
    [Preserve]
    public sealed class SoundRecordCheck : MonoBehaviour, ICheck
    {
        private const float Gap = 0.2f, AroundSeam = 1f, TooFar = 3f;

        private readonly List<float> _heard = new List<float>();
        private int _channels, _rate;

        public string Problem { get; private set; }
        public string Report { get; private set; } = "";

        public IEnumerator Run(string argument)
        {
            var player = SoundPlayer.Current;
            while (!player.IsReady) yield return null;
            (_rate, _channels) = (AudioSettings.outputSampleRate, AudioSettings.speakerMode == AudioSpeakerMode.Mono ? 1 : 2);
            // Each picture counts as a 25th of a second, however fast it comes: four minutes of sound take less than one.
            Time.captureDeltaTime = 0.04f;
            Application.targetFrameRate = -1;
            if (!AudioRenderer.Start()) { Problem = "Unity does not record here"; yield break; }
            var wrong = new List<string>();
            // Those that push the others down come last.
            foreach (var sound in SoundList.All.OrderBy(s => Mix.GroupOf(s.Name) is Group.Gong or Group.Bell or Group.Latch or Group.Voices ? 1 : 0).ThenBy(s => s.Name == "inspector_gong"))
            {
                yield return Record(Gap);
                var from = _heard.Count;
                player.Play(sound.Name);
                var source = player.GetComponentsInChildren<AudioSource>().FirstOrDefault(s => s.isPlaying);
                if (source == null) { wrong.Add($"{sound.Name} does not play"); continue; }
                while (source.clip.loadState == AudioDataLoadState.Loading) yield return Record(0.04f);
                var seam = 0;
                if (sound.Loops)
                {
                    // Long ones are read from the disk, and need a moment after a jump.
                    source.time = source.clip.length - 2f * AroundSeam;
                    yield return Record(3f * AroundSeam);
                    seam = from + (int)(2f * AroundSeam * _rate) * _channels;
                }
                else yield return Record(source.clip.length + 0.05f);
                var part = _heard.GetRange(from, _heard.Count - from);
                var db = 20f * Mathf.Log10(Mathf.Max(1e-6f, sound.Loops || Mix.GroupOf(sound.Name) == Group.Music ? Loudness(part, 0, part.Count) : Loudest(part)));
                db -= Mix.OneChannelDb;
                if (Mathf.Abs(db - sound.Level) > TooFar + (sound.Loops ? 3f : 0f)) wrong.Add($"{sound.Name} is at {db:F1} dB and not {sound.Level}");
                if (sound.Loops && Seam(part, seam - from) is { } broken) wrong.Add($"{sound.Name} {broken}");
                source.Stop();
            }
            AudioRenderer.Stop();
            Time.captureDeltaTime = 0f;
            Save(Path.Combine(Path.GetDirectoryName(Application.dataPath), "sound.wav"));
            if (wrong.Count > 0) Problem = string.Join("; ", wrong);
            Report = $"{SoundList.All.Count} sounds play as loud as the list says, {SoundList.All.Count(s => s.Loops)} loops go around, {_heard.Count / _channels / (float)_rate:F0} s recorded";
        }

        private IEnumerator Record(float seconds)
        {
            var wanted = _heard.Count + (int)(seconds * _rate) * _channels;
            while (_heard.Count < wanted)
            {
                yield return null;
                using var samples = new NativeArray<float>(AudioRenderer.GetSampleCountForCaptureFrame() * _channels, Allocator.Temp);
                if (AudioRenderer.Render(samples)) _heard.AddRange(samples);
            }
        }

        private static float Loudness(List<float> samples, int from, int count)
        {
            var sum = 0f;
            for (var i = from; i < from + count; i++) sum += samples[i] * samples[i];
            return Mathf.Sqrt(sum / Mathf.Max(1, count));
        }

        /// <summary>The loudest 20 ms, which is how docs/SONS.md measures.</summary>
        private float Loudest(List<float> samples)
        {
            var (window, most) = (_rate / 50 * _channels, 0f);
            for (var i = 0; i + window <= samples.Count; i += window / 4) most = Mathf.Max(most, Loudness(samples, i, window));
            return most;
        }

        private string Seam(List<float> samples, int seam)
        {
            float Jump(int from, int to)
            {
                var most = 0f;
                for (var i = Math.Max(_channels, from); i < Math.Min(samples.Count, to); i++) most = Mathf.Max(most, Mathf.Abs(samples[i] - samples[i - _channels]));
                return most;
            }

            // The place is known to about one frame.
            var near = _rate / 10 * _channels;
            var (there, elsewhere) = (Jump(seam - near, seam + near), Mathf.Max(Jump(near, seam - near), Jump(seam + near, samples.Count)));
            if (there > 2f * elsewhere) return $"jumps where it goes around, {there:F3} against {elsewhere:F3}";
            var (window, least, usual) = (_rate / 50 * _channels, float.MaxValue, Loudness(samples, near, samples.Count - near));
            for (var i = seam - near; i + window < seam + near; i += window / 2) least = Mathf.Min(least, Loudness(samples, i, window));
            return least < usual * 0.02f ? "falls silent where it goes around" : null;
        }

        private void Save(string path)
        {
            using var file = new BinaryWriter(File.Create(path));
            var bytes = _heard.Count * 2;
            file.Write("RIFF".ToCharArray()); file.Write(36 + bytes); file.Write("WAVEfmt ".ToCharArray());
            file.Write(16); file.Write((short)1); file.Write((short)_channels); file.Write(_rate); file.Write(_rate * _channels * 2); file.Write((short)(_channels * 2)); file.Write((short)16);
            file.Write("data".ToCharArray()); file.Write(bytes);
            foreach (var sample in _heard) file.Write((short)(Mathf.Clamp(sample, -1f, 1f) * short.MaxValue));
        }
    }
}
