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
    /// <summary>Doors and bags in the real train: alone with a keyboard made of software, and four windows over a bad connection.</summary>
    [Check("checkTable", "doors and bags")]
    [Check("checkTableHost", "four at the bags")]
    [Check("checkTableJoin", "four at the bags")]
    [Preserve]
    public sealed class TableCheck : MonoBehaviour, ICheck
    {
        private const int CabinDoor = 0, LastDoor = 9;

        private Keyboard _keys;

        public string Problem { get; private set; }
        public string Report { get; private set; } = "";

        private static Walker Me => Walker.Mine;
        private static PlayerView View => PlayerLink.View;

        public IEnumerator Run(string argument) => argument == "checkTable" ? Alone() : Four(argument.EndsWith("Host"));

        private IEnumerator Alone()
        {
            GetComponent<TableHost>().DealAtOnce = true;
            // As if another copy of the game were still open: this one must not end up in there.
            using var other = new System.Net.Sockets.UdpClient(Session.LocalPort);
            GetComponent<Session>().HostAlone();
            yield return Until(() => Me != null && View.Bags.Count == 4, "the bags were not dealt");
            if (Problem != null) yield break;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            _keys = InputSystem.AddDevice<Keyboard>();
            Walker.HasMouse = true;

            // My item out of my bag and back, and then into somebody else's bag.
            var mine = View.MyItem;
            var large = ItemKinds.All[mine].Size == ItemSize.Large;
            yield return GoToBag(0);
            yield return Press(Key.E);
            yield return Until(() => View.IsBagOpen, "E did not open the bag");
            if (Problem == null && !View.Contents.SequenceEqual(new[] { mine })) Fail($"the bag holds {string.Join(",", View.Contents)} instead of {mine}");
            yield return Press(Key.Digit1);
            yield return Until(() => View.Carried == mine && View.Contents.Count == 0, "1 did not take the item");
            if (Problem == null && View.People[0].InHand != (large ? mine : PlayerView.None)) Fail("the wrong thing is in the hand");
            yield return Press(Key.Q);
            yield return Until(() => View.Carried == PlayerView.None && View.Contents.Count == 1, "Q did not put it back");
            yield return Press(Key.Digit1);
            yield return Press(Key.E);
            yield return Until(() => View.MyBagInUse == PlayerView.None && View.Carried == mine, "E did not close the bag");
            yield return GoToBag(1);
            yield return Press(Key.E);
            yield return Until(() => View.IsBagOpen, "the second bag did not open");
            yield return Press(Key.Q);
            yield return Until(() => View.Contents.Count == 2, "the item did not go into the second bag");
            Me.Driver = () => new WalkInput { Yaw = 180f, Move = Vector2.up };
            yield return new WaitForSeconds(0.4f);
            if (Problem == null && View.MyBagInUse != PlayerView.None) Fail("walking did not close the bag");

            yield return Door();
            yield return Counter();
            InputSystem.RemoveDevice(_keys);
            GetComponent<Session>().Leave();
            Report = "item hidden with the keyboard, door closes, stops and lets out, tray taken and given back";
        }

        private IEnumerator Counter()
        {
            var (x, z) = TrainPlan.Counter;
            // Through the next cabin, because the last test left the door to the corridor closed.
            var (freeX, freeZ) = Paths.FreeNear(TrainPlan.Rooms[TrainPlan.Cabin2].CentreX + 0.8f, TrainPlan.Rooms[TrainPlan.Cabin2].CentreZ);
            yield return GoTo(freeX, freeZ);
            yield return GoTo(x, z + 0.6f);
            Me.Driver = () => new WalkInput { Yaw = 180f, Pitch = 20f };
            yield return null;
            yield return null;
            yield return Press(Key.E);
            yield return Until(() => View.MyTray == Tray.Soup && View.TraysLeft == 1, "E did not take a tray");
            yield return Press(Key.E);
            yield return Until(() => View.MyTray == Tray.None && View.TraysLeft == 2, "E did not give the tray back");
        }

        private IEnumerator Door()
        {
            var d = TrainPlan.Doorways[CabinDoor];
            var doors = GetComponent<Doors>();
            yield return GoTo(d.X, d.Z - 0.9f);
            var forward = new WalkInput { Yaw = 0f };
            Me.Driver = () => forward;
            // Time to turn, or E would look the old way.
            yield return null;
            yield return null;
            yield return Press(Key.E);
            yield return Until(() => doors.Blocks(CabinDoor), "E did not close the door");
            forward.Move = Vector2.up;
            yield return new WaitForSeconds(1f);
            if (Problem == null && Me.Room != TrainPlan.CorridorA) Fail("walked through a closed door");
            forward.Move = Vector2.zero;
            yield return Press(Key.E);
            yield return Until(() => !doors.Blocks(CabinDoor), "E did not open the door");
            forward.Move = Vector2.up;
            yield return new WaitForSeconds(1f);
            if (Problem == null && Me.Room != TrainPlan.Cabin1) Fail("an open door stopped the player");

            // It closes on somebody who stands in it, and lets them out.
            yield return GoTo(d.X, d.Z);
            PlayerLink.Mine.Request(Ask.Door, CabinDoor);
            yield return new WaitForSeconds(0.5f);
            if (Problem == null && doors.Blocks(CabinDoor)) Fail("the door trapped a player inside it");
            Me.Driver = () => new WalkInput { Yaw = 0f, Move = Vector2.up };
            yield return new WaitForSeconds(0.5f);
            if (Problem == null && (!doors.Blocks(CabinDoor) || Me.transform.position.z < d.Z + 0.3f)) Fail("could not leave the door that closed");
        }

        /// <summary>Player 2 hides their item in the host's bag, and player 3 watches. Nobody else may be told what was hidden.</summary>
        private IEnumerator Four(bool host)
        {
            Application.targetFrameRate = 60;
            var session = GetComponent<Session>();
            using var link = host ? null : new BadLink(75, 0.03);
            var told = new List<PlayerView>();
            PlayerLink.ViewChanged += () => told.Add(View);
            // With the first six kinds, four items always include a large one.
            GetComponent<TableHost>().Config = new RulesConfig { ItemKinds = 6 };
            if (host) session.Host(false, 6); else session.Join(false, "127.0.0.1", link.Port);
            yield return Until(() => Me != null && session.PlayersSeen == 4 && Me.Seat >= 0, "four players never met");
            if (host)
            {
                // The others need a moment to see each other.
                yield return new WaitForSeconds(1f);
                GetComponent<TableHost>().Deal();
            }
            yield return Until(() => View.Bags.Count == 4, "the bags were not dealt");
            if (Problem != null) yield break;

            var seat = Me.Seat;
            var mine = View.MyItem;
            if (seat == 1)
            {
                yield return GoToBag(1);
                yield return Request(Ask.OpenBag, 1, () => View.IsBagOpen);
                yield return Request(Ask.Take, mine, () => View.Carried == mine);
                yield return Request(Ask.CloseBag, 0, () => View.MyBagInUse == PlayerView.None);
                yield return GoToBag(0);
                yield return Request(Ask.OpenBag, 0, () => View.IsBagOpen);
                yield return Request(Ask.Put, 0, () => View.Contents.Contains(mine));
                yield return Request(Ask.CloseBag, 0, () => View.MyBagInUse == PlayerView.None);
                // Four of six kinds are in play and only three are small, so some bag has a large one to show.
                for (var bag = 0; bag < 4 && Problem == null; bag++)
                {
                    yield return GoToBag(bag);
                    yield return Request(Ask.OpenBag, bag, () => View.IsBagOpen);
                    var large = View.Contents.FindIndex(k => ItemKinds.All[k].Size == ItemSize.Large);
                    if (large >= 0)
                    {
                        var kind = View.Contents[large];
                        yield return Request(Ask.Take, kind, () => View.Carried == kind);
                        yield return Request(Ask.Put, 0, () => View.Carried == PlayerView.None);
                    }
                    yield return Request(Ask.CloseBag, 0, () => View.MyBagInUse == PlayerView.None);
                    if (large >= 0) break;
                }
                var d = TrainPlan.Doorways[LastDoor];
                yield return GoTo(d.X, d.Z - 0.6f);
                yield return Request(Ask.Door, LastDoor, () => (View.ClosedDoors >> LastDoor & 1) != 0);
                Report = "hid an item";
            }
            else
            {
                // Walls hide people, so whoever wants to know follows.
                if (seat == 2) Me.Driver = Follow;
                yield return Until(() => (View.ClosedDoors >> LastDoor & 1) != 0, "player 2 never finished", 60f);
                Me.Driver = () => new WalkInput { Yaw = Me.transform.eulerAngles.y };
            }

            if (seat == 2 && Problem == null)
            {
                var since = told.Where(v => v.Bags.Count > 0).ToList();
                var atBags = since.Select(v => v.People[1].AtBag).Where(b => b >= 0).Distinct().ToList();
                var inHand = since.Select(v => v.People[1].InHand).Where(k => k >= 0).Distinct().ToList();
                if (since.Any(v => v.MyItem != mine || v.Carried >= 0 || v.MyBagInUse >= 0 || v.IsBagOpen || v.Contents.Count > 0)) Fail("was told something secret");
                if (!atBags.Take(2).SequenceEqual(new[] { 1, 0 })) Fail($"saw player 2 at bags {string.Join(",", atBags)}");
                if (inHand.Any(k => ItemKinds.All[k].Size == ItemSize.Small)) Fail("saw a small item");
                if (inHand.Count == 0) Fail("never saw the large item");
                Report = $"{since.Count} views, saw {string.Join(", ", inHand.Select(k => ItemKinds.All[k].Id))}";
            }
            if (host && Problem == null)
            {
                yield return GoToBag(0);
                yield return Request(Ask.OpenBag, 0, () => View.IsBagOpen);
                if (Problem == null && (View.Contents.Count != 2 || !View.Contents.Contains(mine))) Fail($"my bag holds {string.Join(",", View.Contents)}");
                Report = "found the other item in my bag: " + string.Join(", ", View.Contents.Where(k => k != mine).Select(k => ItemKinds.All[k].Id));
                yield return new WaitForSecondsRealtime(3f);
            }
            Report += $", ping {session.Ping} ms";
            if (!host && link.Doubt is { } doubt) Fail(doubt);
            // The guests stay until the host has looked.
            if (!host) yield return new WaitForSecondsRealtime(4f);
            session.Leave();
        }

        private IEnumerator Request(Ask ask, int index, Func<bool> done)
        {
            if (Problem != null) yield break;
            var (frames, asked, at) = (Time.frameCount, Time.realtimeSinceStartup, Me.transform.position);
            PlayerLink.Mine.Request(ask, index);
            yield return Until(done, null);
            if (Problem != null && Problem == "") Problem = $"{ask} {index} did nothing in {Time.realtimeSinceStartup - asked:F1} s and {Time.frameCount - frames} frames; asked at {at}, now at {Me.transform.position}, moving {Me.IsMoving}, "
                + $"bag in use {View.MyBagInUse}, open {View.IsBagOpen}, phase {View.Phase}, deal {View.Deal}, bags {string.Join(" ", View.Bags.Select(b => $"{b.Room}:{b.Place}"))}";
        }

        private IEnumerator Press(Key key)
        {
            if (Problem != null) yield break;
            InputSystem.QueueStateEvent(_keys, new KeyboardState(key));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(_keys, new KeyboardState());
            yield return new WaitForSeconds(0.15f);
        }

        private WalkInput Follow()
        {
            if (Walker.All.Find(w => w.Seat == 1) is not { } other) return default;
            var at = other.transform.position;
            var room = Me.Room == other.Room && at.z > TrainPlan.CorridorWidth + 1.3f;
            return Autopilot.Towards(Me, at.x, room ? at.z - 1.2f : at.z);
        }

        private IEnumerator GoToBag(int bag)
        {
            if (Problem != null) yield break;
            var (x, z) = TrainPlan.BagPlace(View.Bags[bag].Room, View.Bags[bag].Place);
            yield return GoTo(x, z - 0.8f);
            Me.Driver = () => new WalkInput { Yaw = 0f, Pitch = 45f };
            yield return null;
            yield return null;
        }

        private IEnumerator GoTo(float x, float z)
        {
            if (Problem != null) yield break;
            Me.Driver = () => Autopilot.Towards(Me, x, z);
            yield return Until(() => Mathf.Abs(Me.transform.position.x - x) < 0.06f && Mathf.Abs(Me.transform.position.z - z) < 0.06f, $"stuck at {Me.transform.position} on the way to {x}, {z}");
            Me.Driver = () => new WalkInput { Yaw = Me.transform.eulerAngles.y };
        }

        private IEnumerator Until(Func<bool> done, string problem, float seconds = 15f)
        {
            if (Problem != null) yield break;
            var end = Time.realtimeSinceStartup + seconds;
            while (!done() && Time.realtimeSinceStartup < end) yield return null;
            if (!done()) Fail(problem);
        }

        private void Fail(string problem) => Problem ??= problem ?? "";
    }
}
