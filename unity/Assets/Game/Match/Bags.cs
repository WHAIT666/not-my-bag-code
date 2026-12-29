using System.Collections.Generic;
using System.Linq;
using NotMyBag.Client;
using NotMyBag.Net;
using NotMyBag.Rules;
using UnityEngine;
using UnityEngine.Scripting;

namespace NotMyBag.Match
{
    /// <summary>Draws the bags, in the colour and with the shape of their owner, what is in the one that this player has open, and what people hold.</summary>
    [StartsWithGame, Preserve]
    public sealed class Bags : MonoBehaviour
    {
        private const float Long = 0.7f, High = 0.3f, Deep = 0.45f, Lid = 0.06f, OpenDegrees = 75f, ShutSeconds = 0.22f, FinishSeconds = 0.12f;
        // Of the time that it takes to open: first the catches, then the lid, and then a moment with it up. The clip open_bag has the same.
        private const float LidFrom = 0.25f, LidTo = 0.92f, HandsLeave = 0.86f;
        // Inside the model: half of its length, its floor, and the middle and the length across.
        private static readonly Color Shade = new Color(0.012f, 0.008f, 0.008f);
        private const float ShadeHigh = 0.235f;
        private const float HalfInside = 0.315f, Floor = 0.024f, Middle = -0.018f, Across = 0.35f, RoomAbove = 0.42f;

        private readonly List<GameObject> _bags = new List<GameObject>();
        private readonly List<GameObject> _bodies = new List<GameObject>();     // like _bags, but one for each seat
        private readonly List<float> _fronts = new List<float>();     // degrees
        private readonly List<Transform> _lids = new List<Transform>();
        private readonly List<GameObject> _shades = new List<GameObject>();
        private readonly List<float> _open = new List<float>();     // from 0, shut, to 1
        private readonly List<GameObject[]> _chalk = new List<GameObject[]>();
        private readonly List<GameObject> _inside = new List<GameObject>();
        private readonly List<int> _insideKinds = new List<int>();
        private int _insideBag = PlayerView.None, _colours;
        private bool _wasDark;
        private readonly GameObject[] _held = new GameObject[Limits.MaxSeats];
        private readonly int[] _heldKind = Enumerable.Repeat(PlayerView.None, Limits.MaxSeats).ToArray();
        private readonly bool[] _heldByEye = new bool[Limits.MaxSeats];
        private List<PlayerView.Bag> _drawn = new List<PlayerView.Bag>();
        private Train _train;

        public static Bags Current { get; private set; }

        private void Awake() => Current = this;

        private void Start()
        {
            _train = FindAnyObjectByType<Train>();
            ItemModels.Preload();
        }

        private void Update()
        {
            var view = PlayerLink.View;
            // Somebody may still choose another colour in the room.
            var colours = 0;
            for (var i = 0; i < view.Bags.Count; i++) colours = colours * 8 + Walker.ColourOf(i);
            if (_colours != colours || !_drawn.SequenceEqual(view.Bags)) Place(view.Bags);
            Fill(view);
            _colours = colours;
            var litAgain = _wasDark && !view.IsDark;
            _wasDark = view.IsDark;
            for (var i = 0; i < _lids.Count; i++)
            {
                if (_lids[i] == null) continue;
                // Somebody whose latch is heard has it open too, and in a tunnel that is all that is told.
                var used = view.People.Any(p => p.AtBag == i) || (view.HeardAt >> i * 3 & 7) != 0 || view.Finds.Any(f => f.Bag == i);
                foreach (var mark in _chalk[i]) mark.SetActive(view.IsSealed && view.NoticeBag == i);
                // A model has its front where the box has its back, and so its lid opens to the other side.
                var open = _fronts[i] == 0f ? OpenDegrees : -OpenDegrees;
                var isFull = i == _insideBag;
                // Whoever comes around a corner, or out of a tunnel, finds the lid up or down. Nobody is told since when, so it must not look as if it had just begun.
                if (!isFull && _open[i] != (used ? 1f : 0f) && (litAgain || !MaySee(view, i))) _open[i] = used ? 1f : 0f;
                else _open[i] = Mathf.MoveTowards(_open[i], used ? 1f : 0f, Time.deltaTime / (!used ? ShutSeconds : isFull ? FinishSeconds : RoomLink.Now.Rules.OpenMs / 1000f));
                _lids[i].localRotation = Quaternion.Euler(open * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(LidFrom, LidTo, _open[i])), 0f, 0f);
                // Until the host says what is inside, and always for the others, it is dark in there. It must not look empty.
                if (_shades[i] != null) _shades[i].SetActive(_open[i] > 0f && !isFull);
                // Something alive inside: three short shakes, and then a rest.
                var shake = (view.Shaking >> i & 1) != 0 && Mathf.Repeat(Time.time + i, 5f) < 0.6f ? Mathf.Sin(Time.time * 32f) * 4f : 0f;
                _bodies[i].transform.localRotation = Quaternion.Euler(0f, _fronts[i] + shake, 0f);
            }
            // On trial the hands are flat on the table, and the item is on its stand.
            var onTrial = view.Phase == Phase.Braked || view.Phase == Phase.Final;
            for (var seat = 0; seat < _held.Length; seat++) Hold(seat, !onTrial && seat < view.People.Count ? view.People[seat].InHand : PlayerView.None);
        }

