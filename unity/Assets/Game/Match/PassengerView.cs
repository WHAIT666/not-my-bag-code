using System.Collections.Generic;
using System.Linq;
using NotMyBag.Client;
using NotMyBag.Rules;
using UnityEngine;
using UnityEngine.Scripting;

namespace NotMyBag.Match
{
    /// <summary>The bodies of the stand-ins while the train runs. On trial they sit, and TrialView draws them.</summary>
    [StartsWithGame, Preserve]
    public sealed class PassengerView : MonoBehaviour
    {
        private const float Smooth = 12f, Jump = 1.5f, TurnPerSecond = 480f;

        private sealed class Body
        {
            public Transform Place;
            public Puppet Puppet;
            public Vector3 Last;
        }

        private static readonly Dictionary<int, Body> Bodies = new Dictionary<int, Body>();

        /// <summary>Where somebody is drawn, whether a person or a stand-in. Null when nobody sits there.</summary>
        public static Vector3? At(int seat)
        {
            var walker = Walker.All.Find(w => w.Seat == seat);
            if (walker != null) return walker.transform.position;
            return Bodies.TryGetValue(seat, out var body) ? body.Place.position : (Vector3?)null;
        }

        /// <summary>A bone of a stand-in, to hang from it what it holds. Null when none is drawn in that seat.</summary>
        public static Transform Bone(int seat, string name) => Bodies.TryGetValue(seat, out var body) ? body.Puppet.Bone(name) : null;

        private void OnDestroy() => Bodies.Clear();

        private void Update()
        {
            var view = PlayerLink.View;
            var shown = view.Phase == Phase.Boarding || view.Phase == Phase.Journey;
            foreach (var gone in Bodies.Keys.Where(s => !shown || !view.Passengers.Any(p => p.Seat == s)).ToList())
            {
                Destroy(Bodies[gone].Place.gameObject);
                Bodies.Remove(gone);
            }
            if (!shown) return;
            foreach (var passenger in view.Passengers)
            {
                var goal = new Vector3(passenger.X / 100f, 0f, passenger.Z / 100f);
                if (!Bodies.TryGetValue(passenger.Seat, out var body)) body = Bodies[passenger.Seat] = Make(passenger.Seat, goal, passenger.Yaw);
                // The host tells it 30 times a second.
                var away = (goal - body.Place.position).magnitude;
                body.Place.position = away > Jump ? goal : Vector3.Lerp(body.Place.position, goal, 1f - Mathf.Exp(-Smooth * Time.deltaTime));
                body.Place.rotation = Quaternion.RotateTowards(body.Place.rotation, Quaternion.Euler(0f, passenger.Yaw, 0f), TurnPerSecond * Time.deltaTime);
                var velocity = away > Jump ? Vector3.zero : (body.Place.position - body.Last) / Mathf.Max(0.001f, Time.deltaTime);
                body.Last = body.Place.position;
                body.Puppet.Shown = !Puppet.IsInTheWay(body.Place.position);
                // Only what everybody is told of everybody.
                var person = passenger.Seat < view.People.Count ? view.People[passenger.Seat] : new PlayerView.Person { InHand = PlayerView.None, AtBag = PlayerView.None, GaveTo = PlayerView.None };
                body.Puppet.Show(new PuppetState
                {
                    Velocity = velocity, AtBag = person.AtBag >= 0, HasLarge = ItemKinds.IsLarge(person.InHand), HasSmall = ItemKinds.IsSmall(person.InHand), HasTray = person.HasTray && person.InHand < 0, IsServing = person.IsServing,
                    Hands = (PuppetHands)person.Gesture, Pitch = person.Pitch, Stains = (int)person.Stains
                }, Time.deltaTime);
            }
        }

        private static Body Make(int seat, Vector3 at, float yaw)
        {
            var place = new GameObject("Stand-in").transform;
            place.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            var puppet = Puppet.Create(Puppet.Passengers[Client.Body.CharacterOf(seat)], place, seat);
            var lights = FindAnyObjectByType<Lights>();
            foreach (var part in place.GetComponentsInChildren<Renderer>(true)) lights.Follow(part);
            return new Body { Place = place, Puppet = puppet, Last = at };
        }
    }
}
