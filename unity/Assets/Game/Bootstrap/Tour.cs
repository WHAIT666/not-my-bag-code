using System;
using System.Collections;
using NotMyBag.Client;
using NotMyBag.Host;
using NotMyBag.Match;
using NotMyBag.Net;
using UnityEngine;

namespace NotMyBag.Bootstrap
{
    /// <summary>Plays by itself with a smooth camera, to be filmed by tools/clip.ps1. Then it closes the game.</summary>
    public sealed partial class Tour : MonoBehaviour
    {
        private const float TurnSeconds = 0.35f;

        private float _yaw, _pitch, _yawSpeed, _pitchSpeed;
        private float? _lookYaw;
        private float _lookPitch;
        private Vector2 _goal;
        private FilmSound _sound;

        private static Walker Me => Walker.Mine;
        private static PlayerView View => PlayerLink.View;

        /// <summary>The empty train, without words on the picture.</summary>
        public IEnumerator Walk()
        {
            yield return Begin();
            var a = TrainPlan.CorridorWidth / 2;
            Me.PlaceAt(0.5f, a, 90f, 0f);
            _yaw = 90f;
            _goal = new Vector2(0.5f, a);
            Look(90f, 0f);
            Mark();
            yield return new WaitForSeconds(2f);
            yield return GoTo(6f, a);
            Look(150f, 0f);     // out of the window
            yield return new WaitForSeconds(2.5f);
            yield return GoTo(TrainPlan.Length - 2f, a);
            foreach (var room in new[] { TrainPlan.Bunks, TrainPlan.MailRoom, TrainPlan.Luggage, TrainPlan.Restaurant, TrainPlan.Cabin3, TrainPlan.Cabin2, TrainPlan.Cabin1 })
                yield return GoTo(TrainPlan.Rooms[room].CentreX, TrainPlan.Rooms[room].CentreZ);
            Look(0f, 0f);
            yield return new WaitForSeconds(3f);
            Application.Quit();
        }

        /// <summary>At the windows: a journey in each kind of weather, and an arrival.</summary>
        public IEnumerator Outside()
        {
            yield return Begin();
            GetComponent<RoundView>().enabled = false;
            var last = TrainPlan.Rooms[TrainPlan.CorridorC];
            Me.PlaceAt(last.X1 - 0.6f, 1f, 90f, 0f);
            Me.Driver = null;
            var outside = GetComponent<Client.Outside>();
            var (room, hall) = (TrainPlan.Rooms[TrainPlan.Cabin1], TrainPlan.Rooms[TrainPlan.Restaurant]);
            var cabin = Seen(new Vector3(room.CentreX - 0.5f, 1.55f, room.Z1 - 1f), new Vector3(room.CentreX + 0.25f, 1.56f, room.Z1 + 1.5f));
            var corridor = Seen(new Vector3(4.6f, 1.6f, 1.4f), new Vector3(5.9f, 1.4f, -1.2f));
            const int night = 5;
            Mark();
            for (var station = 1; station <= 5; station++)
            {
                outside.Go(night, station);
                // Long enough to see the village or the river.
                foreach (var place in new[] { cabin, corridor, cabin })
                {
                    Walker.Watching = place;
                    yield return new WaitForSeconds(station < 5 ? 5f : 6f);
                }
            }
            Walker.Watching = Seen(new Vector3(hall.CentreX, 1.6f, hall.Z0 + 0.6f), new Vector3(hall.CentreX, 1.55f, hall.Z1));
            outside.Still = true;
            yield return new WaitForSeconds(14f);
            outside.Still = false;
            yield return new WaitForSeconds(6f);
            Application.Quit();

            static Pose Seen(Vector3 eye, Vector3 look) => new Pose(eye, Quaternion.LookRotation(look - eye));
        }

        /// <summary>The menu, for as long as its picture needs to be read.</summary>
        public IEnumerator Menu()
        {
            yield return Listen();
            yield return new WaitForSeconds(1f);
            Mark();
            yield return new WaitForSeconds(14f);
            Application.Quit();
        }

        /// <summary>What the game is about: the hen goes into the bag of somebody else, and they answer for it.</summary>
        public IEnumerator Story() => Round("chicken");

