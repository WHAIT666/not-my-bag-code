using System.Collections.Generic;
using System.Linq;
using NotMyBag.Client;
using NotMyBag.Rules;
using UnityEngine;
using UnityEngine.Scripting;

namespace NotMyBag.Match
{
    /// <summary>Draws the service: the trays at the counter, who calls, the lamps that call, trays, napkins and the sheet. Without a model, a box.</summary>
    [StartsWithGame, Preserve]
    public sealed class ServiceView : MonoBehaviour
    {
        private const float PulsesPerSecond = 0.6f, LidHigh = 0.16f, LiftSpeed = 4f, LampGlow = 1.7f, LampIntensity = 0.55f, LampRange = 1.8f;
        // Of the wall with the curtains, and of its sill: content/furniture.json.
        private const float Wall = TrainPlan.CorridorWidth, Sill = 1.05f, HatchFoot = 1.15f, TrunkTop = 0.4f, TrunkMiddle = 0.425f, HalfWall = TrainLayout.WallThickness / 2;
        private const float SheetHigh = 0.97f, SheetFromBody = 0.3f;

        /// <summary>Low, but with its handles and the hands on them still in the picture.</summary>
        public static readonly Vector3 TrayInMyView = new Vector3(0f, -0.53f, 0.84f);
        private static readonly Vector3 UnderLid = new Vector3(0.43f, 0.26f, 0.3f), Lifted = new Vector3(0.4f, 0.2f, 0f);
        private static readonly Color LampColour = new Color(1f, 0.62f, 0.24f), SmokedGlass = new Color(0.075f, 0.045f, 0.03f);

        private readonly Dictionary<int, Lamp> _lamps = new Dictionary<int, Lamp>();
        private readonly Dictionary<int, GameObject> _sheets = new Dictionary<int, GameObject>();       // by ring
        private readonly Dictionary<(int Room, BellKind Kind), GameObject> _calls = new Dictionary<(int, BellKind), GameObject>();
        private readonly Dictionary<(int Ring, int Seat), GameObject> _napkins = new Dictionary<(int, int), GameObject>();
        // Parts of the furniture, by room, once it has models: the flap that the wind moves, the sheet that waits folded on the trunk, and the bulb in the bell beside a door.
        private readonly Dictionary<int, Transform> _flaps = new Dictionary<int, Transform>(), _folded = new Dictionary<int, Transform>(), _bulbs = new Dictionary<int, Transform>();
        private readonly GameObject[] _counter = new GameObject[3];
        private readonly Tray3[] _trays = new Tray3[Limits.MaxSeats];
        private Train _train;
        private int _deal;
        private bool _found;

        private sealed class Tray3
        {
            public GameObject Plate, Lid, Item;
            public Vector3 Shut;
            public float Open;
            public bool Mine, IsModel;
            public int On = PlayerView.None;
        }

        private sealed class Lamp
        {
            public GameObject Box;
            public Material[] Glass;
            public Light[] Lights;
        }

        private void Start()
        {
            _train = FindAnyObjectByType<Train>();
            var (cx, cz) = TrainPlan.Counter;
            // Across the counter, or three of them would not fit on it.
            for (var i = 0; i < _counter.Length; i++) _counter[i] = Model("Service/tray_cloche", TrainPlan.Restaurant, new Vector3(cx - 0.525f + i * 0.52f, 0.9f, Wall + 0.345f), 90f) ?? Part("Tray", new Box(cx - 0.75f + i * 0.52f, 0.9f, cz - 0.38f, cx - 0.3f + i * 0.52f, 1.05f, cz - 0.05f), new Color(0.75f, 0.75f, 0.78f));
            foreach (var room in TrainPlan.BagRooms)
            {
                var (sx, sz) = TrainPlan.ServicePlace(room, BellKind.Soup);
                _calls[(room, BellKind.Soup)] = Model("Service/passenger_hand", room, new Vector3(sx, Sill + 0.065f, Wall + 0.05f)) ?? Part("Hand", new Box(sx - 0.08f, 1.0f, sz - 0.3f, sx + 0.08f, 1.12f, sz + 0.05f), new Color(0.9f, 0.8f, 0.65f));
                var (wx, wz) = TrainPlan.ServicePlace(room, BellKind.Window);
                var draught = _calls[(room, BellKind.Window)] = Wisps.Make("Draught", _train.Lights, new Color(0.72f, 0.80f, 0.92f, 0.26f), new Vector4(1.1f, 0.017f, 0.15f, 0.05f), 2.4f);
                draught.transform.SetPositionAndRotation(new Vector3(wx, HatchFoot + 0.25f, Wall + 0.06f), Quaternion.FromToRotation(Vector3.up, new Vector3(-0.8f, 0.12f, 0.5f)));
                var (bx, bz) = TrainPlan.ServicePlace(room, BellKind.Together);
                _calls[(room, BellKind.Together)] = Model("Service/sheet_heap", room, new Vector3(bx, TrunkTop, bz - TrunkMiddle)) ?? Part("Bed", new Box(bx - 0.3f, 0.4f, bz - 0.55f, bx + 0.3f, 0.46f, bz - 0.25f), new Color(0.9f, 0.85f, 0.74f));
                var door = TrainPlan.Doorways.First(d => d.WallAlongX && d.B == room);
                _lamps[room] = NewLamp(door, room);
            }
        }

