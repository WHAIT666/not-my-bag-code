using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using NotMyBag.Audio;
using NotMyBag.Client;
using NotMyBag.Host;
using NotMyBag.Match;
using NotMyBag.Net;
using NotMyBag.Rules;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Scripting;

namespace NotMyBag.Bootstrap
{
    /// <summary>
    /// Records a true match as one window hears it, with nothing on the loudspeakers: the menu, the stations with their real times, the pause of somebody
    /// alone, and the menu again. Beside the game it leaves listen.wav, in floating point so that nothing is cut, and listen.csv, with what each source did in
    /// every picture. With a graphics card it opens the menus too, and hears their music. -checkListenAlone plays against stand-ins. -checkListenHost records with five -checkListenJoin around it.
    /// -listenStations 2, -listenWeather Rain, -listenPause 25 and -listenSpeed (each picture counts 1/60 s, whatever it took) change it.
    /// </summary>
    [Check("checkListenAlone", "listening")]
    [Check("checkListenHost", "listening")]
    [Check("checkListenJoin", "listening")]
    [Preserve]
    public sealed class ListenCheck : MonoBehaviour, ICheck
    {
        private const int Players = 6;
        private const float AsksAgainAfter = 0.6f, MenuSeconds = 4f, EndSeconds = 8f, PausesAt = 20f;

        private readonly Dictionary<(Ask, int), float> _asked = new Dictionary<(Ask, int), float>();
        private readonly List<AudioSource> _sources = new List<AudioSource>();
        private readonly StringBuilder _row = new StringBuilder();
        private BinaryWriter _sound;
        private StreamWriter _log;
        private long _samples;
        private int _channels, _rate;
        private float _loudest, _longest, _from;
        private string _place = "menu";
        private byte[] _told = new byte[0];

        public string Problem { get; private set; }
        public string Report { get; private set; } = "";

        private static Walker Me => Walker.Mine;
        private static PlayerView View => PlayerLink.View;

        public IEnumerator Run(string argument)
        {
            Application.targetFrameRate = 60;
            var (alone, host) = (argument.EndsWith("Alone"), argument.EndsWith("Host"));
            if (alone || host)
            {
                (_rate, _channels) = (AudioSettings.outputSampleRate, AudioSettings.speakerMode == AudioSpeakerMode.Mono ? 1 : 2);
                // Before anything can sound: from here on the loudspeakers get nothing.
                if (!AudioRenderer.Start()) { Problem = "Unity does not record here"; yield break; }
                Open();
                while (!SoundPlayer.Current.IsReady) yield return null;
                // The screens say which music they want, and without a graphics card there are none.
                if (alone && SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null) UI.Front.Current.Begin();
                yield return new WaitForSecondsRealtime(MenuSeconds);
            }
            var stations = int.Parse(After("-listenStations", "1"));
            var session = GetComponent<Session>();
            using var link = alone || host ? null : new BadLink(40, 0.01);
            if (alone) session.HostAlone(); else if (host) session.Host(false, Players); else session.Join(false, "127.0.0.1", link.Port);
            _place = "room";
            var end = Time.realtimeSinceStartup + 60f;
            while ((Me == null || Me.Seat < 0 || (!alone && session.PlayersSeen < Players)) && Time.realtimeSinceStartup < end) yield return null;
            if (Me == null || Me.Seat < 0) { Problem = "nobody met"; Close(); yield break; }
            yield return new WaitForSecondsRealtime(2f);
            if (alone || host)
            {
                RoomLink.Current.ChooseMatch(stations, true);
                GetComponent<TableHost>().StartMatch();
            }
            _place = "match";
            var mind = new Passenger(Me.Seat, new System.Random(Me.Seat * 77 + 5).NextDouble);
            Me.Driver = () => new WalkInput { Yaw = mind.Yaw };
            end = Time.realtimeSinceStartup + 60f + stations * 220f;
            var (journeyAt, paused) = (-1f, float.Parse(After("-listenPause", alone ? "25" : "0"), CultureInfo.InvariantCulture));
            var stopped = 0f;
            while (View.Phase != Phase.Final && Me != null && Time.realtimeSinceStartup < end)
            {
                if (View.Phase == Phase.Journey && journeyAt < 0f) journeyAt = Time.unscaledTime;
                if (paused > 0f && journeyAt >= 0f && Time.unscaledTime - journeyAt > PausesAt)
                {
                    // As Front does for somebody who plays alone.
                    (Time.timeScale, _place) = (0f, "pause");
                    var from = Time.unscaledTime;
                    yield return new WaitForSecondsRealtime(paused);
                    (Time.timeScale, _place, stopped, paused) = (1f, "match", Time.unscaledTime - from, 0f);
                }
                var others = Walker.All.Where(w => w != Me).Select(w => (w.transform.position.x, w.transform.position.z)).ToList();
                mind.Step((int)((Time.unscaledTime - stopped) * 1000f), View, others, Request);
                if (View.Phase == Phase.Journey) Me.PlaceAt(mind.X, mind.Z, mind.Yaw, 0f);
                yield return null;
            }
            if (View.Phase != Phase.Final) Problem = $"the match stopped at station {View.Station}, {View.Phase} {View.Stage}";
            yield return new WaitForSecondsRealtime(EndSeconds);
            session.Leave();
            _place = "menu";
            yield return new WaitForSecondsRealtime(3f);
            Close();
            if (alone || host) Report = $"{_samples / (float)_rate:F1} s of sound in {Time.unscaledTime - _from:F1} s, longest picture {_longest * 1000f:F0} ms, highest sample {_loudest:F3}";
        }

