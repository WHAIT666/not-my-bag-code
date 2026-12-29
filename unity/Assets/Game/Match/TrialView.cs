using System.Collections.Generic;
using System.Linq;
using NotMyBag.Client;
using NotMyBag.Net;
using UnityEngine;
using UnityEngine.Scripting;

namespace NotMyBag.Match
{
    /// <summary>After the brake: lines everybody up in the restaurant in front of a still camera, and takes the votes that come from the keys. The screens say the rest.</summary>
    [StartsWithGame, Preserve]
    public sealed class TrialView : MonoBehaviour
    {
        private const float Apart = 1.05f, FromWindow = 0.55f, FromCorridor = 0.15f, EyeHeight = 1.6f, NameWidth = 0.8f;
        private const float BehindBench = 5.22f, InspectorSpeed = 1.5f;
        /// <summary>Degrees to each side.</summary>
        public const float HeadTurn = 40f;
        // While people talk the camera comes this much closer, and a little to the side of the accused. More would push names and hands out of the picture.
        private const float Closer = 0.13f, Aside = 0.05f, BackSeconds = 1.2f;
        // Looks down on the table, so that hands and the item stand above the words at the bottom of the screen.
        private const float LookDown = 9.5f;

        private readonly List<GameObject> _dolls = new List<GameObject>();
        private readonly List<(int Seat, Puppet Puppet)> _passengers = new List<(int, Puppet)>();
        private Transform _inspector;
        private Puppet _inspectorPuppet;
        private IHost _host;
        private Light _torch;
        private int _shown = -1;
        private float _closer, _aside;

        private static PlayerView View => PlayerLink.View;
        private static bool IsOn => Walker.Mine != null && (View.Phase == Phase.Braked || View.Phase == Phase.Final);
        public static TrialView Current { get; private set; }
        /// <summary>Whoever practises without enough people need not wait.</summary>
        public bool CanSkip => _host.IsHosting && View.Phase == Phase.Braked && Walker.All.Count < RoomLink.Now.Rules.FewestPlayers;

        private void Awake() => Current = this;

        private void Start()
        {
            _host = GetComponent<IHost>();
            _torch = new GameObject("Torch").AddComponent<Light>();
            _torch.type = LightType.Spot;
            (_torch.range, _torch.intensity, _torch.spotAngle, _torch.enabled) = (8f, 12f, 24f, false);
            Lights.Only(_torch, TrainPlan.Restaurant);
        }

        private void Update()
        {
            if (IsOn && _shown != View.Deal) Gather();
            else if (!IsOn && _shown >= 0) Scatter();

            _torch.enabled = IsOn && View.Accused >= 0;
            if (!IsOn) return;
            Approach();
            Camera.main.fieldOfView = WideEnough();
            Move();
            if (_torch.enabled)
            {
                _torch.transform.position = Camera.main.transform.position + Vector3.up * 0.8f;
                _torch.transform.LookAt(Spot(View.Accused) + Vector3.up * 1.2f);
            }
            if (!Walker.HasMouse || !Application.isFocused || Controls.Taken) return;
            if (CanSkip && Controls.Pressed(Act.Ticket)) _host.Skip();
            if (View.Stage == Stage.Voting || View.Stage == Stage.Guessing) Vote(Controls.Digit - 1);
        }

        /// <summary>For the seat of a person. Nobody votes for themselves.</summary>
        public static void Vote(int seat)
        {
            if (Seats().Contains(seat) && seat != Walker.Mine.Seat) PlayerLink.Mine.Request(Ask.Vote, seat);
        }

        private void Gather()
        {
            Scatter();
            _shown = View.Deal;
            if (View.Stage == Stage.Opening) Effects.Brake();
            var room = TrainPlan.Rooms[TrainPlan.Restaurant];
            (_closer, _aside) = (0f, 0f);
            Approach();
            foreach (var seat in Seats())
            {
                var at = Spot(seat);
                if (seat == Walker.Mine.Seat) Walker.Mine.PlaceAt(at.x, at.z, 180f, 0f);
                else if (!Walker.All.Any(w => w.Seat == seat))
                {
                    var place = NewPlace("Passenger", OnBench(seat));
                    var passenger = Puppet.Create(Puppet.Passengers[Body.CharacterOf(seat)], place, seat);
                    passenger.Show(new PuppetState { Sits = true }, 1f);
                    Lights.Put(place.gameObject, TrainPlan.Restaurant);
                    _passengers.Add((seat, passenger));
                }
            }
            // He is there when the light comes back, and nobody sees him arrive.
            _inspector = NewPlace("Inspector", new Vector3(room.CentreX, 0f, BehindBench));
            _inspectorPuppet = Puppet.Create(Puppet.Inspector, _inspector, scale: Puppet.InspectorScale);
            _inspectorPuppet.Show(new PuppetState { HasLantern = true }, 1f);
            Lights.Put(_inspector.gameObject, TrainPlan.Restaurant);
        }