        /// <summary>A whole round: hides the item in another bag, watches the inspector's bag until the brake, votes, and sees the truth.</summary>
        public IEnumerator Round(string item = null)
        {
            yield return Begin();
            Walker.HasMouse = true;
            // The words need it, but the person at this PC keeps their mouse.
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            // Dealt again until the film has the item that it is about.
            for (var deal = 0; deal < 500 && (deal == 0 || (item != null && ItemKinds.All[View.MyItem].Id != item)); deal++)
            {
                var before = View.Deal;
                GetComponent<TableHost>().StartMatch();
                yield return Until(() => View.Phase == Phase.Boarding && View.Deal != before && View.MyItem >= 0, 5f);
            }
            Mark();
            yield return null;
            _yaw = 0f;
            _pitch = 30f;
            _goal = new Vector2(Me.transform.position.x, Me.transform.position.z);
            Look(0f, 30f);
            yield return Until(() => View.Phase == Phase.Journey, 15f);
            yield return Open(0);
            PlayerLink.Mine.Request(Ask.Take, View.MyItem);
            yield return new WaitForSeconds(1.5f);
            PlayerLink.Mine.Request(Ask.CloseBag);
            yield return GoToBag(1);
            yield return Open(1);
            PlayerLink.Mine.Request(Ask.Put);
            yield return new WaitForSeconds(1.5f);
            PlayerLink.Mine.Request(Ask.CloseBag);
            yield return GoTo(5.5f, TrainPlan.CorridorWidth / 2);
            Look(160f, 0f);
            yield return Until(() => View.NoticeBag >= 0, 40f);
            yield return new WaitForSeconds(2f);
            yield return GoToBag(View.NoticeBag);
            yield return Until(() => View.IsSealed, 20f);
            yield return new WaitForSeconds(4f);
            yield return GoTo(5.5f, TrainPlan.CorridorWidth / 2);
            Look(120f, 0f);
            yield return Until(() => View.IsDark, 60f);
            yield return Until(() => View.Phase == Phase.Braked, 60f);
            _yaw = 180f;
            Look(180f, 0f);
            yield return Until(() => View.Stage != Stage.Opening, 10f);
            for (var trial = 0; trial < View.Trials; trial++)
            {
                yield return Until(() => View.Stage == Stage.Voting && View.Trial == trial, 30f);
                yield return new WaitForSeconds(1.5f);
                PlayerLink.Mine.Request(Ask.Vote, View.Accused == 0 ? 1 : View.Accused);
            }
            // tools/clip.ps1 reads it, to know whether this take tells the story.
            var mine = View.MyItem;
            var verdict = View.Verdicts.FindIndex(v => v.Kind == mine);
            Debug.Log($"[film] my item was {(verdict < 0 ? "never found" : View.Verdicts[verdict].Convicted == Me.Seat ? "mine to pay" : View.Verdicts[verdict].Convicted < 0 ? "found, and nobody paid" : "paid by somebody else")}");
            yield return Until(() => View.Phase == Phase.Boarding, 40f);
            (_yaw, _pitch) = (0f, 30f);
            Look(0f, 30f);
            yield return new WaitForSeconds(5f);
            Application.Quit();
        }

        private IEnumerator Listen()
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-filmSound") < 0) yield break;
            _sound = gameObject.AddComponent<FilmSound>();
            yield return Until(() => _sound.IsReady, 30f);
            _sound.Begin();
        }

        private void Mark()
        {
            if (_sound != null) _sound.Flash();
        }

        private IEnumerator Begin()
        {
            yield return Listen();
            GetComponent<Session>().Host(false, 6);
            yield return Until(() => Me != null && Me.Seat >= 0, 20f);
            Me.Driver = Steer;
        }

        private WalkInput Steer()
        {
            var to = Autopilot.Towards(Me, _goal.x, _goal.y, false);
            var walking = to.Move != Vector2.zero;
            _yaw = Mathf.SmoothDampAngle(_yaw, _lookYaw ?? (walking ? to.Yaw : _yaw), ref _yawSpeed, TurnSeconds);
            _pitch = Mathf.SmoothDampAngle(_pitch, _lookPitch, ref _pitchSpeed, TurnSeconds);
            // The feet follow the way, whatever the eyes do.
            var turn = (to.Yaw - _yaw) * Mathf.Deg2Rad;
            return new WalkInput { Yaw = _yaw, Pitch = _pitch, Move = walking ? new Vector2(Mathf.Sin(turn), Mathf.Cos(turn)) : Vector2.zero };
        }

        private void Look(float yaw, float pitch) => (_lookYaw, _lookPitch) = (yaw, pitch);

        private IEnumerator GoTo(float x, float z)
        {
            (x, z) = Paths.FreeNear(x, z);
            (_lookYaw, _lookPitch, _goal) = (null, 0f, new Vector2(x, z));
            yield return Until(() => new Vector2(Me.transform.position.x - x, Me.transform.position.z - z).magnitude < 0.12f, 20f);
        }

        private IEnumerator GoToBag(int bag)
        {
            var (x, z) = TrainPlan.BagPlace(View.Bags[bag].Room, View.Bags[bag].Place);
            yield return GoTo(x, z - 0.95f);
            Look(0f, 32f);
            yield return new WaitForSeconds(0.8f);
        }

        private static IEnumerator Open(int bag)
        {
            PlayerLink.Mine.Request(Ask.OpenBag, bag);
            yield return Until(() => View.IsBagOpen, 4f);
            yield return new WaitForSeconds(1.2f);
        }

        private static IEnumerator Until(Func<bool> done, float seconds)
        {
            var end = Time.time + seconds;
            while (!done() && Time.time < end) yield return null;
        }
    }
}
