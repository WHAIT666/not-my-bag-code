using System.Collections;
using System.IO;
using System.Linq;
using NotMyBag.Client;
using NotMyBag.MicTest;
using NotMyBag.Voice;
using UnityEngine;
using UnityEngine.Scripting;

namespace NotMyBag.Bootstrap
{
    /// <summary>Proves the microphone test itself, without listening to anyone.</summary>
    [Check("checkMic", "microphone test")]
    [Preserve]
    public sealed class MicCheck : MonoBehaviour, ICheck
    {
        public string Problem { get; private set; }
        public string Report { get; private set; } = "";

        public IEnumerator Run(string argument)
        {
            var folder = Path.Combine(Application.temporaryCachePath, "mic-check");
            if (Directory.Exists(folder)) Directory.Delete(folder, true);

            // Someone who shouts 14 dB louder must pass, and the saved file must say the same.
            var test = gameObject.AddComponent<MicTest.MicTest>();
            yield return test.RunAutomatic(new SyntheticVoice(14f, 2f, false), folder);
            var result = test.Result;
            var saved = MicTestResult.LoadLatest(folder).FirstOrDefault();
            if (result == null) Problem = "the test did not finish: " + test.Problem;
            else if (!result.Passed || result.ShoutsRight != 20 || result.SpeechRight != 20) Problem = $"expected 20 and 20, got {result.ShoutsRight} and {result.SpeechRight}";
            else if (saved == null || saved.ShoutsRight != 20 || saved.SpeechRight != 20) Problem = "the saved file does not match";
            Destroy(test);
            if (Problem != null) yield break;

            // Someone whose shouts are as loud as their speech must be refused.
            var flat = gameObject.AddComponent<MicTest.MicTest>();
            yield return flat.RunAutomatic(new SyntheticVoice(0f, 2f, false), folder);
            if (flat.Problem == null) Problem = "a voice without shouts was accepted";
            Destroy(flat);
            if (Problem != null) yield break;

            // Open each real microphone for a second and count samples, without looking at the sound.
            foreach (var device in Microphone.devices)
            {
                using var mic = new MicCapture(device);
                var end = Time.realtimeSinceStartup + 4f;
                while (mic.Problem == null && mic.Waiting < mic.SampleRate / 2 && Time.realtimeSinceStartup < end) yield return null;
                if (mic.Problem != null || mic.Waiting < mic.SampleRate / 2)
                {
                    Problem = $"{device}: {mic.Problem ?? "too few samples"}";
                    yield break;
                }
                Report += $"{device} {mic.SampleRate} Hz; ";
            }
            Report = $"20 of 20 and 20 of 20 with a synthetic voice, {Microphone.devices.Length} microphones open: {Report}";
        }
    }
}
