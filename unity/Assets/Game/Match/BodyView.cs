using System.Collections.Generic;
using System.Linq;
using NotMyBag.Client;
using UnityEngine;
using UnityEngine.Scripting;

namespace NotMyBag.Match
{
    /// <summary>Tells each body what its person does, only from what this window has been told of everybody.</summary>
    [StartsWithGame, Preserve]
    public sealed class BodyView : MonoBehaviour
    {
        // On the bench, in front of the middle, so that the hands reach the table.
        private const float Forward = 0.03f, ConvictedSeconds = 4f, MostTurn = 58f;

        private static readonly List<int> NoSeats = new List<int>();
        private static readonly Box Bench = FurnitureList.All.First(p => p.Model == "trial_bench").Box;

        /// <summary>Where people sit on trial, across the carriage.</summary>
        public static float BenchZ => (Bench.Z0 + Bench.Z1) / 2f - Forward;

        /// <summary>Who still hangs their head after the last verdict, or None. The same for people and for stand-ins. The verdict of the last trial comes together with the replay.</summary>
        public static int Bowed => PlayerLink.View is var view && view.Phase == Phase.Braked && view.Verdicts.Count > 0 && Moments.Current.SinceVerdict < ConvictedSeconds
            ? view.Verdicts[view.Verdicts.Count - 1].Convicted : PlayerView.None;

        private void Update()
        {
            var view = PlayerLink.View;
            var seated = view.Phase == Phase.Braked || view.Phase == Phase.Final ? TrialView.Seats() : NoSeats;
            var bowed = Bowed;
            foreach (var walker in Walker.All)
            {
                var body = Body.Of(walker);
                if (body == null) continue;
                var seat = walker.Seat;
                var person = seat < view.People.Count ? view.People[seat] : new PlayerView.Person { InHand = PlayerView.None, AtBag = PlayerView.None, GaveTo = PlayerView.None };
                var trial = seated.Contains(seat);
                // Whoever takes something puts out their hands too. Everybody has been told of both.
                var giver = view.People.FindIndex(p => p.GaveTo == seat);
                var other = person.GaveTo >= 0 ? person.GaveTo : giver;
                body.State = new PuppetState
                {
                    AtBag = person.AtBag >= 0, HasLarge = ItemKinds.IsLarge(person.InHand), HasSmall = ItemKinds.IsSmall(person.InHand), HasTray = person.HasTray && person.InHand < 0, IsServing = person.IsServing, Gives = other >= 0,
                    Sits = trial && bowed != seat, IsConvicted = trial && bowed == seat, Hands = (PuppetHands)person.Gesture, Pitch = person.Pitch, Stains = (int)person.Stains,
                    Facing = person.AtBag >= 0 ? PlaceOfBag(view, person.AtBag) : other >= 0 ? PlaceOf(other) : null,
                    Yaw = trial ? Walker.FacingCamera : (float?)null, Look = trial && bowed != seat ? Mathf.Clamp(TrialView.LookOf(seat) + TurnOf(view, walker), -MostTurn, MostTurn) : 0f
                };
                body.Seat = trial ? TrialView.OnBench(seat) : (Vector3?)null;
            }
        }

        /// <summary>How far somebody on trial turns their head from the camera. Only while people talk: during the vote it would follow the mouse to a name, and votes are secret.</summary>
        private static float TurnOf(PlayerView view, Walker walker)
        {
            var turn = Mathf.DeltaAngle(Walker.FacingCamera, walker.transform.eulerAngles.y);
            // More than that is where they looked before the brake, on its way over a slow network.
            return view.Stage == Stage.Discussion && Mathf.Abs(turn) < TrialView.HeadTurn + 1f ? turn : 0f;
        }

        private static Vector3? PlaceOfBag(PlayerView view, int bag)
        {
            if (bag >= view.Bags.Count || view.Bags[bag].Room < 0) return null;
            var (x, z) = TrainPlan.BagPlace(view.Bags[bag].Room, view.Bags[bag].Place);
            return new Vector3(x, 0f, z);
        }

        private static Vector3? PlaceOf(int seat) => Walker.All.FirstOrDefault(w => w.Seat == seat) is { } walker ? walker.transform.position : (Vector3?)null;
    }
}
