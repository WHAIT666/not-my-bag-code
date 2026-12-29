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
using NotMyBag.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Scripting;
using UnityEngine.UIElements;
using Front = NotMyBag.UI.Front;
using Heads = NotMyBag.UI.Heads;
using Words = NotMyBag.UI.Words;

namespace NotMyBag.Bootstrap
{
    /// <summary>
    /// Plays the first station of the practice from the menu, with a simulated keyboard, and reads the screens as a person would: the five phrases
    /// must come, in their order, and none of the others. It also stops the game, looks for names over heads, and leaves from the end.
    /// </summary>
    [Check("checkPractice", "practice")]
    [Preserve]
    public sealed class PracticeCheck : MonoBehaviour, ICheck
    {
        // Every part of a real station, in less time.
        private static readonly RulesConfig Short = new RulesConfig
        {
            BoardingMs = 4000, NoticeFromMs = 19000, NoticeToMs = 20000, NoticeToSealMs = 8000, TunnelFromMs = 29000, TunnelToMs = 29500, TunnelMs = 2000,
            BrakeAfterTunnelMs = 500, JourneyMs = 33000, InspectionMs = 3000, DiscussionMs = 6000, VotingMs = 1000, ReplayMs = 1000, Bell1FromMs = 4000, Bell1ToMs = 5000
        };

        private readonly List<string> _read = new List<string>();
        private readonly Dictionary<string, Func<string, bool>> _phrases = new Dictionary<string, Func<string, bool>>();
        private Keyboard _keys;
        private bool _braked;
        private float _brakedAt = -1f, _lateBy = -1f;

        public string Problem { get; private set; }
        public string Report { get; private set; } = "";

        private static PlayerView View => PlayerLink.View;
        private static Walker Me => Walker.Mine;

        public IEnumerator Run(string argument)
        {
            File.Delete(Settings.FilePath);
            Settings.Change(_ => { });
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            _keys = InputSystem.AddDevice<Keyboard>();
            void Whole(string name, string text) => _phrases[name] = words => words == text;
            // Around the seconds, which run.
            var notice = Say.Of("viagem.hint_notice", ("seconds", 7)).Split('7');
            Whole("goal", Say.Of("viagem.goal"));
            Whole("hide", Say.Of("viagem.hint_hide"));
            Whole("carry", Say.Of("viagem.hint_carry"));
            _phrases["notice"] = words => words.StartsWith(notice[0]);
            Whole("ask", Say.Of("julgamento.hint_ask"));
            Whole("bell", Say.Of("viagem.hint_bell"));
            Whole("noise", Say.Of("viagem.hint_noise", ("points", Short.NoisePointsPerPlayer)));
            Whole("dark", Say.Of("viagem.hint_dark"));
            Whole("brake", Say.Of("viagem.hint_brake"));
            Whole("sealed", Say.Of("viagem.hint_sealed"));
            Whole("dirty", Say.Of("viagem.hint_dirty"));
            Whole("tray", Say.Of("viagem.hint_tray"));

            GetComponent<TableHost>().Config = Short;
            Front.Current.Begin();
            Front.Current.Train();
            yield return Until(() => View.Phase == Phase.Boarding, "the practice never started");
            if (View.Stations != 3) Fail($"the practice has {View.Stations} stations");
            yield return Until(() => View.Phase == Phase.Journey, "the train never left");
            // The item is in the bag in front of them. They take it and keep it, to be caught.
            yield return new WaitForSeconds(4f);
            yield return Tap(Key.E);
            yield return Until(() => View.IsBagOpen, "the bag never opened");
            yield return Tap((Key)((int)Key.Digit1 + View.Contents.IndexOf(View.MyItem)));
            yield return Until(() => View.Carried == View.MyItem, "the item stayed in the bag");
            yield return Tap(Key.E);
            yield return Until(() => !View.IsBagOpen, "the bag never closed");
            yield return Stop();
            yield return Names();
            yield return Until(() => View.Phase == Phase.Braked, "the train never braked", 45f);
            yield return Until(() => View.Stage == Match.Stage.Voting, "nobody was on trial");

            var first = string.Join(" ", _read);
            if (first != "goal hide carry notice ask") Fail($"the first station said: {first}");
            if (_lateBy < 0f || _lateBy > 0.3f) Fail($"\"{Say.Of("julgamento.braked")}\" came {_lateBy:F2} s after the brake");
            yield return Until(() => View.Station == 2, "the second station never came");
            GetComponent<Session>().Leave();
            yield return new WaitForSeconds(0.3f);
            if (!(Front.Current.Open is UI.MenuPage)) Fail($"it ended at {Front.Current.Open?.GetType().Name}");
            yield return ComeLate();
            InputSystem.RemoveDevice(_keys);
            File.Delete(Settings.FilePath);
            Report = $"said {string.Join(", ", _read.Take(5))}" + Report;
        }