        /// <summary>A model that stays in its room, or null while there is none.</summary>
        private static GameObject Model(string path, int room, Vector3 at, float yaw = 0f, bool hasShadow = true)
        {
            var model = ItemModels.Make(path, hasShadow);
            if (model == null) return null;
            Lights.Put(model, room);
            model.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            return model;
        }

        /// <summary>One on each side of the wall, so that a call is seen from the corridor and from inside.</summary>
        private Lamp NewLamp(Doorway door, int room)
        {
            var sides = new List<GameObject>();
            foreach (var (inside, away, yaw) in new[] { (room, 1f, 0f), (door.Other(room), -1f, 180f) })
            {
                var side = Model("Service/bell_lamp", inside, new Vector3(door.X, TrainPlan.DoorHeight + 0.045f, door.Z + away * (HalfWall + 0.024f)), yaw, false);
                if (side == null) return new Lamp { Box = Part("Call", new Box(door.X - 0.1f, TrainPlan.DoorHeight + 0.1f, door.Z - 0.15f, door.X + 0.1f, TrainPlan.DoorHeight + 0.3f, door.Z + 0.15f), new Color(1f, 0.8f, 0.3f)) };
                var light = new GameObject("Glow").AddComponent<Light>();
                light.transform.SetParent(side.transform, false);
                light.transform.localPosition = new Vector3(0f, 0.12f, 0.36f);
                (light.type, light.color, light.range, light.shadows) = (LightType.Point, LampColour, LampRange, LightShadows.None);
                Lights.Only(light, inside);
                sides.Add(side);
            }
            return new Lamp { Glass = sides.Select(s => s.transform.Find("glass").GetComponent<Renderer>().material).ToArray(), Lights = sides.Select(s => s.GetComponentInChildren<Light>()).ToArray() };
        }

        /// <param name="glow">From 0, nobody calls, to 1.</param>
        /// <param name="inTunnel">Then the glass may be seen from near, but it must not show anybody.</param>
        private static void Shine(Lamp lamp, float glow, bool inTunnel)
        {
            if (lamp.Box != null) { lamp.Box.SetActive(glow > 0.5f); return; }
            foreach (var glass in lamp.Glass)
            {
                glass.SetColor("_EmissionColor", LampColour * (LampGlow * glow));
                // Amber under the lamps of the room looks lit. With nobody ringing it is smoked glass.
                glass.SetColor("_BaseColor", Color.Lerp(SmokedGlass, LampColour, glow));
            }
            foreach (var light in lamp.Lights) (light.enabled, light.intensity) = (glow > 0f && !inTunnel, LampIntensity * glow);
        }

        // Nobody bumps into these.
        private GameObject Part(string label, Box box, Color colour)
        {
            var part = _train.Add(label, box, colour);
            Destroy(part.GetComponent<Collider>());
            return part;
        }

