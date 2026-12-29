using System;
using System.Collections;
using System.IO;
using System.Linq;
using NotMyBag.Audio;
using NotMyBag.Client;
using NotMyBag.Host;
using NotMyBag.Match;
using NotMyBag.Net;
using NotMyBag.Rules;
using NotMyBag.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Scripting;
using UnityEngine.UIElements;
using Front = NotMyBag.UI.Front;
using PausePage = NotMyBag.UI.PausePage;
using Words = NotMyBag.UI.Words;

namespace NotMyBag.Bootstrap
{
    /// <summary>Changes every option in a real match and measures what it does. It also proves that nobody walks behind the pause.</summary>
    [Check("checkOptions", "options")]
    [Preserve]
    public sealed class OptionsCheck : MonoBehaviour, ICheck
    {
        private Keyboard _keys;
        private Mouse _mouse;
        private int _proved;

        public string Problem { get; private set; }
        public string Report { get; private set; } = "";

        private static Walker Me => Walker.Mine;
        private static SettingsFile Now => Settings.Now;

        public IEnumerator Run(string argument)
        {
            File.Delete(Settings.FilePath);
            Settings.Change(_ => { });
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            (_keys, _mouse) = (InputSystem.AddDevice<Keyboard>(), InputSystem.AddDevice<Mouse>());
            Front.Current.Begin();
            var table = GetComponent<TableHost>();
            table.Config = new RulesConfig { BoardingMs = 1000, NoticeFromMs = 60000, NoticeToMs = 61000, TunnelFromMs = 90000, TunnelToMs = 91000, JourneyMs = 120000 };
            GetComponent<Session>().HostAlone();
            yield return Until(() => Me != null && Me.Seat >= 0, "the player never appeared");
            table.StartMatch();
            yield return Until(() => PlayerLink.View.Phase == Phase.Journey, "the train never left");
            yield return new WaitForSeconds(0.3f);
            yield return Hints();
            yield return Picture();
            Sounds();
            yield return Hands();
            yield return Pause();
            yield return Words();
            InputSystem.RemoveDevice(_keys);
            InputSystem.RemoveDevice(_mouse);
            GetComponent<Session>().Leave();
            File.Delete(Settings.FilePath);
            Report = $"{_proved} options do what they say";
        }

