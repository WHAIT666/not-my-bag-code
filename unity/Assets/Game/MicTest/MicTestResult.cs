using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;

namespace NotMyBag.MicTest
{
    /// <summary>One microphone's test. Holds loudness numbers only, never sound.</summary>
    [Serializable]
    public sealed class MicTestResult
    {
        public const int PerKind = 20;
        public const int NeededPerMic = 16;
        public const float NeededOverall = 0.9f;
        public const int MicsWanted = 5;

        public string device;
        public string date;
        public bool discordOpen;
        public int sampleRate;
        public float quiet;
        public float threshold;
        public float gap;
        public float loudestPeak;
        public float[] calibrationSpeech;
        public float[] calibrationShouts;
        public List<Trial> trials = new List<Trial>();
        public List<Trial> discarded = new List<Trial>();

        public int ShoutsRight => trials.Count(t => t.shout && t.Right);
        public int SpeechRight => trials.Count(t => !t.shout && t.Right);
        public bool Complete => trials.Count == 2 * PerKind;
        public bool Passed => Complete && ShoutsRight >= NeededPerMic && SpeechRight >= NeededPerMic;

        public static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "provas-microfone"));

        /// <param name="frames">One line of levels per 20 ms, to tune the detector later.</param>
        public string Save(string folder, IEnumerable<string> frames)
        {
            Directory.CreateDirectory(folder);
            var name = string.Concat(device.Select(c => char.IsLetterOrDigit(c) ? c : '-')).Trim('-');
            var path = Path.Combine(folder, $"{DateTime.Now.ToString("yyyy-MM-dd-HHmmss", CultureInfo.InvariantCulture)}-{name}");
            File.WriteAllLines(path + ".csv", new[] { "attempt;shout;total;low;mid;high;air;peak;score" }.Concat(frames));
            File.WriteAllText(path + ".json", JsonUtility.ToJson(this, true));
            return path + ".json";
        }

        /// <summary>The latest complete test of each microphone.</summary>
        public static List<MicTestResult> LoadLatest(string folder)
        {
            if (!Directory.Exists(folder)) return new List<MicTestResult>();
            return Directory.GetFiles(folder, "*.json")
                .OrderBy(f => f, StringComparer.Ordinal)
                .Select(f => JsonUtility.FromJson<MicTestResult>(File.ReadAllText(f)))
                .Where(r => r.Complete)
                .GroupBy(r => r.device)
                .Select(g => g.Last())
                .ToList();
        }
    }
}
