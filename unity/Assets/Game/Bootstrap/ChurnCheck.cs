using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NotMyBag.Client;
using NotMyBag.Host;
using NotMyBag.Match;
using NotMyBag.Net;
using NotMyBag.Rules;
using NotMyBag.Text;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.Scripting;
using Front = NotMyBag.UI.Front;

namespace NotMyBag.Bootstrap
{
    /// <summary>
    /// One of several games on this PC that come and go as a plan says: people who enter and leave a room in every moment of a match, a host who leaves or dies,
    /// the same match played again and again. Each window plays with the mind of a stand-in, writes what it sees with the time of the clock on the wall, and a
    /// script outside compares the windows. In each window: no seat or colour twice, a match that never stands still, coins that add up, and nothing left after leaving.
    /// -checkChurnHost or -checkChurnJoin, with -plan "H,M:3,L" (steps below), -pace 0.4, -stations 2, -matches 3, -wait 2 (people before the host starts),
    /// -waitSeconds 6, -bad (a bad connection), -id 3 (for the dice), -life 600, -front (opens the screens, needs the graphics card), -guess, -stall 40.
    /// Steps: H host, J join, S:ms sleep, W:moment:ms[:nth] wait for a moment and then some, L leave as the button does, K die without a word, P pause, U out of the pause,
    /// M:n until n matches ended here, E stay until the connection is lost, C:n choose character and colour n times.
    /// </summary>
    [Check("checkChurnHost", "churn")]
    [Check("checkChurnJoin", "churn")]
    [Preserve]
    public sealed class ChurnCheck : MonoBehaviour, ICheck
    {
        private enum Moment { Gone, Lobby, Boarding, Journey, Notice, Sealed, Tunnel, Opening, Guessing, Discussion, Voting, Replay, Over, Final }

        private const float AsksAgainAfter = 0.6f;

        private readonly List<string> _problems = new List<string>(), _bad = new List<string>(), _done = new List<string>();
        private readonly Dictionary<(Ask, int), float> _asked = new Dictionary<(Ask, int), float>();
        private readonly List<float> _frames = new List<float>();
        private readonly int[] _paid = new int[Limits.MaxSeats];
        private readonly bool[] _changed = new bool[Limits.MaxSeats], _here = new bool[Limits.MaxSeats];
        private readonly int[] _entered = new int[Enum.GetValues(typeof(Moment)).Length];
        private System.Random _random;
        private Session _session;
        private TableHost _table;
        private BadLink _link;
        private Passenger _mind;
        private Walker _mindOf;
        private Moment _moment = Moment.Gone;
        private bool _host, _hosting, _auto, _front, _sawStart, _watching, _wasLost;
        private int _id, _matches = int.MaxValue, _wait = 1, _ended, _finals, _paidDeal = -1, _finalDeal = -1, _startDeal = -1, _mySeat = -1, _started, _lost;
        private float _waitSeconds = 6f, _stall = 40f, _lobbySince = -1f, _finalSince = -1f, _finalDelay, _progressAt, _matchBegan, _stoppedSince = -1f, _life = 600f;
        private string _progress = "";

        public string Problem { get; private set; }
        public string Report { get; private set; } = "";

        private static PlayerView View => PlayerLink.View;
        private static Walker Me => Walker.Mine;
        private static string Clock => DateTime.UtcNow.ToString("HH:mm:ss.fff");

