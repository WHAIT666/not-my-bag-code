using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NotMyBag.Client;
using NotMyBag.Net;
using UnityEngine;
using UnityEngine.Scripting;

namespace NotMyBag.Bootstrap
{
    /// <summary>
    /// Four windows on this PC run along the corridor over a simulated bad connection: 150 ms there and back, and 3% of
    /// messages lost. Each window must see the others move without jumps and stop in the right place.
    /// </summary>
    [Check("checkCrowdHost", "four walkers")]
    [Check("checkCrowdJoin", "four walkers")]
    [Preserve]
    public sealed class CrowdCheck : MonoBehaviour, ICheck
    {
        private const int Players = 4;
        private const float RunSeconds = 10f, StopSeconds = 7f, JumpMetres = 0.3f;

        public string Problem { get; private set; }
        public string Report { get; private set; } = "";

        public IEnumerator Run(string argument)
        {
            var host = argument.EndsWith("Host");
            Application.targetFrameRate = 60;
            var session = GetComponent<Session>();
            using var link = host ? null : new BadLink(75, 0.03);
            if (host) session.Host(false, 6); else session.Join(false, "127.0.0.1", link.Port);

            var end = Time.realtimeSinceStartup + 20f;
            while ((Walker.Mine == null || session.PlayersSeen < Players) && Time.realtimeSinceStartup < end) yield return null;
            if (Walker.Mine == null || session.PlayersSeen < Players)
            {
                Problem = $"only {session.PlayersSeen} of {Players} players appeared";
                yield break;
            }

            var me = Walker.Mine;
            var others = FindObjectsByType<Walker>().Where(w => w != me).ToList();
            var last = others.ToDictionary(w => w, w => w.transform.position);
            var seenLow = others.ToDictionary(w => w, _ => false);
            var spread = others.ToDictionary(w => w, w => new Vector2(w.transform.position.x, w.transform.position.x));
            var start = Time.time;
            me.Driver = () => Along(me, Time.time - start);
            var worst = 0f;
            var jumps = 0;
            var longestFrame = 0f;
            while (Time.time < start + RunSeconds + StopSeconds)
            {
                yield return null;
                if (Time.time > start + 1f) longestFrame = Mathf.Max(longestFrame, Time.unscaledDeltaTime);
                foreach (var other in others.Where(w => w != null))
                {
                    var at = other.transform.position;
                    // How much further than a running player could have gone in this frame.
                    var extra = Vector3.Distance(at, last[other]) - 5.5f * Time.deltaTime;
                    // The first second includes the arrival at the start line.
                    if (Time.time > start + 1f)
                    {
                        worst = Mathf.Max(worst, extra);
                        if (extra > JumpMetres)
                        {
                            jumps++;
                            Debug.Log($"[crowd] player {other.OwnerId} jumped {extra:F2} m at {Time.time - start:F2} s, at x {at.x:F2}, frame of {Time.unscaledDeltaTime * 1000f:F0} ms");
                        }
                    }
                    last[other] = at;
                    seenLow[other] |= other.CurrentHeight < Walker.CrouchHeight + 0.05f;
                    spread[other] = new Vector2(Mathf.Min(spread[other].x, at.x), Mathf.Max(spread[other].y, at.x));
                }
            }

            var problems = new List<string>();
            // Proves that the connection really was bad.
            if (!host && link.Doubt is { } doubt) problems.Add(doubt);
            if (others.Append(me).Where(w => w != null).Select(w => w.Seat).OrderBy(s => s).SequenceEqual(Enumerable.Range(0, Players)) == false) problems.Add("two players have the same seat");
            if (jumps > 0) problems.Add($"{jumps} jumps");
            foreach (var other in others)
            {
                if (other == null) problems.Add("a player disappeared");
                else if (Vector3.Distance(other.transform.position, StopPlace(other)) > 0.15f) problems.Add($"player {other.OwnerId} stopped at {other.transform.position}, not {StopPlace(other)}");
                else if (spread[other].y - spread[other].x < 5f) problems.Add($"player {other.OwnerId} hardly moved");
                else if (!seenLow[other]) problems.Add($"player {other.OwnerId} never crouched");
            }
            Report = $"{others.Count} others seen, worst step {worst * 100f:F0} cm too long, ping {session.Ping} ms, longest frame {longestFrame * 1000f:F0} ms";
            if (!host) Report += $", {link.Dropped} of {link.Passed + link.Dropped} messages lost, link stalled {link.LongestStallMs} ms";
            if (problems.Count > 0) Problem = string.Join("; ", problems) + "; " + Report;
            // The windows are up to a second apart, so stay until the slowest one has finished.
            yield return new WaitForSecondsRealtime(3f);
            session.Leave();
        }

        private static Vector3 StopPlace(Walker w) => new Vector3(2f + w.OwnerId * 1.5f, 0f, TrainPlan.CorridorWidth / 2);

        /// <summary>Up and down the corridor, then crouch and stop at a place that everyone knows.</summary>
        private static WalkInput Along(Walker me, float seconds)
        {
            var goal = StopPlace(me);
            var running = seconds < RunSeconds;
            if (running) goal.x = Mathf.Repeat(seconds, 4f) < 2f ? 9.5f : 1.5f;
            var input = Autopilot.Towards(me, goal.x, goal.z);
            input.Run &= running;
            input.Crouch = !running;
            return input;
        }
    }
}