        private bool Request(Ask ask, int index)
        {
            if (_asked.TryGetValue((ask, index), out var at) && Time.unscaledTime - at < AsksAgainAfter) return true;
            _asked[(ask, index)] = Time.unscaledTime;
            PlayerLink.Mine.Request(ask, index);
            return true;
        }

        private static string After(string name, string otherwise)
        {
            var args = Environment.GetCommandLineArgs();
            var at = Array.IndexOf(args, name);
            return at >= 0 && at + 1 < args.Length ? args[at + 1] : otherwise;
        }

        private static string Beside(string file) => Path.Combine(Path.GetDirectoryName(Application.dataPath), file);

        private void Open()
        {
            _sources.AddRange(SoundPlayer.Current.GetComponentsInChildren<AudioSource>());
            _sound = new BinaryWriter(File.Create(Beside("listen.wav")));
            Header();
            _log = new StreamWriter(Beside("listen.csv")) { AutoFlush = false };
            _log.WriteLine("kind;time;sample;...");
            _from = Time.unscaledTime;
        }

        // Rewritten at the end, when the length is known.
        private void Header()
        {
            var bytes = (uint)(_samples * _channels * 4);
            _sound.Write("RIFF".ToCharArray()); _sound.Write(36u + bytes); _sound.Write("WAVEfmt ".ToCharArray());
            _sound.Write(16); _sound.Write((short)3); _sound.Write((short)_channels); _sound.Write(_rate); _sound.Write(_rate * _channels * 4); _sound.Write((short)(_channels * 4)); _sound.Write((short)32);
            _sound.Write("data".ToCharArray()); _sound.Write(bytes);
        }

        private void Close()
        {
            if (_sound == null) return;
            AudioRenderer.Stop();
            Time.captureDeltaTime = 0f;
            _sound.Seek(0, SeekOrigin.Begin);
            Header();
            _sound.Dispose();
            _log.Dispose();
            _sound = null;
        }

        private void OnDestroy() => Close();

        // After SoundPlayer has placed every source for this picture.
        private void LateUpdate()
        {
            if (_sound == null) return;
            var i = CultureInfo.InvariantCulture;
            var speed = Array.IndexOf(Environment.GetCommandLineArgs(), "-listenSpeed") >= 0;
            // The sound of a picture is as long as the picture was, or the two would drift apart.
            Time.captureDeltaTime = speed ? 1f / 60f : Mathf.Clamp(Time.unscaledDeltaTime, 0.001f, 0.1f);
            _longest = Mathf.Max(_longest, Time.unscaledDeltaTime);
            var outside = GetComponent<Outside>();
            if (outside != null && After("-listenWeather", "") is var wanted && wanted != "" && Me != null && outside.Weather != (Weather)Enum.Parse(typeof(Weather), wanted)) outside.Pose((Weather)Enum.Parse(typeof(Weather), wanted), 0f, Outside.MetresPerSecond);
            var eye = Camera.main.transform;
            _row.Clear().Append("F;").Append(Time.unscaledTime.ToString("F4", i)).Append(';').Append(_samples).Append(';').Append(_place).Append(';').Append(View.Phase).Append(';').Append(View.Stage).Append(';').Append(View.IsDark ? 1 : 0)
                .Append(';').Append(eye.position.x.ToString("F2", i)).Append(';').Append(eye.position.z.ToString("F2", i)).Append(';').Append(eye.eulerAngles.y.ToString("F0", i)).Append(';').Append(outside != null ? outside.Weather.ToString() : "").Append(';').Append(outside != null ? outside.Flash.ToString("F2", i) : "0");
            _log.WriteLine(_row);
            for (var s = 0; s < _sources.Count; s++)
            {
                var source = _sources[s];
                if (!source.isPlaying) continue;
                _log.WriteLine(_row.Clear().Append("S;").Append(s).Append(';').Append(source.clip.name).Append(';').Append(source.timeSamples).Append(';').Append(source.volume.ToString("F5", i)).Append(';').Append(source.panStereo.ToString("F3", i)).Append(';').Append(source.GetComponent<AudioLowPassFilter>().cutoffFrequency.ToString("F0", i)).Append(';').Append(source.loop ? 1 : 0));
            }
            if (Me != null && View.ToBytes() is var told && !told.SequenceEqual(_told))
            {
                _told = told;
                _log.WriteLine($"V;{Me.Seat};{Convert.ToBase64String(told)}");
            }
            if (Me != null && Time.frameCount % 6 == 0)
                _log.WriteLine("P;" + string.Join(";", Enumerable.Range(0, Players).Select(seat => PassengerView.At(seat) is { } at ? $"{at.x.ToString("F2", i)},{at.z.ToString("F2", i)}" : "")));
            var count = AudioRenderer.GetSampleCountForCaptureFrame();
            using var samples = new NativeArray<float>(count * _channels, Allocator.Temp);
            if (!AudioRenderer.Render(samples)) return;
            _samples += count;
            foreach (var sample in samples)
            {
                _loudest = Mathf.Max(_loudest, Mathf.Abs(sample));
                _sound.Write(sample);
            }
        }
    }
}
