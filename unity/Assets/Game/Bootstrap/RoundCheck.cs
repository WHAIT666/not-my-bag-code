using System;
using System.Collections;
using System.Linq;
using NotMyBag.Client;
using NotMyBag.Host;
using NotMyBag.Match;
using NotMyBag.Net;
using NotMyBag.Rules;
using UnityEngine;
using UnityEngine.Scripting;

namespace NotMyBag.Bootstrap
{
    /// <summary>A match of two shorter stations, in two windows: the host, and a guest with a bad connection.</summary>
    [Check("checkRoundHost", "two rounds")]
    [Check("checkRoundJoin", "two rounds")]
    [Preserve]
    public sealed class RoundCheck : MonoBehaviour, ICheck
    {
        private static readonly RulesConfig Short = new RulesConfig
        {
            BoardingMs = 3000, NoticeFromMs = 3000, NoticeToMs = 4000, NoticeToSealMs = 3000, TunnelFromMs = 13000, TunnelToMs = 13500, TunnelMs = 2000,
            BrakeAfterTunnelMs = 500, JourneyMs = 17500, InspectionMs = 1500, DiscussionMs = 700, VotingMs = 700, ReplayMs = 1000, Stations = 2
        };

        // A lost message comes again after up to this long: LiteNetLib counts a lost ping as a second of delay. Steam does not use it.
        private const float OneResend = 1.4f;

        private float _left, _longestFrame;
        private string _times = "";

        public string Problem { get; private set; }
        public string Report { get; private set; } = "";

        private static Walker Me => Walker.Mine;
        private static PlayerView View => PlayerLink.View;

        public IEnumerator Run(string argument)
        {
            var host = argument.EndsWith("Host");
            Application.targetFrameRate = 60;
            var session = GetComponent<Session>();
            var table = GetComponent<TableHost>();
            using var link = host ? null : new BadLink(75, 0.03);
            table.Config = Short;
            RoomLink.Current.MyName = host ? "Ana" : "王小明";
            if (host) session.Host(false, 6); else session.Join(false, "127.0.0.1", link.Port);
            yield return Until(() => Me != null && Me.Seat >= 0 && session.PlayersSeen == 2, "two players never met");
            yield return Room(host);
            if (host)
            {
                yield return new WaitForSeconds(1f);
                table.StartMatch();
            }
            for (var round = 1; round <= Short.Stations && Problem == null; round++) yield return OneRound(round, host);
            yield return Until(() => View.Phase == Phase.Final, "the match never ended");
            Report += $"ping {session.Ping} ms";
            if (!host && link.Doubt is { } doubt) Fail(doubt);
            if (host) yield return new WaitForSeconds(2f);
            session.Leave();
        }

        /// <summary>The guest chooses, and both windows see the same people and the times of the host.</summary>
        private IEnumerator Room(bool host)
        {
            if (!host) RoomLink.Current.Choose(3, 5, true);
            RoomChoices.Person Guest() => RoomLink.Now.People[1];
            yield return Until(() => Guest().IsReady && RoomLink.Now.People[0].IsHere && Names.Of(0) == "Ana", "the choices never arrived");
            if (Names.Of(1) != "王小明" || Body.CharacterOf(1) != 3 || Walker.ColourOf(1) != 5 || Walker.ColourOf(5) != 1) Fail($"the guest is {Names.Of(1)}, {Body.CharacterOf(1)}, {Walker.ColourOf(1)}");
            if (RoomLink.Now.Rules.BoardingMs != Short.BoardingMs || RoomLink.Now.Rules.VotingMs != Short.VotingMs || RoomLink.Now.Rules.Stations != Short.Stations) Fail("this window has other times than the host");
            Report += "same room in both, ";
        }

        private IEnumerator OneRound(int round, bool host)
        {
            var outside = GetComponent<Outside>();
            yield return Until(() => View.Phase == Phase.Boarding && View.Deal == round, $"round {round} never boarded");
            if (Problem != null) yield break;
            Me.Driver = () => new WalkInput { Yaw = 180f, Move = Vector2.up, Run = true };
            yield return new WaitForSeconds(0.7f);
            var (x, z) = TrainPlan.BagPlace(View.Bags[Me.Seat].Room, View.Bags[Me.Seat].Place);
            if (new Vector2(Me.transform.position.x - x, Me.transform.position.z - z).magnitude > 1.1f) Fail($"boarded at {Me.transform.position}, far from the bag, or walked away");
            yield return Until(() => View.Phase == Phase.Journey, "the train never left");
            (_left, _longestFrame, _times) = (Time.realtimeSinceStartup, 0f, "");
            yield return new WaitForSeconds(0.5f);
            if (Problem == null && z - Me.transform.position.z < 2f) Fail("still held after the train left");

            yield return Until(() => View.NoticeBag >= 0, "no notice");
            if (Problem != null) yield break;
            var notice = View.NoticeBag;
            (x, z) = TrainPlan.BagPlace(View.Bags[notice].Room, View.Bags[notice].Place);
            Me.Driver = () => Autopilot.Towards(Me, x, z - 0.8f);
            Note("notice");
            yield return Until(() => View.IsSealed, "never sealed");
            Note("sealed");
            yield return Until(() => new Vector2(Me.transform.position.x - x, Me.transform.position.z - z).magnitude < 0.9f, "never reached the sealed bag", 7f);
            Note("at the bag");
            PlayerLink.Mine.Request(Ask.OpenBag, notice);
            yield return new WaitForSeconds(0.6f);
            if (View.MyBagInUse >= 0) Fail("opened a sealed bag");

            yield return Until(() => View.IsDark && outside.Dark, "no tunnel");
            Note("dark");
            var dark = Time.realtimeSinceStartup;
            yield return Until(() => !View.IsDark && !outside.Dark, "the tunnel never ended");
            Note("light");
            dark = Time.realtimeSinceStartup - dark;
            if (Problem == null && Mathf.Abs(dark - Short.TunnelMs / 1000f) > (host ? 0.4f : OneResend)) Fail($"a tunnel of {dark:F2} s");
            yield return Until(() => View.Phase == Phase.Braked, "never braked");
            if (Problem != null) yield break;
            if (View.Finds.Count == 0 || View.Finds[0].Bag != notice) Fail("the inspector did not open the bag of the notice first");
            // Time to be taken to the restaurant.
            yield return null;
            yield return null;
            var held = Me.transform.position;
            if (Me.Room != TrainPlan.Restaurant) Fail("not taken to the restaurant");
            Me.Driver = () => new WalkInput { Yaw = 180f, Move = Vector2.up };
            yield return new WaitForSeconds(0.4f);
            if ((Me.transform.position - held).magnitude > 0.05f) Fail("walked after the brake");
            Report += $"round {round}:{_times}, bag {notice}, dark {dark:F1} s, found {string.Join(" ", View.Finds.Select(f => $"{f.Bag}:{f.Kind}"))}; ";
        }

        private void Update() => _longestFrame = Mathf.Max(_longestFrame, Time.unscaledDeltaTime);

        // Seconds since the train left, to know what was late when something is.
        private void Note(string what) => _times += $" {what} {Time.realtimeSinceStartup - _left:F2}";

        private IEnumerator Until(Func<bool> done, string problem, float seconds = 20f)
        {
            if (Problem != null) yield break;
            var end = Time.realtimeSinceStartup + seconds;
            while (!done() && Time.realtimeSinceStartup < end) yield return null;
            if (!done()) Fail(problem);
        }

        private void Fail(string problem) => Problem ??= $"{problem} (deal {View.Deal}:{_times}, longest frame {_longestFrame * 1000f:F0} ms)";
    }
}
