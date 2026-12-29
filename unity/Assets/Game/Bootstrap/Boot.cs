using System;
using System.Collections;
using System.Linq;
using NotMyBag.Client;
using NotMyBag.Host;
using NotMyBag.Match;
using NotMyBag.MicTest;
using NotMyBag.Net;
using NotMyBag.Audio;
using NotMyBag.Steam;
using NotMyBag.Text;
using NotMyBag.UI;
using NotMyBag.Voice;
using UnityEngine;

namespace NotMyBag.Bootstrap
{
    /// <summary>
    /// First object of the game. With the argument of a check, such as -checkWalk, it runs that check, writes the result to the log
    /// and quits with code 0 or 1. The checks are the classes with the Check attribute. -check only tries the rules.
    /// With -demoMic a synthetic voice takes the microphone test on screen.
    /// With -micTest a person takes it.
    /// With -localHost or -localJoin it plays with other windows on this PC, without voice: see tools/run-local.ps1.
    /// </summary>
    public sealed class Boot : MonoBehaviour
    {
        private bool _local;
        private Rooms _rooms;
        private int _playersSeen = -1;
        private Session _session;
        private TableHost _table;
        private OutputMeter _output;

        private void Awake()
        {
            // A shout counts by itself, whether the voice is sent or not.
            gameObject.AddComponent<LocalVoice>().Shouted += () =>
            {
                if (PlayerLink.Mine != null && PlayerLink.View.Phase == Phase.Journey) PlayerLink.Mine.Request(Ask.Noise, (int)NoiseKind.Shout);
            };
            UseVoiceSettings();
            Settings.Changed += UseVoiceSettings;
            _session = GetComponent<Session>();
            gameObject.AddComponent<RoomLink>();
            _rooms = gameObject.AddComponent<Rooms>();
            _table = gameObject.AddComponent<TableHost>();
            foreach (var part in Found.Components) gameObject.AddComponent(part);
            // Whoever only watches has no choices.
            static RoomChoices.Person Choice(int seat) => RoomLink.Now.People[Mathf.Clamp(seat, 0, RoomChoices.Seats - 1)];
            Walker.ColourOf = seat => Choice(seat).Colour;
            Body.CharacterOf = GetComponent<SoundPlayer>().CharacterOf = seat => Choice(seat).Character;
            RoomLink.Changed += Walker.PaintAll;
            GetComponent<SoundPlayer>().VolumeOf = group => Volumes.Of(group, Settings.Now);
            GetComponent<SoundPlayer>().VolumeOfPerson = Volumes.OfPerson;
            _session.Closed += Volumes.Forget;
            LocalVoice.Current.Output = () => _output == null ? FrameLevels.Silence : _output.Loudest;
            var port = Array.IndexOf(Environment.GetCommandLineArgs(), "-port");
            if (port >= 0) Session.LocalPort = ushort.Parse(Environment.GetCommandLineArgs()[port + 1]);
            _session.StartPlace = StartPlace;
            // For test evenings: whoever makes the room sees the match and does not play.
            _session.HostWatches = Has("-watch");
            if (Has("-guess")) _table.Config.GuessMs = 5000;
            _session.Seated += (player, seat) => player.GetComponent<Walker>().Seat = seat;
            // Without a limit, a simple picture keeps the graphics card at full power.
            QualitySettings.vSyncCount = 1;
            // Without a window nothing waits for the screen, and each check would take a whole processor.
            if (Application.isBatchMode) (QualitySettings.vSyncCount, Application.targetFrameRate) = (0, 120);
            // After a hitch a runner would otherwise jump almost two metres in one frame, into or over the furniture.
            Time.maximumDeltaTime = 0.1f;
        }