        public IEnumerator Run(string argument)
        {
            _host = argument.EndsWith("Host");
            _id = Number("-id", _host ? 0 : 1);
            _random = new System.Random(Number("-seed", 1) * 131 + _id);
            _matches = Number("-matches", int.MaxValue);
            _wait = Number("-wait", 1);
            _waitSeconds = Number("-waitSeconds", 6);
            _life = Number("-life", 600);
            _front = Has("-front");
            var pace = float.TryParse(Value("-pace"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var p) ? p : 0.4f;
            var plan = (Value("-plan") ?? (_host ? "H,M:1,L" : "J,E")).Split(',');
            Application.SetStackTraceLogType(LogType.Log, StackTraceLogType.None);
            Application.targetFrameRate = 60;
            AudioListener.volume = 0f;
            Application.logMessageReceived += OnLog;
            (_session, _table) = (GetComponent<Session>(), GetComponent<TableHost>());
            _table.Config = MonkeyCheck.Pace(pace, Number("-stations", 2), Has("-guess") ? Mathf.RoundToInt(5000 * pace) : 0);
            var c = _table.Config;
            _stall = Number("-stall", (c.BoardingMs + c.JourneyMs + c.InspectionMs + c.ReplayMs + 3 * (c.DiscussionMs + c.VotingMs + c.GuessMs)) / 1000 + 25);
            _session.Lost += () => { _lost++; _wasLost = true; Say($"lost at {_moment}"); };
            if (Has("-bad")) _link = new BadLink(75, 0.03);
            if (_front) Front.Current.Begin();
            Say($"begins as {(_host ? "host" : "guest")} {_id}, plan {string.Join(",", plan)}, pace {pace}, port {Session.LocalPort}");
            _watching = true;
            var end = Time.realtimeSinceStartup + _life;
            foreach (var step in plan)
            {
                if (_bad.Count > 0 || Time.realtimeSinceStartup > end) break;
                yield return Do(step.Trim().Split(':'), end);
            }
            _watching = false;
            if (Time.realtimeSinceStartup > end) Fail($"the plan did not end in {_life} s");
            if (Me != null) yield return Leave();
            _link?.Dispose();
            Application.logMessageReceived -= OnLog;
            foreach (var bad in _bad.Take(5)) Fail(bad);
            if (_problems.Count > 0) Problem = string.Join("; ", _problems.Distinct().Take(8));
            Report = $"{(_host ? "host" : "guest")} {_id} did {string.Join(" ", _done)}; {_started} matches seen from the start, {_finals} ends, lost {_lost}";
        }

        private IEnumerator Do(string[] step, float end)
        {
            int Part(int at, int otherwise) => step.Length > at && int.TryParse(step[at], out var n) ? n : otherwise;
            switch (step[0])
            {
                case "H":
                    _session.Host(false, Session.PlayingSeats);
                    (_hosting, _auto) = (true, true);
                    yield return Until(() => Me != null && Me.Seat >= 0, 15f, "the host never appeared");
                    break;
                case "J":
                    for (var tries = 0; tries < 6 && (Me == null || Me.Seat < 0); tries++)
                    {
                        _wasLost = false;
                        if (_link != null) _session.Join(false, "127.0.0.1", _link.Port); else _session.Join(false, "127.0.0.1");
                        var until = Time.realtimeSinceStartup + 6f;
                        while ((Me == null || Me.Seat < 0) && !_wasLost && Time.realtimeSinceStartup < until) yield return null;
                        if (Me == null || Me.Seat < 0) yield return new WaitForSecondsRealtime(1f);
                    }
                    if (Me == null || Me.Seat < 0) { Say("could not join"); _done.Add("J:refused"); yield break; }
                    Say($"joined in seat {Me.Seat} at {Now()} of the host");
                    RoomLink.Current.Choose(_random.Next(RoomChoices.Characters), -1, true);
                    break;
                case "S":
                    yield return new WaitForSecondsRealtime(Part(1, 1000) / 1000f);
                    break;
                case "W":
                    var wanted = (Moment)Enum.Parse(typeof(Moment), step[1]);
                    var nth = _entered[(int)wanted] + Part(3, 1) - (_moment == wanted ? 1 : 0);
                    var patience = Time.realtimeSinceStartup + Mathf.Min(240f, Mathf.Max(1f, end - Time.realtimeSinceStartup));
                    while (_entered[(int)wanted] < nth && Time.realtimeSinceStartup < patience && Me != null && _bad.Count == 0) yield return null;
                    if (_entered[(int)wanted] < nth)
                    {
                        Say($"never saw {wanted}");
                        _done.Add($"W:{wanted}:missed");
                        yield break;
                    }
                    yield return new WaitForSecondsRealtime(Part(2, 0) / 1000f);
                    break;
                case "L":
                    Say($"leaves at {Now()} station {View.Station} seat {(Me == null ? -1 : Me.Seat)}");
                    _done.Add($"L@{Now()}");
                    yield return Leave();
                    yield break;
                case "K":
                    Say($"dies at {Now()} station {View.Station} seat {(Me == null ? -1 : Me.Seat)}");
                    yield return new WaitForSecondsRealtime(0.15f);
                    // At once, with no goodbye to anybody: what a PC that loses power does.
                    TerminateProcess(GetCurrentProcess(), 3);
                    break;
                case "P":
                    Walker.HasMouse = false;
                    yield return new WaitForSecondsRealtime(0.4f);
                    Say($"paused at {Now()}: time {Time.timeScale}, {Walker.All.Count} people, page {(_front && Front.Current.Open != null ? Front.Current.Open.GetType().Name : "none")}");
                    if (_front && _hosting && Walker.All.Count == 1 && View.Phase != Phase.None && View.Phase != Phase.Final && Time.timeScale != 0f) Fail("alone in the pause, and the game goes on");
                    break;
                case "U":
                    Say($"out of the pause: time {Time.timeScale}, {Walker.All.Count} people");
                    Walker.HasMouse = true;
                    yield return new WaitForSecondsRealtime(0.3f);
                    if (Time.timeScale != 1f) Fail("out of the pause, and the game stands still");
                    break;
                case "M":
                    while (_ended < Part(1, 1) && Time.realtimeSinceStartup < end && _bad.Count == 0 && Me != null) yield return null;
                    _auto = false;
                    break;
                case "E":
                    while (Me != null && Time.realtimeSinceStartup < end && _bad.Count == 0) yield return null;
                    if (Me != null) { Say("the host outlived this window"); break; }
                    yield return Gone(true);
                    break;
                case "C":
                    for (var i = 0; i < Part(1, 3) && Me != null; i++)
                    {
                        RoomLink.Current.Choose(_random.Next(RoomChoices.Characters), _random.Next(RoomChoices.Seats), _random.Next(2) == 0);
                        yield return new WaitForSecondsRealtime(0.2f + (float)_random.NextDouble() * 0.5f);
                    }
                    if (Me != null) RoomLink.Current.Choose(ready: true);
                    break;
                default:
                    Fail($"no step called {step[0]}");
                    break;
            }
            if (step[0] != "L" && step[0] != "W" && step[0] != "S") _done.Add(string.Join(":", step));
        }

        private IEnumerator Leave()
        {
            _auto = false;
            _hosting = false;
            GetComponent<UI.Rooms>().Leave();
            yield return Gone(false);
        }

        /// <summary>Out of the room, by will or not: nothing of it is left in this window.</summary>
        private IEnumerator Gone(bool lost)
        {
            yield return new WaitForSecondsRealtime(0.5f);
            var left = new List<string>();
            if (Me != null) left.Add("the player is still here");
            if (View.Phase != Phase.None) left.Add($"the view says {View.Phase}");
            if (Walker.All.Count != 0) left.Add($"{Walker.All.Count} people are left");
            if (_table.IsHosting) left.Add("the table is still there");
            if (RoomLink.Now.People.Any(q => q.IsHere)) left.Add("the room still has people");
            if (Time.timeScale != 1f) left.Add($"time runs at {Time.timeScale}");
            if (Walker.HasMouse) left.Add("the mouse is still held");
            var message = GetComponent<UI.Rooms>().Message;
            if (lost && message != Text.Say.Of("sala.lost")) left.Add($"the message is \"{message}\"");
            if (!lost && message != "") left.Add($"the message is \"{message}\"");
            if (_front && !(Front.Current.Open is UI.MenuPage) && !(Front.Current.Open is UI.ErrorPage)) left.Add($"the screen is {(Front.Current.Open == null ? "none" : Front.Current.Open.GetType().Name)}");
            if (left.Count > 0) Fail($"after {(lost ? "losing" : "leaving")} the room, " + string.Join(", ", left));
            Say(lost ? $"is out, told \"{message}\"" : "is out");
            (_mind, _mindOf, _mySeat) = (null, null, -1);
            (_sawStart, _startDeal, _paidDeal, _finalDeal, _progress) = (false, -1, -1, -1, "");
        }

        private Moment Now()
        {
            if (Me == null || Me.Seat < 0) return Moment.Gone;
            var view = View;
            switch (view.Phase)
            {
                case Phase.None: case Phase.Free: return Moment.Lobby;
                case Phase.Boarding: return Moment.Boarding;
                case Phase.Journey: return view.IsDark ? Moment.Tunnel : view.IsSealed ? Moment.Sealed : view.NoticeBag >= 0 ? Moment.Notice : Moment.Journey;
                case Phase.Final: return Moment.Final;
                default:
                    return view.Stage == Stage.Guessing ? Moment.Guessing : view.Stage == Stage.Discussion ? Moment.Discussion : view.Stage == Stage.Voting ? Moment.Voting
                        : view.Stage == Stage.Replay ? Moment.Replay : view.Stage == Stage.Over ? Moment.Over : Moment.Opening;
            }
        }

        private void Update()
        {
            if (!_watching) return;
            AudioListener.volume = 0f;
            var (now, view, moment) = (Time.realtimeSinceStartup, View, Now());
            if (moment != _moment)
            {
                _entered[(int)moment]++;
                _moment = moment;
            }
            _frames.Add(Time.unscaledDeltaTime);

            // The game only stands still in the pause of somebody who is alone, with the screens open.
            var may = _front && Front.Current.IsStopped;
            if (Time.timeScale != 0f || may) _stoppedSince = -1f;
            else if (_stoppedSince < 0f) _stoppedSince = now;
            else if (now - _stoppedSince > 0.5f) Fail($"the game stands still at {moment} with {Walker.All.Count} people");

            if (Me == null || Me.Seat < 0) return;
            if (_mySeat >= 0 && _mySeat != Me.Seat) Fail($"my seat changed from {_mySeat} to {Me.Seat}");
            _mySeat = Me.Seat;
            var seats = Walker.All.Where(w => w.Seat >= 0).Select(w => w.Seat).ToList();
            if (seats.Count != seats.Distinct().Count()) Fail($"two people in one seat: {string.Join(" ", seats)}");
            if (RoomLink.Now.People.Select(q => q.Colour).Distinct().Count() != RoomChoices.Seats) Fail($"two seats with one colour: {string.Join(" ", RoomLink.Now.People.Select(q => q.Colour))}");
            var colours = seats.Where(s => s < Limits.MaxSeats).Select(s => Walker.ColourOf(s)).ToList();
            if (colours.Count != colours.Distinct().Count()) Fail($"two people with one colour: {string.Join(" ", colours)}");

            // A match that is on goes on.
            var progress = Time.timeScale == 0f ? "" : $"{view.Deal} {view.Phase} {view.Stage} {view.Trial} {view.Station}";
            if (progress != _progress || progress == "" || moment == Moment.Lobby || moment == Moment.Final) (_progress, _progressAt) = (progress, now);
            else if (now - _progressAt > _stall)
            {
                Fail($"the match stands at {progress} for {_stall:F0} s");
                _progressAt = now;
            }

            Count(view);
            Play(view, moment);
            if (_hosting && _auto) Lead(view, moment, now);
        }

        // Coins: what each station paid must add up to the totals of the end, for every seat that had the same person, or nobody, all along.
        private void Count(PlayerView view)
        {
            for (var seat = 0; seat < Limits.MaxSeats; seat++)
            {
                var here = Walker.All.Any(w => w.Seat == seat);
                if (here != _here[seat]) _changed[seat] = true;
                _here[seat] = here;
            }
            if (view.Phase == Phase.Boarding && view.Station == 1 && view.Deal != _startDeal)
            {
                (_startDeal, _sawStart, _matchBegan) = (view.Deal, true, Time.realtimeSinceStartup);
                Array.Clear(_paid, 0, _paid.Length);
                Array.Clear(_changed, 0, _changed.Length);
                _started++;
                _frames.Clear();
                Say($"match begins night {view.Night} seat {Me.Seat} with {string.Join(" ", Walker.All.Select(w => w.Seat).OrderBy(s => s))} bags {string.Join("", view.Bags.Select(b => b.Room >= 0 ? "1" : "0"))}");
            }
            var key = view.Deal * 2 + (view.Phase == Phase.Final ? 1 : 0);
            if (view.Coins.Count > 0 && (view.Phase == Phase.Boarding || view.Phase == Phase.Final) && key != _paidDeal)
            {
                _paidDeal = key;
                for (var seat = 0; seat < view.Coins.Count && seat < _paid.Length; seat++) _paid[seat] += view.Coins[seat];
            }
            if (view.Phase != Phase.Final || view.Deal == _finalDeal) return;
            _finalDeal = view.Deal;
            _finals++;
            _ended++;
            var sums = "unseen";
            if (_sawStart)
            {
                sums = "";
                for (var seat = 0; seat < view.Totals.Count && seat < _paid.Length; seat++)
                {
                    sums += _changed[seat] ? " x" : " " + _paid[seat];
                    if (!_changed[seat] && view.Totals[seat] != PlayerView.NotShown && view.Totals[seat] != _paid[seat]) Fail($"seat {seat} ends night {view.Night} with {view.Totals[seat]} coins, and the stations paid {_paid[seat]}");
                }
            }
            _sawStart = false;
            Say($"final night {view.Night} totals {string.Join(" ", view.Totals)} | stations{sums} | seat {Me.Seat} people {string.Join(" ", Walker.All.Select(w => w.Seat).OrderBy(s => s))}");
            Sample();
        }

        // For matches in a row: what only grows.
        private void Sample()
        {
            var frames = _frames.OrderBy(f => f).ToList();
            var (middle, slow, worst) = frames.Count == 0 ? (0f, 0f, 0f) : (frames[frames.Count / 2], frames[(int)(frames.Count * 0.99f)], frames[frames.Count - 1]);
            Say($"sample match {_finals} seconds {Time.realtimeSinceStartup - _matchBegan:F1} managed {GC.GetTotalMemory(false) / 1024} KB mono {Profiler.GetMonoUsedSizeLong() / 1024} KB " +
                $"unity {Profiler.GetTotalAllocatedMemoryLong() / 1024} KB reserved {Profiler.GetTotalReservedMemoryLong() / 1024} KB objects {Resources.FindObjectsOfTypeAll<UnityEngine.Object>().Length} " +
                $"things {Resources.FindObjectsOfTypeAll<GameObject>().Length} sources {Resources.FindObjectsOfTypeAll<AudioSource>().Length} materials {Resources.FindObjectsOfTypeAll<Material>().Length} " +
                $"meshes {Resources.FindObjectsOfTypeAll<Mesh>().Length} textures {Resources.FindObjectsOfTypeAll<Texture>().Length} walkers {Walker.All.Count} " +
                $"frame {middle * 1000f:F1} ms, 99% {slow * 1000f:F1} ms, worst {worst * 1000f:F1} ms, frames {frames.Count}");
            _frames.Clear();
        }

        // The mind of a stand-in, that knows only what this window was told.
        private void Play(PlayerView view, Moment moment)
        {
            if (_mindOf != Me)
            {
                (_mindOf, _mind) = (Me, new Passenger(Me.Seat, new System.Random(Me.Seat * 77 + 5 + _id).NextDouble));
                var mind = _mind;
                Me.Driver = () => new WalkInput { Yaw = mind.Yaw };
            }
            if (view.MyItem == PlayerView.None) return;
            var others = Walker.All.Where(w => w != Me).Select(w => (w.transform.position.x, w.transform.position.z)).ToList();
            _mind.Step((int)(Time.unscaledTime * 1000f), view, others, Request);
            if (view.Phase == Phase.Journey && view.MyItem != PlayerView.None) Me.PlaceAt(_mind.X, _mind.Z, _mind.Yaw, 0f);
        }

        private bool Request(Ask ask, int index)
        {
            if (_asked.TryGetValue((ask, index), out var at) && Time.unscaledTime - at < AsksAgainAfter) return true;
            _asked[(ask, index)] = Time.unscaledTime;
            if (PlayerLink.Mine != null) PlayerLink.Mine.Request(ask, index);
            return true;
        }

        // The host starts the match when enough people came, and at the end plays again or goes back to the room.
        private void Lead(PlayerView view, Moment moment, float now)
        {
            if (moment == Moment.Lobby)
            {
                _finalSince = -1f;
                if (_lobbySince < 0f) _lobbySince = now;
                if (Walker.All.Count(w => w.Seat >= 0 && w.Seat < Limits.MaxSeats) < _wait && now - _lobbySince < _waitSeconds) return;
                if (now - _lobbySince < 1f || _ended >= _matches) return;
                _lobbySince = -1f;
                Say($"starts a match with {Walker.All.Count} people");
                _table.StartMatch();
            }
            else if (moment == Moment.Final)
            {
                _lobbySince = -1f;
                if (_finalSince < 0f) (_finalSince, _finalDelay) = (now, 0.5f + (float)_random.NextDouble() * 2.5f);
                if (now - _finalSince < _finalDelay || _ended >= _matches) return;
                _finalSince = -1f;
                var dice = _random.Next(100);
                if (dice < 25)
                {
                    Say("goes back to the room");
                    _table.BackToRoom();
                }
                else
                {
                    Say(dice < 45 ? "plays again, twice" : "plays again");
                    _table.StartMatch();
                    if (dice < 45) _table.StartMatch();
                }
            }
            else (_lobbySince, _finalSince) = (-1f, -1f);
        }

        private IEnumerator Until(Func<bool> done, float seconds, string problem)
        {
            var end = Time.realtimeSinceStartup + seconds;
            while (!done() && Time.realtimeSinceStartup < end) yield return null;
            if (!done()) Fail(problem);
        }

        private void OnLog(string message, string stack, LogType type)
        {
            if (type == LogType.Exception || type == LogType.Error || type == LogType.Assert) _bad.Add($"{type}: {message} {(stack ?? "").Split('\n').FirstOrDefault()}");
        }

        private void Say(string what) => Debug.Log($"[churn] {Clock} {(_host ? "host" : "guest")} {_id}: {what}");

        private void Fail(string problem)
        {
            if (_problems.Contains(problem)) return;
            _problems.Add(problem);
            Say("FAILS: " + problem);
        }

        [System.Runtime.InteropServices.DllImport("kernel32.dll")]
        private static extern IntPtr GetCurrentProcess();

        [System.Runtime.InteropServices.DllImport("kernel32.dll")]
        private static extern bool TerminateProcess(IntPtr process, uint code);

        private static bool Has(string argument) => Array.IndexOf(Environment.GetCommandLineArgs(), argument) >= 0;

        private static string Value(string argument)
        {
            var all = Environment.GetCommandLineArgs();
            var at = Array.IndexOf(all, argument);
            return at >= 0 && at + 1 < all.Length ? all[at + 1] : null;
        }

        private static int Number(string argument, int otherwise) => int.TryParse(Value(argument), out var n) ? n : otherwise;
    }
}
