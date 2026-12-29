using System.Collections;
using System.Linq;
using MetaVoiceChat;
using NotMyBag.Client;
using NotMyBag.Net;
using NotMyBag.Steam;
using NotMyBag.Voice;
using UnityEngine;
using UnityEngine.Scripting;

namespace NotMyBag.Bootstrap
{
    /// <summary>
    /// Proves that network, Steam and voice work in a built game. The voice is synthetic, so nobody is recorded.
    /// Each check ends with Problem null when it passed.
    /// </summary>
    [Check("checkHost", "network and voice")]
    [Check("checkJoin", "network and voice")]
    [Check("checkSteam", "Steam")]
    [Preserve]
    public sealed class ConnectionCheck : MonoBehaviour, ICheck
    {
        private const float TimeoutSeconds = 30f;
        private const int FramesWanted = 150;       // 3 seconds of voice

        [SerializeField] private Session _session;
        [SerializeField] private SteamSession _steam;

        public string Problem { get; private set; }
        public string Report { get; private set; } = "";

        public IEnumerator Run(string argument) => argument == "checkSteam" ? SteamHost() : TwoWindows(argument == "checkHost");

        /// <summary>Two copies of the game on this PC: each must hear the other's voice, and the guest must notice when the host leaves.</summary>
        private IEnumerator TwoWindows(bool host)
        {
            var voice = new SyntheticVoice(14f, 0f, true);
            voice.Say(Sound.LoudSpeech);
            LocalVoice.Current.Open(_ => voice, () => new[] { "synthetic" });
            if (host) _session.Host(false, 6); else _session.Join(false, "localhost");

            var lost = false;
            _session.Lost += () => lost = true;

            HeardMeter meter = null;
            var end = Time.realtimeSinceStartup + TimeoutSeconds;
            while (Time.realtimeSinceStartup < end && (meter == null || meter.Frames < FramesWanted))
            {
                if (meter == null) meter = ListenToOther();
                yield return null;
            }
            if (meter == null) Problem = "the other player never appeared";
            else if (meter.Frames < FramesWanted) Problem = $"only {meter.Frames} voice frames arrived";
            else
            {
                var expected = voice.Rms;
                Report = $"{meter.Frames} voice frames, level {meter.Rms:F3} of {expected:F3}";
                if (Mathf.Abs(meter.Rms - expected) > expected * 0.25f) Problem = "wrong level: " + Report;
            }
            if (host)
            {
                // Both sides measure at slightly different moments, so stay long enough for the other to finish.
                yield return new WaitForSecondsRealtime(3f);
                _session.Leave();
                yield break;
            }
            end = Time.realtimeSinceStartup + TimeoutSeconds;
            while (!lost && Time.realtimeSinceStartup < end) yield return null;
            if (lost) Report += ", noticed that the host left";
            else Problem ??= "did not notice that the host left";
        }

        /// <summary>Opens Steam, waits for the relay and hosts through it with the local player.</summary>
        private IEnumerator SteamHost()
        {
            if (!_steam.Open())
            {
                Problem = _steam.Error;
                yield break;
            }
            var start = Time.realtimeSinceStartup;
            while (!_steam.RelayReady && Time.realtimeSinceStartup < start + TimeoutSeconds) yield return null;
            if (!_steam.RelayReady)
            {
                Problem = "the Steam relay did not become ready";
                yield break;
            }
            Report = $"relay ready in {Time.realtimeSinceStartup - start:F1} s";

            _session.Host(true, 6);
            var end = Time.realtimeSinceStartup + TimeoutSeconds;
            while (Players().Length == 0 && Time.realtimeSinceStartup < end) yield return null;
            if (Players().Length == 0) Problem = "the host's own player never appeared";
            else Report += ", hosting through Steam";
            _session.Leave();
            yield return new WaitForSecondsRealtime(1f);
        }

        private static HeardMeter ListenToOther()
        {
            var other = Players().FirstOrDefault(p => !p.IsOwner);
            if (other == null) return null;
            var output = other.GetComponent<MetaVc>().audioOutput;
            var meter = output.gameObject.AddComponent<HeardMeter>();
            output.optionalFirstOutputFilter = meter;
            return meter;
        }

        private static FishNet.Object.NetworkObject[] Players() =>
            FindObjectsByType<MetaVc>().Select(v => v.GetComponent<FishNet.Object.NetworkObject>()).Where(n => n.IsClientInitialized).ToArray();
    }
}