        private static bool MaySee(PlayerView view, int bag)
        {
            if (Walker.Mine == null) return false;
            var (at, (x, z)) = (Walker.Mine.transform.position, TrainPlan.BagPlace(view.Bags[bag].Room, view.Bags[bag].Place));
            return TrainPlan.MaySee(at.x, at.z, x, z, view.ClosedDoors);
        }

        private void Place(List<PlayerView.Bag> bags)
        {
            foreach (var bag in _bags) Destroy(bag);
            _bags.Clear();
            _bodies.Clear();
            _fronts.Clear();
            _lids.Clear();
            _shades.Clear();
            _open.Clear();
            _chalk.Clear();
            _insideKinds.Clear();
            _inside.Clear();
            _insideBag = PlayerView.None;
            _drawn = bags.ToList();
            for (var i = 0; i < bags.Count; i++)
            {
                _open.Add(0f);
                if (bags[i].Room < 0)
                {
                    _shades.Add(null);
                    _bodies.Add(null);
                    _fronts.Add(0f);
                    _lids.Add(null);
                    _chalk.Add(null);
                    continue;
                }
                var (x, z) = TrainPlan.BagPlace(bags[i].Room, bags[i].Place);
                var colour = Walker.SeatColour(i);
                var body = _train.Add("Bag", new Box(x - Long / 2, 0, z - Deep / 2, x + Long / 2, High, z + Deep / 2), colour);
                _bags.Add(body);
                var model = ItemModels.Make("Bags/bag_" + Walker.ColourOf(i));
                if (model != null)
                {
                    // People still bump into the box.
                    body.GetComponent<Renderer>().enabled = false;
                    Lights.Put(model, bags[i].Room);
                    model.transform.position = new Vector3(x, 0f, z);
                    _bags.Add(model);
                    _bodies.Add(model);
                    _fronts.Add(180f);
                    _lids.Add(model.transform.Find("lid"));
                    var shade = _train.Shape("Shade", PrimitiveType.Cube, Shade);
                    shade.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    shade.GetComponent<Renderer>().sharedMaterial.SetFloat("_Smoothness", 0f);
                    shade.transform.SetParent(model.transform, false);
                    shade.transform.localPosition = new Vector3(0f, ShadeHigh, Middle);
                    shade.transform.localScale = new Vector3(2f * HalfInside + 0.03f, 0.002f, Across + 0.02f);
                    _shades.Add(shade);
                    var mark = model.transform.Find("chalk_lid");
                    mark.SetParent(_lids[i], true);
                    _chalk.Add(new[] { model.transform.Find("chalk").gameObject, mark.gameObject });
                    continue;
                }
                _shades.Add(null);
                _bodies.Add(body);
                _fronts.Add(0f);
                // Turns on its back edge, away from the player.
                var hinge = new GameObject("Lid").transform;
                hinge.position = new Vector3(x, High, z + Deep / 2);
                var top = _train.Add("Top", new Box(x - Long / 2, High, z - Deep / 2, x + Long / 2, High + Lid, z + Deep / 2), colour * 0.75f);
                Destroy(top.GetComponent<Collider>());
                top.transform.SetParent(hinge, true);
                // The inspector's mark on a sealed bag, on top and in front.
                var chalk = _train.Add("Chalk", new Box(x - 0.05f, 0.02f, z - Deep / 2 - 0.01f, x + 0.05f, High + Lid + 0.01f, z + Deep / 2), Color.white);
                Destroy(chalk.GetComponent<Collider>());
                chalk.transform.SetParent(hinge, true);
                chalk.SetActive(false);
                _chalk.Add(new[] { chalk });
                _bags.Add(hinge.gameObject);
                _lids.Add(hinge);
            }
        }