        /// <summary>Somebody comes into a room in the middle of a station: they are told so, and it is not the pause.</summary>
        private IEnumerator ComeLate()
        {
            GetComponent<Session>().HostAlone();
            yield return Until(() => Front.Current.Open is UI.LobbyPage, "no room opened");
            // The first view of the host may still be on its way, and it would end what is drawn here.
            yield return new WaitForSecondsRealtime(1f);
            var journey = new PlayerView { Phase = Phase.Journey, Deal = 9, Station = 2, Stations = 5 };
            for (var seat = 0; seat < 4; seat++)
            {
                journey.Bags.Add(new PlayerView.Bag { Room = seat == 0 ? PlayerView.None : TrainPlan.BagRooms[seat] });
                journey.People.Add(new PlayerView.Person { InHand = PlayerView.None, AtBag = PlayerView.None, OnTray = PlayerView.None, GaveTo = PlayerView.None });
            }
            PlayerLink.Pretend(journey);
            yield return new WaitForSecondsRealtime(0.5f);
            if (!(Front.Current.Open is UI.JoinedPage) || !Reads(Say.Of("pausa.joined"))) Fail($"whoever comes late finds {Front.Current.Open?.GetType().Name}");
            yield return Tap(Key.Enter);
            yield return new WaitForSecondsRealtime(0.5f);
            if (!(Front.Current.Open is UI.JourneyPage) || !Reads(Say.Of("pausa.joined"))) Fail($"and then {Front.Current.Open?.GetType().Name}");
            GetComponent<Session>().Leave();
            yield return new WaitForSecondsRealtime(0.3f);
            Report += ", late comers are told";
        }

        /// <summary>Alone, the pause stops every clock and everybody else.</summary>
        private IEnumerator Stop()
        {
            yield return Tap(Key.Escape);
            yield return new WaitForSecondsRealtime(0.3f);
            if (!(Front.Current.Open is UI.PausePage) || !Reads(Say.Of("pausa.stopped"))) Fail("the pause does not say that the game is stopped");
            string Picture() => Convert.ToBase64String(View.ToBytes()) + string.Join(",", View.Passengers.Select(p => PassengerView.At(p.Seat)));
            var (before, clock) = (Picture(), Time.time);
            yield return new WaitForSecondsRealtime(2f);
            if (Picture() != before || Time.time != clock) Fail("something moved behind the pause");
            yield return Tap(Key.Escape);
            yield return Until(() => Walker.HasMouse && Time.time > clock + 0.5f && Picture() != before, "the game did not go on after the pause");
            Report += ", stopped in the pause";
        }

