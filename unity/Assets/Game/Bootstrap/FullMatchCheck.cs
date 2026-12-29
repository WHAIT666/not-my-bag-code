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

namespace NotMyBag.Bootstrap
{
    /// <summary>
    /// Six games play a whole match of five stations by themselves, five of them over a bad connection. Each one has the mind of a
    /// stand-in, that knows only what its own window was told. Nothing may throw, and all six must end with the same coins.
    /// </summary>
    [Check("checkMatchHost", "whole match")]
    [Check("checkMatchJoin", "whole match")]
    [Preserve]
    public sealed class FullMatchCheck : MonoBehaviour, ICheck
    {
        private const int Players = 6;
        private const float AsksAgainAfter = 0.6f, MatchSeconds = 420f;

        // Every part of a real station, in less time.
        private static readonly RulesConfig Short = new RulesConfig
        {
            BoardingMs = 5000, NoticeFromMs = 16000, NoticeToMs = 18000, NoticeToSealMs = 8000, TunnelFromMs = 27000, TunnelToMs = 29000, TunnelMs = 4000,
            BrakeAfterTunnelMs = 3000, JourneyMs = 42000, InspectionMs = 3000, DiscussionMs = 3000, VotingMs = 5000, ReplayMs = 4000,
            Bell1FromMs = 4000, Bell1ToMs = 6000, Bell2FromMs = 10000, Bell2ToMs = 12000, Bell5FromMs = 7000, Bell5ToMs = 9000
        };

        private readonly Dictionary<(Ask, int), float> _asked = new Dictionary<(Ask, int), float>();
        private readonly HashSet<string> _seen = new HashSet<string>();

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
            if (host) session.Host(false, Players); else session.Join(false, "127.0.0.1", link.Port);
            var end = Time.realtimeSinceStartup + 60f;
            while ((Me == null || Me.Seat < 0 || session.PlayersSeen < Players) && Time.realtimeSinceStartup < end) yield return null;
            if (Me == null || session.PlayersSeen < Players) { Problem = $"six players never met, only {session.PlayersSeen}"; yield break; }
            if (host)
            {
                yield return new WaitForSeconds(1.5f);
                GetComponent<TableHost>().StartMatch();
            }
            var mind = new Passenger(Me.Seat, new System.Random(Me.Seat * 77 + 5).NextDouble);
            Me.Driver = () => new WalkInput { Yaw = mind.Yaw };
            end = Time.realtimeSinceStartup + MatchSeconds;
            var stations = 0;
            while (View.Phase != Phase.Final && Time.realtimeSinceStartup < end)
            {
                if (session.PlayersSeen < Players) { Problem = $"a player was lost at station {View.Station}"; yield break; }
                var others = Walker.All.Where(w => w != Me).Select(w => (w.transform.position.x, w.transform.position.z)).ToList();
                mind.Step((int)(Time.unscaledTime * 1000f), View, others, Request);
                if (View.Phase == Phase.Journey) Me.PlaceAt(mind.X, mind.Z, mind.Yaw, 0f);
                stations = Mathf.Max(stations, View.Station);
                Remember();
                yield return null;
            }
            if (View.Phase != Phase.Final) { Problem = $"the match stopped at station {View.Station}, {View.Phase} {View.Stage}"; yield break; }
            if (stations != Short.Stations || View.Totals.Count != Players) Problem = $"{stations} stations and {View.Totals.Count} totals";
            foreach (var part in new[] { "trial", "bell", "served", "large item", "vote" }) if (!_seen.Contains(part)) Problem ??= $"nobody saw a {part} in the whole match";
            if (!host && link.Doubt is { } doubt) Problem ??= doubt;
            // The same line in every window: tools/partida.ps1 compares them.
            Report = $"totals {string.Join(" ", View.Totals)}, saw {string.Join(", ", _seen.OrderBy(s => s))}";
            // The slowest window must get to the end too.
            yield return new WaitForSecondsRealtime(4f);
            session.Leave();
            yield return new WaitForSeconds(0.5f);
        }

        // The mind asks again at once when nothing changed, and an answer takes a while to come over the network.
        private bool Request(Ask ask, int index)
        {
            if (_asked.TryGetValue((ask, index), out var at) && Time.unscaledTime - at < AsksAgainAfter) return true;
            _asked[(ask, index)] = Time.unscaledTime;
            PlayerLink.Mine.Request(ask, index);
            return true;
        }

        private void Remember()
        {
            if (View.Trials > 0) _seen.Add("trial");
            if (View.Rings.Count > 0) _seen.Add("bell");
            if (View.Rings.Any(r => r.Now == BellNow.Served)) _seen.Add("served");
            if (View.People.Any(p => p.InHand >= 0)) _seen.Add("large item");
            if (View.MyVote >= 0) _seen.Add("vote");
            if (View.People.Any(p => p.HasTray)) _seen.Add("tray");
            if (View.People.Any(p => p.Smells)) _seen.Add("smell");
        }
    }
}