        private IEnumerator Start()
        {
            _output = FindAnyObjectByType<AudioListener>()?.gameObject.AddComponent<OutputMeter>();
            Show("rules", RulesCheck.Run(), "");
            var found = Found.Checks.FirstOrDefault(c => Has("-" + c.Check.Argument));
            if (found.Type != null || Has("-check")) Application.logMessageReceived += FailOnException;
            if (found.Type != null)
            {
                // The one for the connection is part of the scene.
                var check = (ICheck)(GetComponent(found.Type) ?? gameObject.AddComponent(found.Type));
                yield return check.Run(found.Check.Argument);
                Finish(found.Check.Name, check.Problem, check.Report);
            }
            else if (Has("-localHost") || Has("-localJoin"))
            {
                _local = true;
                if (Has("-localHost")) _session.Host(false, 6); else _session.Join(false, "localhost");
            }
            else if (Has("-tour"))
            {
                var tour = gameObject.AddComponent<Tour>();
                yield return Has("walk") ? tour.Walk() : Has("outside") ? tour.Outside() : Has("menu") ? tour.Menu() : Has("film") ? tour.Film() : Has("story") ? tour.Story() : tour.Round();
            }
            else if (Has("-demoMic"))
            {
                var test = gameObject.AddComponent<MicTest.MicTest>();
                yield return test.RunAutomatic(new SyntheticVoice(14f, 2f, true), System.IO.Path.Combine(Application.temporaryCachePath, "mic-demo"));
            }
            // The long proof, for test evenings. Esc goes on to the menu.
            else if (Has("-micTest")) gameObject.AddComponent<MicTest.MicTest>();
            else if (Has("-check")) Finish("start", RulesCheck.Run(), "");
            else if (SteamSession.StartedGame && _rooms.Open()) Settings.UseSteamLanguage(GetComponent<SteamSession>().Language);
        }

        private void Update()
        {
            if (!_local || _session.PlayersSeen == _playersSeen) return;
            _playersSeen = _session.PlayersSeen;
            Debug.Log($"[session] players {_playersSeen}");
        }

        private void OnDestroy()
        {
            Settings.Changed -= UseVoiceSettings;
            RoomLink.Changed -= Walker.PaintAll;
        }

        private static void UseVoiceSettings()
        {
            foreach (var microphone in Microphone.devices) LocalVoice.Current.SetEcho(microphone, Settings.Now.Echoes.TryGetValue(microphone, out var echo) ? echo : (float?)null);
            foreach (var microphone in Settings.Now.ShoutThresholds) LocalVoice.Current.SetThreshold(microphone.Key, microphone.Value);
            var chosen = Settings.Now.Microphone == "" ? null : Settings.Now.Microphone;
            // Choosing it again would open it again, in the middle of what somebody says.
            if (LocalVoice.Current.Chosen != chosen) LocalVoice.Current.Choose(chosen);
        }

        // Beside where the bags will be, as docs/MECANICAS.md asks: the cabins and the luggage car first.
        private static Pose StartPlace(int player)
        {
            var order = new[] { TrainPlan.Cabin1, TrainPlan.Cabin2, TrainPlan.Cabin3, TrainPlan.Luggage, TrainPlan.Restaurant, TrainPlan.CorridorB };
            var room = TrainPlan.Rooms[order[player % order.Length]];
            return new Pose(new Vector3(room.CentreX, 0.05f, room.CentreZ), Quaternion.Euler(0f, 180f, 0f));
        }

        private static void FailOnException(string message, string stack, LogType type)
        {
            if (type == LogType.Exception) Application.Quit(1);
        }

        private void Finish(string what, string problem, string report)
        {
            Show(what, problem, report);
            Application.Quit(problem == null ? 0 : 1);
        }

        private void Show(string what, string problem, string report)
        {
            Debug.Log("[check] " + (problem == null ? $"{what} OK {report}" : $"{what} FAILED: {problem}"));
        }

        private static bool Has(string argument) => Array.IndexOf(Environment.GetCommandLineArgs(), argument) >= 0;
    }
}
