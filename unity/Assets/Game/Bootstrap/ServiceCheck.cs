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
    /// <summary>One journey in four windows, with bad connections: player 2 serves the soups, player 3 the window, and players 1 and 4 make the bed. Each checks their own tips.</summary>
    [Check("checkServiceHost", "service")]
    [Check("checkServiceJoin", "service")]
    [Preserve]
    public sealed class ServiceCheck : MonoBehaviour, ICheck
    {
        // Longer between bells than the real one, because one player has to fetch both soups.
        private static readonly RulesConfig Short = new RulesConfig
        {
            BoardingMs = 2000, Bell1FromMs = 1000, Bell1ToMs = 1500, Bell2FromMs = 13000, Bell2ToMs = 13500, NoticeFromMs = 15000, NoticeToMs = 15500, NoticeToSealMs = 8000,
            TunnelFromMs = 36000, TunnelToMs = 36000, TunnelMs = 2000, BrakeAfterTunnelMs = 14000, JourneyMs = 52500, InspectionMs = 500, DiscussionMs = 200, VotingMs = 200, ReplayMs = 500, Stations = 2
        };

        private const int SoupSeat = 1, WindowSeat = 2;
        private static readonly int[] Expected = { 1, 1, 1, 1 };

        private int _sawServing, _sawNapkins;      // one bit per seat
        private bool _sawTray;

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
            if (host) session.Host(false, 6); else session.Join(false, "127.0.0.1", link.Port);
            yield return Until(() => Me != null && Me.Seat >= 0 && session.PlayersSeen == 4, "four players never met", 20f);
            if (host)
            {
                yield return new WaitForSeconds(1f);
                table.StartMatch();
            }
            yield return Until(() => View.Phase == Phase.Journey, "the train never left", 20f);
            var tips = 0;
            while (Problem == null && View.Phase == Phase.Journey)
            {
                tips = Mathf.Max(tips, View.MyTips);
                for (var seat = 0; seat < View.People.Count; seat++)
                {
                    if (seat == Me.Seat) continue;
                    _sawTray |= View.People[seat].HasTray;
                    if (View.People[seat].IsServing) _sawServing |= 1 << seat;
                    if (View.People[seat].OnTray != PlayerView.None) Fail("saw what is on a tray under its lid");
                }
                _sawNapkins |= View.Rings.Aggregate(0, (seats, r) => seats | r.ServedBy);
                Work();
                yield return null;
            }
            if (Problem == null)
            {
                Report = string.Join(" ", View.Rings.Select(r => $"{r.Kind}:{r.Now}")) + $", {tips} tips, ping {session.Ping} ms";
                if (View.Rings.Count != 4 || View.Rings.Any(r => r.Now != BellNow.Served)) Fail("a bell was not served: " + Report);
                else if (tips != Expected[Me.Seat]) Fail($"{tips} tips instead of {Expected[Me.Seat]}");
                if (!host && link.Doubt is { } doubt) Fail(doubt);
            }
            // The tips come with the coins of the station.
            yield return Until(() => View.Coins.Count == 4, "the coins never came", 30f);
            if (Problem == null) Report += $", coins {string.Join(" ", View.Coins)}, saw tray {_sawTray} serving {_sawServing} napkins {_sawNapkins}";
            if (host) yield return new WaitForSeconds(2f);
            session.Leave();
        }

        // One step of what this player does in the service.
        private void Work()
        {
            if (View.MyRing != PlayerView.None) return;
            var job = Me.Seat == SoupSeat ? BellKind.Soup : Me.Seat == WindowSeat ? BellKind.Window : BellKind.Together;
            var ring = View.Rings.FindIndex(r => r.Now == BellNow.Ringing && r.Kind == job);
            var calls = ring >= 0 && (job != BellKind.Soup || View.MyTray == Tray.Soup);
            var (x, z) = calls ? TrainPlan.ServicePlace(View.Rings[ring].Room, job) : TrainPlan.Counter;
            // One on each side of the bed.
            if (calls && job == BellKind.Together) x += Me.Seat == 0 ? 0.55f : -0.55f; else z += calls ? 0.1f : 0.6f;
            Me.Driver = () => Autopilot.Towards(Me, x, z);
            if (new Vector2(Me.transform.position.x - x, Me.transform.position.z - z).magnitude > 0.3f || Me.IsMoving) return;
            if (Time.frameCount % 20 != 0) return;
            if (calls) PlayerLink.Mine.Request(Ask.Serve);
            else if (job == BellKind.Soup && View.MyTray == Tray.None) PlayerLink.Mine.Request(Ask.TakeTray);
        }

        private IEnumerator Until(Func<bool> done, string problem, float seconds)
        {
            var end = Time.realtimeSinceStartup + seconds;
            while (!done() && Time.realtimeSinceStartup < end) yield return null;
            if (!done()) Fail(problem);
        }

        private void Fail(string problem) => Problem ??= problem;
    }
}