        private Transform NewPlace(string label, Vector3 at)
        {
            var place = new GameObject(label);
            place.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, 180f, 0f));
            _dolls.Add(place);
            return place.transform;
        }

        private void Move()
        {
            var convicted = BodyView.Bowed;
            foreach (var (seat, passenger) in _passengers)
            {
                var stains = seat < View.People.Count ? (int)View.People[seat].Stains : 0;
                passenger.Show(new PuppetState { Sits = seat != convicted, IsConvicted = seat == convicted, Look = seat == convicted ? 0f : LookOf(seat), Stains = stains }, Time.deltaTime);
            }
            // Behind whoever is accused, with the lantern over them.
            var from = _inspector.position;
            var goal = View.Accused >= 0 ? Spot(View.Accused).x : from.x;
            _inspector.position = new Vector3(Mathf.MoveTowards(from.x, goal, InspectorSpeed * Time.deltaTime), from.y, from.z);
            _inspectorPuppet.Show(new PuppetState { HasLantern = true, Velocity = (_inspector.position - from) / Mathf.Max(0.001f, Time.deltaTime) }, Time.deltaTime);
        }

        // The same for everybody, whatever they chose for walking: the words have their places around this picture.
        private const float FieldOfView = 70f;

        /// <summary>Very slowly towards the accused while people talk, and back for the vote.</summary>
        private void Approach()
        {
            var talk = View.Stage == Stage.Discussion && View.Accused >= 0;
            _closer = Mathf.MoveTowards(_closer, talk ? 1f : 0f, Time.deltaTime / (talk ? RoomLink.Now.Rules.DiscussionMs / 1000f : BackSeconds));
            var room = TrainPlan.Rooms[TrainPlan.Restaurant];
            if (talk) _aside = Mathf.Clamp(Spot(View.Accused).x - room.CentreX, -1f, 1f) * Aside;
            var part = Mathf.SmoothStep(0f, 1f, _closer);
            Walker.Watching = new Pose(new Vector3(room.CentreX + _aside * part, EyeHeight, room.Z0 + FromCorridor + Closer * part), Quaternion.Euler(LookDown, 0f, 0f));
            Walker.HeadTurn = View.Stage == Stage.Discussion ? HeadTurn : 0f;
        }

        // On a narrow screen, such as 16:10, the ends of a full line and their names would be cut off. A full line keeps its ends in place when the camera comes closer.
        private static float WideEnough()
        {
            var side = (Seats().Count - 1) / 2f * Apart + NameWidth / 2f;
            var away = BodyView.BenchZ - Walker.Watching.Value.position.z;
            return Mathf.Max(FieldOfView, 2f * Mathf.Rad2Deg * Mathf.Atan(side / away / Camera.main.aspect));
        }

        private void Scatter()
        {
            Effects.Cut();
            _shown = -1;
            Camera.main.fieldOfView = Settings.Now.FieldOfView;
            Walker.Watching = null;
            foreach (var doll in _dolls) Destroy(doll);
            _dolls.Clear();
            _passengers.Clear();
            _inspector = null;
        }

        /// <summary>The seats that play this station.</summary>
        public static List<int> Seats() => Enumerable.Range(0, View.Bags.Count).Where(s => View.Bags[s].Room >= 0).ToList();

        /// <summary>Everybody faces the table, and looks at the camera: how far that turns their head, in degrees.</summary>
        public static float LookOf(int seat)
        {
            var way = Walker.Watching.HasValue ? Walker.Watching.Value.position - OnBench(seat) : Vector3.back;
            return Mathf.Clamp(Vector3.SignedAngle(Vector3.back, new Vector3(way.x, 0f, way.z), Vector3.up), -HeadTurn, HeadTurn);
        }

        public static Vector3 OnBench(int seat) => new Vector3(Spot(seat).x, 0f, BodyView.BenchZ);

        /// <summary>The middle of a person at the table, to put their name below.</summary>
        public static Vector3 Seated(int seat) => OnBench(seat) + Vector3.up;

        private static Vector3 Spot(int seat)
        {
            var seats = Seats();
            var room = TrainPlan.Rooms[TrainPlan.Restaurant];
            return new Vector3(room.CentreX + (seats.IndexOf(seat) - (seats.Count - 1) / 2f) * Apart, 0f, room.Z1 - FromWindow);
        }
    }
}