        private void Update()
        {
            var view = PlayerLink.View;
            var me = Walker.Mine;
            Walker.CanRun = view.MyTray == Tray.None;
            if (_deal != view.Deal)
            {
                _deal = view.Deal;
                foreach (var napkin in _napkins.Values) Destroy(napkin);
                _napkins.Clear();
                foreach (var sheet in _sheets.Values) Destroy(sheet);
                _sheets.Clear();
            }
            var moving = view.Phase == Phase.Journey;
            // Never quite dark, or a slow lamp would be missed by somebody who only glances at it.
            var pulse = 0.58f + 0.42f * Mathf.Sin(Time.unscaledTime * PulsesPerSecond * 2f * Mathf.PI);
            foreach (var pair in _lamps) Shine(pair.Value, moving && view.Rings.Any(r => r.Room == pair.Key && r.Now == BellNow.Ringing) ? pulse : 0f, view.IsDark);
            foreach (var pair in _calls) pair.Value.SetActive(moving && view.Rings.Any(r => r.Room == pair.Key.Room && r.Kind == pair.Key.Kind && r.Now == BellNow.Ringing));
            Strike();
            Borrow();
            foreach (var pair in _bulbs) pair.Value.gameObject.SetActive(moving && view.Rings.Any(r => r.Room == pair.Key && r.Now == BellNow.Ringing));
            foreach (var pair in _flaps) pair.Value.localRotation = Quaternion.Euler(0f, _calls[(pair.Key, BellKind.Window)].activeSelf ? 38f + 26f * Mathf.Sin(Time.time * 7f) * Mathf.Sin(Time.time * 2.3f) : 0f, 0f);
            for (var i = 0; i < view.Rings.Count; i++) Stretch(view, i, moving);
            for (var i = 0; i < _counter.Length; i++) _counter[i].SetActive(i < view.TraysLeft);
            for (var i = 0; i < view.Rings.Count; i++)
            {
                for (var seat = 0; seat < Limits.MaxSeats; seat++)
                    if ((view.Rings[i].ServedBy >> seat & 1) != 0 && !_napkins.ContainsKey((i, seat))) _napkins[(i, seat)] = Napkin(view.Rings[i], seat);
            }
            for (var seat = 0; seat < _trays.Length; seat++)
            {
                var person = seat < view.People.Count ? view.People[seat] : new PlayerView.Person { OnTray = PlayerView.None, InHand = PlayerView.None };
                var mine = me != null && me.Seat == seat && Walker.Watching == null;
                var from = mine ? MyHands.Holder : ItemModels.BoneOf(seat, "Tray");
                Hold(seat, from, mine, from != null && person.InHand == PlayerView.None && (mine ? view.MyTray != Tray.None && moving | view.Phase == Phase.Free : person.HasTray), person.OnTray);
            }
        }

        private GameObject Napkin(PlayerView.Ring ring, int seat)
        {
            var (x, z) = TrainPlan.ServicePlace(ring.Room, ring.Kind);
            // Side by side, for when two people made the bed.
            var at = ring.Kind == BellKind.Together ? new Vector3(x + (seat - 2.5f) * 0.088f, TrunkTop, z - TrunkMiddle + 0.132f) : new Vector3(x + (ring.Kind == BellKind.Soup ? 0.2f : 0f), ring.Kind == BellKind.Soup ? Sill : HatchFoot - 0.17f, Wall + (ring.Kind == BellKind.Soup ? 0.16f : HalfWall + 0.055f));
            var model = Model("Service/napkin_" + Walker.ColourOf(seat), ring.Room, at, (seat - 2.5f) * 5f);
            if (model != null)
            {
                model.transform.Find("shelf").gameObject.SetActive(ring.Kind != BellKind.Together);
                return model;
            }
            x += (seat - 2.5f) * 0.14f;
            var high = ring.Kind == BellKind.Together ? 0.02f : 0.98f;
            return Part("Napkin", new Box(x - 0.06f, high, z - 0.3f, x + 0.06f, high + 0.02f, z - 0.18f), Walker.SeatColour(seat));
        }