        /// <summary>Somebody whose face is in sight has a name. Behind a closed door, or in another room behind a wall, nobody has.</summary>
        private IEnumerator Names()
        {
            var seat = View.Passengers[0].Seat;
            var end = Time.time + 10f;
            var seen = false;
            while (Time.time < end && !seen)
            {
                if (PassengerView.At(seat) is { } them)
                {
                    // Two steps away along the carriage, on the side with more room.
                    var room = TrainPlan.RoomAt(them.x, them.z);
                    if (room >= 0)
                    {
                        var x = them.x - TrainPlan.Rooms[room].X0 > TrainPlan.Rooms[room].X1 - them.x ? them.x - 1.3f : them.x + 1.3f;
                        Me.PlaceAt(x, them.z, x < them.x ? 90f : 270f, 0f);
                        yield return null;
                        yield return null;
                        seen = Heads.Seen.Any(h => h.Seat == seat);
                    }
                }
                yield return null;
            }
            if (!seen) Fail("nobody had a name over their head");
            var name = Match.Names.Of(seat);
            if (!StandIns.Names.Contains(name)) Fail($"the game calls its player {name}");
            if (seen && !Reads(name)) Fail($"{name} is not on the screen");

            // Turning around in the middle of a cabin. The walls are counted here step by step, and not as the names do it.
            var walls = TrainPlan.Walls().Where(w => w.Y0 < 1.2f && w.Y1 > 1.5f).ToList();
            bool IsBehindWall(int who) => PassengerView.At(who) is { } place && walls.Any(w => Crosses(w, Me.transform.position, place));
            var (hidden, wrong) = (0, new int[Limits.MaxSeats]);
            for (end = Time.time + 3f; Time.time < end;)
            {
                Me.PlaceAt(TrainPlan.Rooms[TrainPlan.Cabin2].CentreX, TrainPlan.Rooms[TrainPlan.Cabin2].CentreZ, Mathf.Repeat(Time.time * 200f, 360f), 0f);
                yield return null;
                yield return null;
                foreach (var one in View.Passengers.Where(p => IsBehindWall(p.Seat)))
                {
                    hidden++;
                    // They walk, so the picture of one frame may be a step behind.
                    wrong[one.Seat] = Heads.Seen.Any(h => h.Seat == one.Seat) ? wrong[one.Seat] + 1 : 0;
                    if (wrong[one.Seat] == 5) Fail("a name came through a wall");
                }
            }
            if (hidden == 0) Fail("nobody was behind a wall");
            Report += $", {name} has a name";
        }

        private static bool Crosses(Client.Box wall, Vector3 from, Vector3 to)
        {
            for (var i = 1; i < 200; i++)
            {
                var at = Vector3.Lerp(from, to, i / 200f);
                if (at.x > wall.X0 && at.x < wall.X1 && at.z > wall.Z0 && at.z < wall.Z1) return true;
            }
            return false;
        }

        // What is on the screen now, in the order in which it came.
        private void LateUpdate()
        {
            if (_phrases.Count == 0 || Front.Current.Open == null) return;
            if (View.Phase == Phase.Braked && !_braked) (_braked, _brakedAt) = (true, Time.time);
            foreach (var words in Front.Current.Open.Query<Words>().ToList().Where(w => w.text.Length > 10 && Shows(w)))
            {
                if (_braked && _lateBy < 0f && words.text == Say.Of("julgamento.braked")) _lateBy = Time.time - _brakedAt;
                foreach (var phrase in _phrases) if (phrase.Value(words.text) && !_read.Contains(phrase.Key)) _read.Add(phrase.Key);
            }
        }

        private static bool Reads(string text) => Front.Current.Open.Query<Words>().ToList().Any(w => w.text.Contains(text) && Shows(w));

        private static bool Shows(VisualElement e)
        {
            for (; e != null; e = e.parent) if (e.resolvedStyle.display == DisplayStyle.None) return false;
            return true;
        }

        private IEnumerator Tap(Key key)
        {
            InputSystem.QueueStateEvent(_keys, new KeyboardState(key));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(_keys, new KeyboardState());
            yield return null;
            yield return null;
        }

        private IEnumerator Until(Func<bool> done, string problem, float seconds = 20f)
        {
            var end = Time.realtimeSinceStartup + seconds;
            while (!done() && Time.realtimeSinceStartup < end) yield return null;
            if (!done()) Fail(problem);
        }

        private void Fail(string problem) => Problem = Problem == null ? problem : Problem + "; " + problem;
    }
}