        /// <summary>Where two fingertips go at a bag, and the way that somebody at it faces: the front edge of the lid while it opens, and then the two ends of the bag. Null for no bag.</summary>
        public (Vector3 Left, Vector3 Right, Vector3 Inside, float Yaw)? HandsAt(int bag)
        {
            if (bag < 0 || bag >= _lids.Count || _lids[bag] == null) return null;
            var rests = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(HandsLeave, 1f, _open[bag]));
            var model = _bodies[bag].transform;
            // The model turns its front to whoever is at it, so their left is its right.
            Vector3 At(float side) => Vector3.Lerp(_lids[bag].TransformPoint(new Vector3(-side * 0.16f, 0.012f, 0.41f)), model.TransformPoint(new Vector3(-side * 0.33f, High, 0.12f)), rests);
            return (At(-1f), At(1f), model.TransformPoint(new Vector3(0f, High * 0.6f, Middle)), model.eulerAngles.y - 180f);
        }

        private void Hold(int seat, int kind)
        {
            // With the still camera, the player of this window sees their own body too.
            var mine = Walker.Mine != null && Walker.Mine.Seat == seat && Walker.Watching == null;
            var from = kind == PlayerView.None ? null : mine ? MyHands.Holder : ItemModels.BoneOf(seat, "Prop.R");
            if (from == null) kind = PlayerView.None;
            if (_heldKind[seat] == kind && _heldByEye[seat] == mine && (kind == PlayerView.None || _held[seat] != null)) return;
            if (_held[seat] != null) Destroy(_held[seat]);
            (_heldKind[seat], _heldByEye[seat]) = (kind, mine);
            if (kind == PlayerView.None) return;
            _held[seat] = ItemModels.Item(kind, _train);
            ItemModels.Hold(_held[seat], kind, from, mine);
        }

        /// <summary>What lies in the bag that this player has open. The others see an open lid, and not what is under it.</summary>
        private void Fill(PlayerView view)
        {
            var bag = view.IsBagOpen && view.MyBagInUse >= 0 && view.MyBagInUse < _bodies.Count && _bodies[view.MyBagInUse] != null ? view.MyBagInUse : PlayerView.None;
            if (bag == _insideBag && (bag == PlayerView.None || _insideKinds.SequenceEqual(view.Contents))) return;
            foreach (var item in _inside) Destroy(item);
            _inside.Clear();
            _insideKinds.Clear();
            _insideBag = bag;
            if (bag == PlayerView.None) return;
            _insideKinds.AddRange(view.Contents);
            var each = 2f * HalfInside / Mathf.Max(1, view.Contents.Count);
            for (var i = 0; i < view.Contents.Count; i++)
            {
                var item = ItemModels.Item(view.Contents[i], _train);
                // The first one at the left of whoever looks.
                var on = new Vector3(HalfInside - (i + 0.5f) * each, Floor, Middle);
                ItemModels.Lay(item, view.Contents[i], _bodies[bag].transform, on, new Vector3(each - 0.01f, RoomAbove, Across), 6f - 5f * i);
                ItemModels.Lean(item, view.Contents[i], _bodies[bag].transform, on, Across / 2f);
                _inside.Add(item);
            }
        }
    }
}
