using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NotMyBag.Client;
using NotMyBag.Host;
using NotMyBag.Match;
using NotMyBag.Net;
using NotMyBag.Rules;
using UnityEngine;
using UnityEngine.Scripting;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace NotMyBag.Bootstrap
{
    /// <summary>
    /// A match of two short stations in four windows, three of them with a bad connection. The first player is always caught with
    /// their own item, the others always vote for them, and they vote for the second player. Each window works out the coins it should get.
    /// </summary>
    [Check("checkTrialHost", "four on trial")]
    [Check("checkTrialJoin", "four on trial")]
    [Preserve, DefaultExecutionOrder(200)]
    public sealed class TrialCheck : MonoBehaviour, ICheck
    {
        private const int Players = 4;

        private static readonly RulesConfig Short = new RulesConfig
        {
            BoardingMs = 2000, NoticeFromMs = 4000, NoticeToMs = 4000, NoticeToSealMs = 500, TunnelFromMs = 5000, TunnelToMs = 5000, TunnelMs = 500,
            BrakeAfterTunnelMs = 500, JourneyMs = 6500, InspectionMs = 1500, DiscussionMs = 1500, VotingMs = 2500, ReplayMs = 2000, Stations = 2
        };

        private readonly List<int> _expected = new List<int>();
        private readonly Dictionary<int, (Vector3 Hips, Vector3 Front)> _drawn = new Dictionary<int, (Vector3, Vector3)>();
        private Keyboard _keys;
        private string _secret;

        public string Problem { get; private set; }
        public string Report { get; private set; } = "";

        private static Walker Me => Walker.Mine;
        private static PlayerView View => PlayerLink.View;

        public IEnumerator Run(string argument)
        {
            var host = argument.EndsWith("Host");
            Application.targetFrameRate = 60;
            var session = GetComponent<Session>();
            using var link = host ? null : new BadLink(75, 0.03);
            GetComponent<TableHost>().Config = Short;
            RoomLink.Current.MyName = host ? "Constança" : "Convidado " + System.Diagnostics.Process.GetCurrentProcess().Id;
            if (host) session.Host(false, 6); else session.Join(false, "127.0.0.1", link.Port);
            yield return Until(() => Me != null && Me.Seat >= 0 && session.PlayersSeen == Players, "four players never met", 40f);
            PlayerLink.ViewChanged += Watch;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            _keys = InputSystem.AddDevice<Keyboard>();
            Walker.HasMouse = true;
            // The last one walks into the host, and must not see them from the inside.
            if (Me.Seat == Players - 1)
            {
                yield return new WaitForSeconds(0.5f);
                var other = Walker.All.First(w => w.Seat == 0);
                foreach (var (away, seen) in new[] { (0.2f, false), (0.9f, true) })
                {
                    Me.PlaceAt(other.transform.position.x + away, other.transform.position.z, 270f, 0f);
                    yield return new WaitForSeconds(0.3f);
                    if (Body.Of(other).Shown != seen) Fail($"the body of somebody {away} m away is {(seen ? "hidden" : "drawn")}");
                }
            }
            if (host)
            {
                yield return new WaitForSeconds(3f);
                GetComponent<TableHost>().StartMatch();
            }
            for (var station = 1; station <= Short.Stations && Problem == null; station++) yield return Station(station);
            yield return Until(() => View.Phase == Phase.Final, "the match never ended");
            if (Problem == null && View.Totals[Me.Seat] != _expected.Sum()) Fail($"a total of {View.Totals[Me.Seat]} instead of {string.Join(" + ", _expected)}");
            Problem ??= _secret;
            Report += $"coins {string.Join(" + ", _expected)}, ping {session.Ping} ms; ";
            if (!host && link.Doubt is { } doubt) Fail(doubt);
            yield return WithoutOne(session, host);
            PlayerLink.ViewChanged -= Watch;
            InputSystem.RemoveDevice(_keys);
            if (host) yield return WhoLeft();
            session.Leave();
            // The bad link must live long enough to deliver the goodbye.
            yield return new WaitForSeconds(0.5f);
        }

        /// <summary>The guests leave in the middle of a trial. Their names stay, and the host is told.</summary>
        private IEnumerator WhoLeft()
        {
            var names = Enumerable.Range(0, Players).Select(Names.Of).ToArray();
            yield return Until(() => Moments.Current.Gone >= 0, "nobody was seen leaving");
            yield return new WaitForSeconds(2f);
            if (Problem == null && (!names[2].StartsWith("Convidado") || !Enumerable.Range(0, Players).Select(Names.Of).SequenceEqual(names))) Fail($"{string.Join(", ", names)} became {string.Join(", ", Enumerable.Range(0, Players).Select(Names.Of))}");
            Report += "names stay; ";
        }

        /// <summary>The second player leaves and the other three start again, with a hole between them.</summary>
        private IEnumerator WithoutOne(Session session, bool host)
        {
            // Now, because the host may start again before a slow guest gets further down.
            var before = View.Deal;
            yield return new WaitForSeconds(1f);
            if (Problem != null || Me.Seat == 1) yield break;
            yield return Until(() => Walker.All.Count == Players - 1, "the second player never left");
            // The host looks for missing players 30 times a second.
            yield return new WaitForSeconds(0.2f);
            if (host) GetComponent<TableHost>().StartMatch();
            yield return Until(() => View.Deal != before && View.Phase == Phase.Journey, "three never started again");
            if (Problem == null && !View.Bags.Select(b => b.Room >= 0).SequenceEqual(new[] { true, false, true, true })) Fail("the empty seat has a bag");
            yield return Until(() => View.Stage != Stage.None && View.Stage != Stage.Opening, "three were never judged");
            yield return null;
            if (Problem == null && (Walker.Watching == null || Me.Room != TrainPlan.Restaurant)) Fail("three were not taken to the restaurant");
            Report += "three went on without the fourth; ";
        }

        private IEnumerator Station(int station)
        {
            yield return Until(() => View.Phase == Phase.Journey && View.Station == station, $"station {station} never left");
            if (Problem != null) yield break;
            var mine = View.MyItem;
            if (Me.Seat == 0)
            {
                PlayerLink.Mine.Request(Ask.OpenBag, 0);
                yield return Until(() => View.IsBagOpen, "my bag did not open", 5f);
                PlayerLink.Mine.Request(Ask.Take, mine);
                yield return Until(() => View.Carried == mine, "did not take my item", 5f);
            }
            var suspect = Me.Seat == 0 ? 1 : 0;
            yield return Until(() => View.Phase == Phase.Braked, "no brake", 30f);
            // What was drawn in the first frame that knew of the brake, however late the others arrive over a bad link.
            yield return null;
            Seated("in the first picture");
            if (Effects.Seen > 0f) Fail("the first picture of the trial is not covered");
            // Everybody shakes their mouse until the end of the trials.
            Me.Driver = () => new WalkInput { Yaw = 180f + 120f * Mathf.Sin(Time.time * 5f + Me.Seat) };
            yield return Until(() => View.Stage == Stage.Discussion, "no trial");
            yield return new WaitForSeconds(0.5f);
            if (Problem != null) yield break;
            Seated("while people talk");
            if (Walker.Watching == null || Me.Room != TrainPlan.Restaurant) Fail("not taken to the restaurant");
            foreach (var walker in Walker.All)
            {
                var at = Camera.main.WorldToViewportPoint(walker.transform.position + Vector3.up * 1.5f);
                if (at.z < 0f || at.x < 0f || at.x > 1f || at.y < 0f || at.y > 1f) Fail($"player {walker.Seat + 1} is out of the picture at {at}");
            }
            if (!View.Finds.Any(f => f.Person == 0)) Fail("the first player was not caught");
            for (var trial = 0; trial < View.Trials && Problem == null; trial++)
            {
                yield return Until(() => View.Stage == Stage.Voting && View.Trial == trial, $"no vote {trial}");
                yield return null;
                InputSystem.QueueStateEvent(_keys, new KeyboardState(Key.Digit1 + suspect));
                yield return null;
                yield return null;
                InputSystem.QueueStateEvent(_keys, new KeyboardState());
                yield return Until(() => View.MyVote == suspect, "the vote was not taken", 2f);
                Seated("while people vote");
                // The mouse chooses a name. If it turned the head too, everybody would see for whom. A bad link brings the last look of the discussion late.
                var still = 0;
                bool Still() => (still = Walker.All.All(w => Mathf.Abs(Mathf.DeltaAngle(Walker.FacingCamera, w.transform.eulerAngles.y)) < 1f) ? still + 1 : 0) > 10;
                yield return Until(() => Still() || View.Stage != Stage.Voting, "");
                if (Problem == null && still <= 10) Fail("the look of somebody is sent during the vote");
            }
            Me.Driver = null;
            yield return Until(() => View.Stage == Stage.Replay, "no replay");
            if (Problem != null) yield break;
            yield return null;
            if (BodyView.Bowed != 0 || !Body.Of(Walker.All.First(w => w.Seat == 0)).State.IsConvicted) Fail("whoever is convicted last does not hang their head");
            if (View.Truths.Count != Players || View.Truths.First(t => t.Kind == mine).Owner != Me.Seat) Fail("the truth is wrong");
            if (View.Votes.Count != Players * View.Trials) Fail($"{View.Votes.Count} votes");
            if (View.Moves.Count != 1 || View.Moves[0].Who != 0 || !View.Moves[0].Out) Fail("the moves are wrong");
            if (View.Verdicts.Count != View.Trials || View.Verdicts.Any(v => v.Convicted != 0)) Fail("a wrong verdict");
            var coins = Expected(mine) * (station == Short.Stations ? 2 : 1);
            _expected.Add(coins);
            yield return Until(() => View.Coins.Count > 0, "no coins");
            if (Problem == null && View.Coins[Me.Seat] != coins) Fail($"station {station}: {View.Coins[Me.Seat]} coins instead of {coins}");
            if (Problem == null && View.MyCoins.Sum() != coins) Fail($"station {station}: {coins} coins came from {string.Join(" ", View.MyCoins)}");
            Report += $"station {station}: {View.Coins.Count} seats paid; ";
        }

        // As the picture has it: the network turns the player, and the body with them, before the body takes its place again.
        private void LateUpdate()
        {
            foreach (var walker in Walker.All) if (Body.Of(walker) is { } body) _drawn[walker.Seat] = (body.Bone("Hips").position, body.Bone("Root").forward);
        }

        private void Seated(string when)
        {
            foreach (var walker in Walker.All)
            {
                if (Problem != null || BodyView.Bowed == walker.Seat || !_drawn.TryGetValue(walker.Seat, out var drawn)) continue;
                var (hips, front) = drawn;
                if (Mathf.Abs(hips.x - TrialView.OnBench(walker.Seat).x) > 0.1f || Mathf.Abs(hips.z - BodyView.BenchZ) > 0.12f || hips.y > 0.62f) Fail($"player {walker.Seat + 1} is not on the bench {when}, but at {hips}");
                if (Vector3.Angle(front, Vector3.back) > 0.5f) Fail($"player {walker.Seat + 1} faces {front} {when}");
            }
        }

        // From the table in docs/MECANICAS.md, section 6. The first player is convicted every time, and the vote of the owner never counts.
        private int Expected(int mine)
        {
            var large = ItemKinds.All[mine].Size == ItemSize.Large;
            // Only the first player takes their item out of their bag, and they are caught with it.
            var coins = View.Finds.Any(f => f.Kind == mine) ? 0 : Short.HiddenOwnBag;
            foreach (var verdict in View.Verdicts)
            {
                var owner = View.Truths.First(t => t.Kind == verdict.Kind).Owner;
                if (Me.Seat == 0) coins += owner == 0 ? (large ? -3 : -2) : owner == 1 ? -1 + 1 : -1;
                else coins += owner == 0 || owner == Me.Seat ? 1 : -1;
            }
            return coins;
        }

        // Every message, not only those that a frame happens to see.
        private void Watch()
        {
            if (View.Stage != Stage.Replay && View.Truths.Count + View.Votes.Count + View.Moves.Count > 0 && View.Stage != Stage.Over) _secret ??= $"told the truth during {View.Stage}";
            if (View.Coins.Count > 0 && View.Phase != Phase.Boarding && View.Phase != Phase.Final) _secret ??= $"told the coins during {View.Phase}";
            if (View.Totals.Count != View.Coins.Count) _secret ??= $"told the totals during {View.Phase}";
        }

        private IEnumerator Until(Func<bool> done, string problem, float seconds = 20f)
        {
            if (Problem != null) yield break;
            var end = Time.realtimeSinceStartup + seconds;
            while (!done() && Time.realtimeSinceStartup < end) yield return null;
            if (!done()) Fail(problem);
        }

        private void Fail(string problem) => Problem ??= problem;
    }
}
