using System;
using System.Collections;
using System.Linq;
using MetaVoiceChat;
using NotMyBag.Client;
using NotMyBag.Net;
using NotMyBag.Voice;
using UnityEngine;
using UnityEngine.Scripting;

namespace NotMyBag.Bootstrap
{
    /// <summary>
    /// Task 5 of docs/PLANO.md: one capture feeds the shout detector and the voice. The voice is synthetic.
    /// Real microphones are only swapped, and their sound is erased before anything looks at it.
    /// </summary>
    [Check("checkVoice", "one capture")]
    [Preserve]
    public sealed class VoiceCheck : MonoBehaviour, ICheck
    {
        private const string DeviceA = "A", DeviceB = "B";

        private LocalVoice _voice;
        private SyntheticVoice _speaker;
        private string[] _devices = { DeviceA, DeviceB };
        private int _shouts, _heard;
        private bool _numbersWentBack;
        private int _lastNumber = -1;

        public string Problem { get; private set; }
        public string Report { get; private set; } = "";

        public IEnumerator Run(string argument)
        {
            _voice = LocalVoice.Current;
            _voice.Shouted += () => _shouts++;
            _voice.FrameReady += (number, _) =>
            {
                _heard++;
                _numbersWentBack |= number <= _lastNumber;
                _lastNumber = number;
            };
            _voice.Open(_ => _speaker = new SyntheticVoice(14f, 0f, true), () => _devices);
            yield return Until(() => _voice.Active == DeviceA, "the first device did not open");

            // Calibrate on device A, without any match.
            yield return Speak(Sound.LoudSpeech, 0.6f);
            var speech = _voice.Level;
            yield return Speak(Sound.Shout, 0.6f);
            var shout = _voice.Level;
            if (_shouts != 0) Fail("a shout counted before the calibration");
            if (!Calibration.TryFindThreshold(new[] { speech }, new[] { shout }, out var threshold, out _)) Fail($"calibration refused {speech} and {shout}");
            _voice.SetThreshold(DeviceA, threshold);
            yield return Speak(Sound.Quiet, 0.5f);
            yield return Expect("speech outside a match", Sound.LoudSpeech, 0);
            yield return Expect("shout outside a match", Sound.Shout, 1);

            // In a match: the player speaks, then mutes. Shouts count both times.
            var session = GetComponent<Session>();
            session.Host(false, 6);
            MetaVc me = null;
            yield return Until(() => (me = FindAnyObjectByType<MetaVc>()) != null && session.PlayersSeen == 1, "the player never appeared");
            if (Problem != null) yield break;
            yield return Speak(Sound.LoudSpeech, 0.5f);
            if (!me.isSpeaking.Value) Fail("the voice did not reach the match");
            yield return Expect("shout in a match", Sound.Shout, 1);
            _voice.Muted = true;
            yield return Speak(Sound.LoudSpeech, 0.5f);
            if (me.isSpeaking.Value) Fail("a muted player was still sending voice");
            yield return Expect("shout while muted", Sound.Shout, 1);
            _voice.Muted = false;

            // The game stops for 2 seconds in the middle of a shout.
            yield return Speak(Sound.Quiet, 0.5f);
            _shouts = 0;
            _heard = 0;
            var before = _voice.FramesRead;
            _speaker.Say(Sound.Shout);
            System.Threading.Thread.Sleep(2000);
            yield return null;
            yield return null;
            if (_shouts != 1) Fail($"{_shouts} shouts counted during a pause");
            if (_voice.FramesRead - before < 95) Fail($"only {_voice.FramesRead - before} of 100 frames measured after a pause");
            if (_heard > 20) Fail($"{_heard} old frames were sent after a pause");

            // Device A is unplugged: B takes over without its own threshold, and A comes back by itself.
            _voice.Choose(DeviceA);
            _devices = new[] { DeviceB };
            _speaker.Unplug();
            yield return Until(() => _voice.Active == DeviceB, "the other device did not take over");
            if (_voice.IsCalibrated) Fail("device B used the threshold of device A");
            _voice.SetThreshold(DeviceB, threshold);
            yield return Speak(Sound.Quiet, 0.5f);
            yield return Expect("shout on the other device", Sound.Shout, 1);
            _devices = new[] { DeviceA, DeviceB };
            yield return Until(() => _voice.Active == DeviceA, "the chosen device did not come back");
            yield return Speak(Sound.Quiet, 0.5f);
            yield return Expect("shout after coming back", Sound.Shout, 1);
            yield return Speak(Sound.LoudSpeech, 0.5f);
            if (!me.isSpeaking.Value) Fail("the voice did not survive the change of device");
            if (_numbersWentBack) Fail("frame numbers went back");

            // One slow frame can be another program's doing. Many are ours.
            var input = me.GetComponent<VoiceInput>();
            var speed = $"{input.SlowFrames} of {input.FramesSent} voice frames slow, worst {input.SlowestFrameMs:F1} ms";
            if (input.SlowFrames * 100 > input.FramesSent) Fail(speed);
            session.Leave();
            if (Problem != null) yield break;

            // Real microphones, one after the other.
            _voice.Open(device => new Erased(new MicCapture(device)));
            foreach (var device in Microphone.devices)
            {
                var from = _voice.FramesRead;
                _voice.Choose(device);
                yield return Until(() => _voice.Active == device && _voice.FramesRead > from + 25, $"{device} gave no frames");
            }
            _voice.Close();
            Report = $"{speed}, {Microphone.devices.Length} microphones swapped";
        }

        private IEnumerator Expect(string what, Sound sound, int shouts)
        {
            _shouts = 0;
            yield return Speak(sound, 0.6f);
            if (_shouts != shouts) Fail($"{what}: {_shouts} shouts instead of {shouts}");
            yield return Speak(Sound.Quiet, 0.5f);
        }

        private IEnumerator Speak(Sound sound, float seconds)
        {
            _speaker.Say(sound);
            yield return new WaitForSecondsRealtime(seconds);
        }

        private IEnumerator Until(Func<bool> done, string problem)
        {
            var end = Time.realtimeSinceStartup + 6f;
            while (!done() && Time.realtimeSinceStartup < end) yield return null;
            if (!done()) Fail(problem);
        }

        private void Fail(string problem) => Problem = Problem == null ? problem : Problem + "; " + problem;

        private sealed class Erased : IVoiceSource
        {
            private readonly IVoiceSource _inner;

            public Erased(IVoiceSource inner) => _inner = inner;

            public int SampleRate => _inner.SampleRate;
            public string Problem => _inner.Problem;
            public int Waiting => _inner.Waiting;
            public void SkipToNow() => _inner.SkipToNow();
            public void Dispose() => _inner.Dispose();

            public bool TryRead(float[] frame)
            {
                if (!_inner.TryRead(frame)) return false;
                Array.Clear(frame, 0, frame.Length);
                return true;
            }
        }
    }
}