        private IEnumerator Picture()
        {
            var lights = FindAnyObjectByType<Lights>();
            var pipeline = (UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline;
            Settings.Change(s => s.Quality = PictureQuality.High);
            yield return new WaitForSeconds(1.5f);
            var shadows = lights.ShadowCount;
            Settings.Change(s => s.Quality = PictureQuality.Low);
            yield return new WaitForSeconds(1.5f);
            Prove("quality", shadows > 0 && lights.ShadowCount == 0 && pipeline.renderScale < 1f && pipeline.msaaSampleCount == 2, $"{pipeline.msaaSampleCount} samples, {shadows} and {lights.ShadowCount} shadows, scale {pipeline.renderScale}");
            Settings.Change(s => s.Quality = PictureQuality.High);
            Prove("full quality again", Mathf.Approximately(pipeline.renderScale, 1f) && pipeline.msaaSampleCount == 4 && lights.ShadowLimit == LightZones.MaxShadows, "");

            Settings.Change(s => s.FieldOfView = 85);
            Prove("field of view", Mathf.Approximately(Camera.main.fieldOfView, 85f), $"{Camera.main.fieldOfView}");

            float Spread(float[] all) => all.Max() - all.Min();
            float[] Lamp() => Enumerable.Range(0, 60).Select(i => Lights.Shake(1, 4, i * 0.05f)).ToArray();
            var wild = Spread(Lamp());
            Settings.Change(s => s.FewerFlashes = true);
            Prove("fewer flickers", wild > 0.1f && Spread(Lamp()) == 0f && Lights.Shake(1, 4, 0f) < Lights.Shake(1, 1, 0f), $"{wild:F2} and {Spread(Lamp()):F2}");
            Settings.Change(s => s.FewerFlashes = false);

            var most = new float[2];
            for (var i = 0; i < 2; i++)
            {
                Settings.Change(s => s.ScreenShake = i == 0 ? 100 : 0);
                Effects.Brake();
                for (var end = Time.time + 0.5f; Time.time < end; most[i] = Mathf.Max(most[i], Effects.Shaking.magnitude)) yield return null;
            }
            Prove("shake", most[0] > 0.02f && most[1] == 0f, $"{most[0]:F3} and {most[1]:F3} m");
        }

        private void Sounds()
        {
            var player = GetComponent<SoundPlayer>();
            void Volume(string what, Group group, Action<SettingsFile, int> set)
            {
                var full = player.VolumeOf(group);
                Settings.Change(s => set(s, 50));
                var half = player.VolumeOf(group);
                Settings.Change(s => set(s, 100));
                Prove(what, full == 1f && half < 0.5f && half > 0f, $"{full} and {half}");
            }
            Volume("main volume", Group.Gong, (s, v) => s.MainVolume = v);
            Volume("effects", Group.Bell, (s, v) => s.EffectsVolume = v);
            Volume("train", Group.Train, (s, v) => s.TrainVolume = v);
            Volume("music", Group.Music, (s, v) => s.MusicVolume = v);
            Volume("voices", Group.Voices, (s, v) => s.VoiceVolume = v);

            // Held, not held, held again: by the three ways to talk.
            string Heard(Talk way)
            {
                Settings.Change(s => s.Talk = way);
                var latch = new Latch();
                return string.Concat(new[] { false, true, false, true, false }.Select(held => UI.Rooms.MayTalk(held, ref latch) ? "1" : "0"));
            }
            Prove("ways to talk", Heard(Talk.Hold) == "01010" && Heard(Talk.Toggle) == "01100" && Heard(Talk.Open) == "11111", $"{Heard(Talk.Hold)} {Heard(Talk.Toggle)} {Heard(Talk.Open)}");
        }

        private IEnumerator Hands()
        {
            Walker.HasMouse = true;
            yield return null;
            var turns = new float[2];
            for (var i = 0; i < 2; i++)
            {
                Settings.Change(s => s.Sensitivity = i == 0 ? 1f : 2f);
                var yaw = Me.transform.eulerAngles.y;
                yield return Move(new Vector2(200f, 0f));
                turns[i] = Mathf.Abs(Mathf.DeltaAngle(yaw, Me.transform.eulerAngles.y));
            }
            Prove("looking speed", turns[0] > 1f && Mathf.Abs(turns[1] / turns[0] - 2f) < 0.05f, $"{turns[0]:F1} and {turns[1]:F1} degrees");
            Settings.Change(s => s.Sensitivity = 1f);

            float Pitch() => Mathf.DeltaAngle(0f, Camera.main.transform.eulerAngles.x);
            var before = Pitch();
            yield return Move(new Vector2(0f, 100f));
            var up = Pitch() - before;
            Settings.Change(s => s.InvertY = true);
            before = Pitch();
            yield return Move(new Vector2(0f, 100f));
            Prove("inverted", up < -1f && Pitch() - before > 1f, $"{up:F1} and {Pitch() - before:F1}");
            Settings.Change(s => s.InvertY = false);

            Settings.Change(s => s.CrouchToggles = true);
            yield return Tap(Key.LeftCtrl);
            yield return new WaitForSeconds(0.4f);
            Prove("crouch with one press", Me.CurrentHeight < Walker.Height - 0.3f, $"{Me.CurrentHeight}");
            yield return Tap(Key.LeftCtrl);
            Settings.Change(s => s.CrouchToggles = false);
            yield return new WaitForSeconds(0.4f);

            // Along the corridor, where nothing slows anybody down. Without the option the same press stops as the key goes up.
            var speeds = new float[2];
            for (var i = 0; i < 2; i++)
            {
                Settings.Change(s => s.RunToggles = i == 1);
                Me.PlaceAt(2f, TrainPlan.CorridorWidth / 2, 90f, 0f);
                yield return null;
                Hold(Key.W, Key.LeftShift);
                yield return null;
                yield return null;
                Hold(Key.W);
                yield return new WaitForSeconds(0.1f);
                var from = Me.transform.position;
                var clock = Time.time;
                yield return new WaitForSeconds(0.4f);
                speeds[i] = Vector3.Distance(from, Me.transform.position) / (Time.time - clock);
                Hold();
                yield return new WaitForSeconds(0.1f);
            }
            Prove("run with one press", Mathf.Abs(speeds[0] - 3.5f) < 0.2f && Mathf.Abs(speeds[1] - 5.5f) < 0.3f, $"{speeds[0]:F2} and {speeds[1]:F2} m/s");
            Settings.Change(s => s.RunToggles = false);

            Settings.Change(s => DefaultKeys.Give(Act.Use, "<Keyboard>/j", s.Keys));
            Prove("another key", Controls.NameOf(Act.Use).ToUpperInvariant() == "J", Controls.NameOf(Act.Use));
            Hold(Key.J);
            yield return null;
            var works = Controls.Pressed(Act.Use);
            Hold(Key.E);
            yield return null;
            Prove("the new key works and the old one does not", works && !Controls.Pressed(Act.Use), $"{works}");
            Hold();
            yield return null;
        }

        private IEnumerator Pause()
        {
            yield return Tap(Key.Escape);
            yield return new WaitForSecondsRealtime(0.4f);
            if (!(Front.Current.Open is PausePage)) Fail($"Esc opened {Front.Current.Open?.GetType().Name}");
            var from = Me.transform.position;
            Hold(Key.S);
            yield return new WaitForSecondsRealtime(0.4f);
            Hold();
            Prove("nobody walks behind the pause", Vector3.Distance(from, Me.transform.position) < 0.01f, $"{Me.transform.position - from}");

            // Whoever walks with other keys goes through the menus with them too.
            Settings.Change(s => DefaultKeys.Give(Act.Back, "<Keyboard>/k", s.Keys));
            yield return null;
            var chosen = Front.Current.Stage.ChosenIndex;
            yield return Tap(Key.K);
            yield return new WaitForSecondsRealtime(0.1f);
            Prove("the same keys in the menus", Front.Current.Stage.ChosenIndex == chosen + 1, $"from {chosen} to {Front.Current.Stage.ChosenIndex}");
            Settings.Change(s => s.Keys.Clear());

            var size = Front.Current.Open.Q<Words>().resolvedStyle.fontSize;
            var small = Front.Current.Open.Query<Words>().ToList().Min(w => w.resolvedStyle.fontSize);
            Settings.Change(s => s.TextSize = TextSize.Huge);
            yield return null;
            yield return null;
            var large = Front.Current.Open.Query<Words>().ToList().Min(w => w.resolvedStyle.fontSize);
            Prove("text size", large > small * 1.4f, $"{small} and {large}, title {size}");
            Settings.Change(s => s.TextSize = TextSize.Normal);
            yield return Tap(Key.Escape);
            yield return new WaitForSecondsRealtime(0.4f);
            Prove("Esc goes back to the train", Walker.HasMouse && Front.Current.Open is UI.JourneyPage, $"{Front.Current.Open?.GetType().Name}");
        }

        private IEnumerator Words()
        {
            PlayerLink.Mine.Request(Ask.Say, Saying.Pack(Phrase.TrustMe));
            yield return new WaitForSecondsRealtime(0.4f);
            var with = Reads(Say.Of("roda.trust_me"));
            Settings.Change(s => s.Captions = false);
            yield return new WaitForSecondsRealtime(0.2f);
            Prove("captions", with && !Reads(Say.Of("roda.trust_me")), $"{with}");
        }

        private static bool Reads(string words) => Front.Current.Open.Query<Words>().ToList().Any(w => w.text.Contains(words) && Shows(w));

        // The first one of a journey is there from its start.
        private IEnumerator Hints()
        {
            Settings.Change(s => s.Hints = false);
            yield return new WaitForSecondsRealtime(0.2f);
            Prove("no hints", !Reads(Say.Of("viagem.hint_hide")), "");
            Settings.Change(s => s.Hints = true);
            yield return new WaitForSecondsRealtime(0.3f);
            Prove("hints", Reads(Say.Of("viagem.hint_hide")), "no hint");
        }

        private static bool Shows(VisualElement e)
        {
            for (; e != null; e = e.parent) if (e.resolvedStyle.display == DisplayStyle.None) return false;
            return true;
        }

        private IEnumerator Move(Vector2 delta)
        {
            InputSystem.QueueStateEvent(_mouse, new MouseState { delta = delta });
            yield return null;
            yield return null;
        }

        private void Hold(params Key[] keys) => InputSystem.QueueStateEvent(_keys, new KeyboardState(keys));

        private IEnumerator Tap(Key key)
        {
            Hold(key);
            yield return null;
            yield return null;
            Hold();
            yield return null;
            yield return null;
        }

        private void Prove(string what, bool right, string numbers)
        {
            if (right) _proved++; else Fail($"{what}: {numbers}");
        }

        private IEnumerator Until(Func<bool> done, string problem)
        {
            if (Problem != null) yield break;
            var end = Time.realtimeSinceStartup + 20f;
            while (!done() && Time.realtimeSinceStartup < end) yield return null;
            if (!done()) Fail(problem);
        }

        private void Fail(string problem) => Problem = Problem == null ? problem : Problem + "; " + problem;
    }
}