        private void Hold(int seat, Transform from, bool mine, bool has, int on)
        {
            var tray = _trays[seat];
            if (tray != null && (!has || tray.Mine != mine || tray.Plate == null))
            {
                if (tray.Plate != null) Destroy(tray.Plate);
                tray = _trays[seat] = null;
            }
            if (!has) return;
            if (tray == null && ItemModels.Make("Service/tray_cloche", _train.Lights) is { } model)
            {
                tray = _trays[seat] = new Tray3 { Mine = mine, IsModel = true, Plate = model, Lid = model.transform.Find("lid").gameObject };
                tray.Shut = tray.Lid.transform.localPosition;
                model.transform.SetParent(from, false);
                if (mine) model.transform.localPosition = TrayInMyView;
            }
            if (tray == null)
            {
                tray = _trays[seat] = new Tray3 { Mine = mine, Plate = _train.Shape("Tray", PrimitiveType.Cylinder, new Color(0.7f, 0.7f, 0.74f)) };
                tray.Plate.transform.SetParent(from, false);
                tray.Plate.transform.localPosition = mine ? new Vector3(-0.26f, -0.32f, 0.62f) : Vector3.zero;
                tray.Plate.transform.localScale = new Vector3(0.42f, 0.01f, 0.42f);
                tray.Lid = _train.Shape("Lid", PrimitiveType.Sphere, new Color(0.82f, 0.82f, 0.86f));
                tray.Lid.transform.SetParent(tray.Plate.transform, false);
                // The plate is flat, so its children are stretched back.
                tray.Lid.transform.localScale = new Vector3(0.8f, LidHigh * 2f / 0.01f, 0.8f);
            }
            if (tray.IsModel)
            {
                Lift(tray, on);
                return;
            }
            var lift = on == PlayerView.None ? 0f : 0.3f / 0.01f;
            tray.Lid.transform.localPosition = Vector3.MoveTowards(tray.Lid.transform.localPosition, new Vector3(0f, lift, 0f), 150f * Time.deltaTime);
            if (tray.On == on) return;
            tray.On = on;
            if (tray.Item != null) Destroy(tray.Item);
            if (on == PlayerView.None || on == PlayerView.Empty) return;
            tray.Item = _train.Shape("OnTray", on == PlayerView.Soup ? PrimitiveType.Cylinder : PrimitiveType.Cube, on == PlayerView.Soup ? new Color(0.8f, 0.45f, 0.15f) : ItemColour(on));
            tray.Item.transform.SetParent(tray.Plate.transform, false);
            tray.Item.transform.localPosition = new Vector3(0f, 0.07f / 0.01f, 0f);
            tray.Item.transform.localScale = new Vector3(0.45f, (on == PlayerView.Soup ? 0.04f : 0.14f) / 0.01f, 0.45f);
        }

        /// <summary>Nothing is under a lid that is shut, not even for the player of this window. What was seen stays until the lid is down again.</summary>
        private void Lift(Tray3 tray, int on)
        {
            // To the side, as a waiter does it, and not in front of the face behind it.
            tray.Open = Mathf.MoveTowards(tray.Open, on == PlayerView.None ? 0f : 1f, LiftSpeed * Time.deltaTime);
            tray.Lid.transform.SetLocalPositionAndRotation(tray.Shut + new Vector3(Lifted.x * tray.Open * tray.Open, Lifted.y * Mathf.Sqrt(tray.Open), 0f), Quaternion.Euler(0f, 0f, -38f * tray.Open));
            if (tray.On == on || (on == PlayerView.None && tray.Open > 0.05f)) return;
            tray.On = on;
            if (tray.Item != null) Destroy(tray.Item);
            if (on == PlayerView.None || on == PlayerView.Empty) return;
            if (on == PlayerView.Soup)
            {
                tray.Item = ItemModels.Make("Service/soup", _train.Lights) ?? new GameObject("Soup");
                tray.Item.transform.SetParent(tray.Plate.transform, false);
                var steam = Wisps.Make("Steam", _train.Lights, new Color(1f, 0.98f, 0.94f, 0.24f), new Vector4(0.32f, 0.024f, 0.045f, 0.022f), 0.8f);
                steam.transform.SetParent(tray.Item.transform, false);
                steam.transform.localPosition = new Vector3(0f, 0.08f, 0f);
                return;
            }
            tray.Item = ItemModels.Item(on, _train);
            ItemModels.Lay(tray.Item, on, tray.Plate.transform, new Vector3(0f, 0.0105f, 0f), UnderLid);
        }

