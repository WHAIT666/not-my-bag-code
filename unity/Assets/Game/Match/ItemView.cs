using System.Collections.Generic;
using System.Linq;
using NotMyBag.Client;
using NotMyBag.Rules;
using UnityEngine;
using UnityEngine.Scripting;

namespace NotMyBag.Match
{
    /// <summary>Draws what items and people give away: the smoke of a smell, lamps that shake, and the item on trial. It also keeps the noises of the last moment for the screens.</summary>
    [StartsWithGame, Preserve]
    public sealed class ItemView : MonoBehaviour
    {
        private const float NoiseSeconds = 1.5f, SmellFrom = 1.26f, StandHigh = 0.045f, BesideTheMiddle = 0.44f;

        private static readonly Color Smell = new Color(0.62f, 0.66f, 0.34f, 0.6f);
        private static readonly Vector4 SmellSize = new Vector4(1.0f, 0.04f, 0.19f, 0.075f);
        private static readonly Vector3 SmellInMyView = new Vector3(0.62f, -0.75f, 1.1f);
        private static readonly Box Table = FurnitureList.All.First(p => p.Model == "trial_table").Box;

        private readonly Dictionary<int, GameObject> _clouds = new Dictionary<int, GameObject>();       // by seat
        private readonly List<(PlayerView.Sound Sound, float At)> _heard = new List<(PlayerView.Sound, float)>();
        private Train _train;
        private int _deal, _lastSound;
        private GameObject _judged;
        private int _judgedKind = PlayerView.None;

        public static ItemView Current { get; private set; }
        /// <summary>Noises of the last moment.</summary>
        public IEnumerable<PlayerView.Sound> Heard => _heard.Select(h => h.Sound);

        private void Awake() => Current = this;
        private void Start() => _train = FindAnyObjectByType<Train>();

        private void Update()
        {
            var view = PlayerLink.View;
            if (_deal != view.Deal) (_deal, _lastSound) = (view.Deal, 0);
            foreach (var sound in view.Sounds.Where(s => s.Id > _lastSound))
            {
                _lastSound = sound.Id;
                _heard.Add((sound, Time.unscaledTime));
                if (sound.Kind == NoiseKind.Item) ItemMotion.Heard("clock");
                else if (sound.Kind == NoiseKind.Alarm) ItemMotion.Heard("alarm");
            }
            _heard.RemoveAll(h => Time.unscaledTime - h.At > NoiseSeconds);

            for (var room = 0; room < TrainPlan.Rooms.Count; room++) _train.SetUnrest(room, view.Lamps.Where(l => l.Room == room).Sum(l => l.Points));
            for (var seat = 0; seat < Limits.MaxSeats; seat++)
            {
                var person = seat < view.People.Count ? view.People[seat] : default;
                Reek(seat, PassengerView.At(seat), person.Smells);
            }
            Judge(view.Phase == Phase.Braked && view.Stage != Stage.Replay ? view.TrialKind : PlayerView.None);
        }

        /// <summary>Smoke from the coat up, whatever hides the item. It stays a little behind whoever walks.</summary>
        private void Reek(int seat, Vector3? person, bool smells)
        {
            var wanted = smells && person.HasValue;
            _clouds.TryGetValue(seat, out var cloud);
            if (cloud != null && cloud.activeSelf != wanted) cloud.SetActive(wanted);
            if (!wanted) return;
            // The player of this window would have it in their eyes, and sees it rise beside them.
            var at = Walker.Mine != null && Walker.Mine.Seat == seat && Walker.Watching == null ? Camera.main.transform.TransformPoint(SmellInMyView) : person.Value + Vector3.up * SmellFrom;
            if (cloud == null) (cloud = _clouds[seat] = Wisps.Make("Smell", _train.Lights, Smell, SmellSize)).transform.position = at;
            cloud.transform.position = (cloud.transform.position - at).sqrMagnitude > 4f ? at : Vector3.Lerp(cloud.transform.position, at, 1f - Mathf.Exp(-9f * Time.deltaTime));
        }

        /// <summary>The item that they talk about, on the table, for all to see.</summary>
        private void Judge(int kind)
        {
            if (_judgedKind == kind) return;
            _judgedKind = kind;
            if (_judged != null) Destroy(_judged);
            if (kind == PlayerView.None) return;
            _judged = new GameObject("Judged");
            // With an odd number of people one sits in the middle, and the item would hide the face and the hands that everybody has to see.
            var aside = PlayerLink.View.Bags.Count(b => b.Room >= 0) % 2 == 1 ? BesideTheMiddle : 0f;
            _judged.transform.SetPositionAndRotation(new Vector3((Table.X0 + Table.X1) / 2f + aside, Table.Y1, Table.Z0 + 0.2f), Quaternion.Euler(0f, 180f, 0f));
            var id = ItemKinds.All[kind].Id;
            var stand = ItemModels.Make("Service/evidence_stand", _train.Lights);
            var on = 0f;
            if (stand != null)
            {
                stand.transform.SetParent(_judged.transform, false);
                foreach (Transform part in stand.transform) if (part.name.StartsWith("for_")) part.gameObject.SetActive(part.name == "for_" + id);
                on = StandHigh;
            }
            // The lantern is on the accused, and the item would be a dark shape in front of them.
            var lamp = new GameObject("Lamp").AddComponent<Light>();
            lamp.transform.SetParent(_judged.transform, false);
            lamp.transform.localPosition = new Vector3(0.35f, 1.15f, 0.95f);
            lamp.transform.LookAt(_judged.transform.position + Vector3.up * 0.22f);
            (lamp.type, lamp.spotAngle, lamp.innerSpotAngle, lamp.range, lamp.intensity, lamp.color, lamp.shadows) = (LightType.Spot, 34f, 14f, 2.6f, 5f, new Color(1f, 0.86f, 0.68f), LightShadows.None);
            Lights.Only(lamp, TrainPlan.Restaurant);
            var item = ItemModels.Item(kind, _train);
            item.transform.SetParent(_judged.transform, false);
            item.transform.localPosition = Vector3.up * (on + _judged.transform.position.y - ItemModels.BoundsOf(item).min.y);
        }
    }
}