        /// <summary>Takes over what the furniture has of its own for the service, so that nothing is there twice.</summary>
        private void Borrow()
        {
            foreach (var pair in _folded) pair.Value.gameObject.SetActive(!_calls[(pair.Key, BellKind.Together)].activeSelf && !_sheets.Values.Any(s => s != null && TrainPlan.RoomAt(s.transform.position.x, s.transform.position.z) == pair.Key));
            if (_found) return;
            _found = true;
            foreach (Transform piece in _train.transform)
            {
                var room = TrainPlan.RoomAt(piece.position.x, piece.position.z + 0.1f);
                if (piece.name.StartsWith("service_curtain") && piece.Find("bell") is { } bell) bell.gameObject.SetActive(false);
                else if (piece.name.StartsWith("service_hatch") && piece.Find("flap") is { } flap) _flaps[room] = flap;
                else if (piece.name.StartsWith("bell_light") && piece.Find("lit") is { } bulb) _bulbs[TrainPlan.RoomAt(piece.position.x, Wall + 0.1f)] = bulb;
                else if (piece.name.StartsWith("linen_trunk") && piece.Find("sheet") is { } sheet) _folded[room] = sheet;
            }
        }

        /// <summary>The hand of whoever waits strikes the bell three times, and then thinks about it.</summary>
        private void Strike()
        {
            var beat = Mathf.Repeat(Time.time, 2.6f);
            foreach (var pair in _calls)
            {
                if (pair.Key.Kind != BellKind.Soup || !pair.Value.activeSelf || pair.Value.transform.Find("hand") is not { } hand) continue;
                var up = beat < 1.05f ? Mathf.Abs(Mathf.Sin(beat / 0.35f * Mathf.PI)) : 0.35f;
                hand.localRotation = Quaternion.Euler(2.4f - 13f * up, 0f, 0f);
            }
        }

        /// <summary>The sheet of the bed that is being made: one person holds it up, and two stretch it between them. Everybody in the room is told who serves.</summary>
        private void Stretch(PlayerView view, int i, bool moving)
        {
            _sheets.TryGetValue(i, out var sheet);
            var ring = view.Rings[i];
            var makers = new List<(int Seat, Vector3 At)>();
            if (moving && ring.Kind == BellKind.Together && ring.Now == BellNow.Ringing)
                for (var seat = 0; seat < view.People.Count; seat++)
                    if ((view.People[seat].IsServing || (view.MyRing == i && Walker.Mine != null && Walker.Mine.Seat == seat)) && PassengerView.At(seat) is { } place && TrainPlan.RoomAt(place.x, place.z) == ring.Room && IsAtBed(place, ring.Room)) makers.Add((seat, place));
            var name = makers.Count == 0 ? null : makers.Count == 1 ? "sheet_held" : "sheet_stretched";
            if (sheet != null && sheet.name != name)
            {
                Destroy(sheet);
                sheet = null;
            }
            if (name == null) return;
            if (sheet == null)
            {
                sheet = ItemModels.Make("Service/" + name, _train.Lights);
                if (sheet == null) return;
                sheet.name = name;
                _sheets[i] = sheet;
            }
            _calls[(ring.Room, BellKind.Together)].SetActive(false);
            if (makers.Count > 1)
            {
                StretchBetween(sheet.transform, makers[0].At, makers[1].At);
                return;
            }
            if (ItemModels.BoneOf(makers[0].Seat, "Root") is not { } body) return;
            var turn = Quaternion.Euler(0f, body.eulerAngles.y, 0f);
            sheet.transform.SetPositionAndRotation(makers[0].At + turn * new Vector3(0f, SheetHigh, SheetFromBody), turn);
        }

        /// <summary>From the hands of one person to those of another. Both are places on the floor.</summary>
        public static void StretchBetween(Transform sheet, Vector3 one, Vector3 other)
        {
            var way = other - one;
            way.y = 0f;
            sheet.SetPositionAndRotation(one + way / 2f + Vector3.up * SheetHigh, Quaternion.LookRotation(way.sqrMagnitude > 0.001f ? way : Vector3.forward) * Quaternion.Euler(0f, 90f, 0f));
            sheet.localScale = new Vector3(Mathf.Max(0.35f, way.magnitude - 2f * SheetFromBody), 1f, 1f);
        }

        /// <summary>And not at the curtain of the same room, where people serve too.</summary>
        private static bool IsAtBed(Vector3 place, int room)
        {
            float To(BellKind kind) => TrainPlan.ServicePlace(room, kind) is var (x, z) ? new Vector2(place.x - x, place.z - z).sqrMagnitude : 0f;
            return To(BellKind.Together) < To(BellKind.Soup) && To(BellKind.Together) < To(BellKind.Window);
        }

        private static Color ItemColour(int kind) => Color.HSVToRGB(kind / (float)ItemKinds.All.Count, 0.6f, 0.85f);
    }
}
