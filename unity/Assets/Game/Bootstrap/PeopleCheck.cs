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
using UnityEngine.Rendering;
using UnityEngine.Scripting;

namespace NotMyBag.Bootstrap
{
    /// <summary>
    /// What people look like to each other and to themselves: hands of their own only while they do something, a lid that takes its two seconds
    /// and never shows an empty bag, nobody black in a doorway, everybody seated when the trial begins, and heads that do not give a vote away.
    /// Pictures with tools/fotos.ps1 -Check checkPeople, or only some of them with -only.
    /// </summary>
    [Check("checkPeople", "people")]
    [Preserve, DefaultExecutionOrder(-50)]
    public sealed class PeopleCheck : MonoBehaviour, ICheck
    {
        // Of 255, for the brightest half of a face and of a chest that come to a door. Dark clothes in good light have about 40.
        private const float LeastSeen = 34f;

        private PlayerView _pretended;
        private byte[] _told;
        private LightShots _shots;
        private string[] _only = Array.Empty<string>();

        public string Problem { get; private set; }
        public string Report { get; private set; } = "";

        private static Walker Me => Walker.Mine;
        private static int KindOf(string id) => ItemKinds.All.Select(k => k.Id).ToList().IndexOf(id);

        private void Update()
        {
            if (_pretended != null) PlayerLink.Pretend(_pretended);
        }

        private void Fail(string what) => Problem = Problem == null ? what : Problem + "; " + what;
        private bool Wants(string name) => _shots != null && (_only.Length == 0 || _only.Any(o => name.StartsWith(o, StringComparison.Ordinal)));

        public IEnumerator Run(string argument)
        {
            GetComponent<TableHost>().DealAtOnce = true;
            GetComponent<Session>().HostAlone();
            for (var end = Time.realtimeSinceStartup + 20f; (Me == null || PlayerLink.View.Bags.Count == 0) && Time.realtimeSinceStartup < end;) yield return null;
            if (PlayerLink.View.Bags.Count == 0) { Fail("the bags were not dealt"); yield break; }
            _told = PlayerLink.View.ToBytes();
            var args = Environment.GetCommandLineArgs();
            if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null)
            {
                var folder = Array.IndexOf(args, "-photos");
                _shots = new LightShots(folder < 0 ? null : args[folder + 1]);
                if (Array.IndexOf(args, "-only") is var only && only >= 0) _only = args[only + 1].Split(',');
            }
            yield return Hands();
            yield return Lid();
            yield return Doorways();
            yield return Train();
            yield return Tunnel();
            yield return Trial();
            _pretended = null;
            Walker.Watching = null;
        }

        /// <summary>What the host said, as if the journey had begun, with one thing changed.</summary>
        private void Say(Action<PlayerView> change = null)
        {
            var view = PlayerView.FromBytes(_told);
            view.Phase = Phase.Journey;
            (view.TraysLeft, view.NoticeBag) = (3, PlayerView.None);
            while (view.People.Count < view.Bags.Count) view.People.Add(default);
            for (var i = 0; i < view.People.Count; i++) view.People[i] = new PlayerView.Person { InHand = PlayerView.None, AtBag = PlayerView.None, OnTray = PlayerView.None, GaveTo = PlayerView.None };
            change?.Invoke(view);
            _pretended = view;
        }

        private static void Mine(PlayerView view, Func<PlayerView.Person, PlayerView.Person> change) => view.People[Me.Seat] = change(view.People[Me.Seat]);

        private static void Stand(float x, float z, float yaw, float pitch)
        {
            Me.Driver = () => new WalkInput { Yaw = yaw, Pitch = pitch };
            Me.PlaceAt(x, z, yaw, pitch);
        }

        private IEnumerator Hands()
        {
            const float middle = TrainPlan.CorridorWidth / 2f;
            Walker.Watching = null;
            Stand(4.4f, middle, 270f, 6f);
            var all = (Stain)7;
            void Large(PlayerView v, string id) { v.Carried = KindOf(id); Mine(v, p => { p.InHand = KindOf(id); return p; }); }
            foreach (var (name, change, shows) in new (string, Action<PlayerView>, bool)[]
            {
                ("maos-nada", v => Mine(v, p => { p.Stains = all; return p; }), false),
                ("maos-casaco", v => v.Carried = KindOf("cheese"), false),
                ("maos-balde", v => Large(v, "bucket"), true), ("maos-presunto-sujas", v => { Large(v, "ham"); Mine(v, p => { p.Stains = all; return p; }); }, true),
                ("maos-galinha", v => Large(v, "chicken"), true), ("maos-relogio", v => Large(v, "clock"), true),
                ("maos-ra", v => { (v.Carried, v.IsShown) = (KindOf("frog"), true); Mine(v, p => { p.InHand = KindOf("frog"); return p; }); }, true),
                ("maos-tabuleiro", v => { v.MyTray = Tray.Soup; Mine(v, p => { p.HasTray = true; return p; }); }, true),
                ("maos-servir", v => { v.MyTray = Tray.Soup; Mine(v, p => { (p.HasTray, p.IsServing) = (true, true); return p; }); }, true),
                ("maos-dar", v => Mine(v, p => { (p.GaveTo, p.Stains) = (1, Stain.Ink); return p; }), true),
                ("maos-mostrar", v => Mine(v, p => { (p.Gesture, p.Stains) = (GestureKind.ShowHands, all); return p; }), true),
                ("maos-apontar", v => Mine(v, p => { p.Gesture = GestureKind.Point; return p; }), true), ("maos-ombros", v => Mine(v, p => { p.Gesture = GestureKind.Shrug; return p; }), true)
            })
            {
                Say();
                yield return new WaitForSeconds(0.4f);
                if (MyHands.Current.Shown) Fail($"hands before {name}");
                Say(change);
                yield return new WaitForSeconds(0.3f);
                if (MyHands.Current.Shown != shows) Fail($"{name}: hands {(MyHands.Current.Shown ? "show" : "do not show")}");
                if (shows)
                {
                    // Far enough from the middle for whoever looks there.
                    var right = Camera.main.WorldToViewportPoint(MyHands.Current.Wrist(1));
                    if (right.z < 0.05f || Mathf.Abs(right.x - 0.5f) < 0.12f && Mathf.Abs(right.y - 0.5f) < 0.15f) Fail($"{name}: a hand at {right}");
                }
                if (Wants(name)) yield return _shots.Take(name);
            }
            // Nose to the wall, nothing of what is held may be behind it.
            Stand(4.4f, 0.3f, 180f, 0f);
            Say(v => Large(v, "bucket"));
            yield return new WaitForSeconds(0.5f);
            if (MyHands.Holder.lossyScale.x * 0.9f > Me.transform.position.z) Fail($"a hand goes into the wall: {MyHands.Holder.lossyScale.x:F2} at {Me.transform.position.z:F2} m");
            if (Wants("maos-parede")) yield return _shots.Take("maos-parede");
            Report += "hands of my own only when they do something; ";
        }

        private IEnumerator Lid()
        {
            var bag = PlayerLink.View.Bags[Me.Seat];
            var (x, z) = TrainPlan.BagPlace(bag.Room, bag.Place);
            Stand(x, z - 0.95f, 0f, 46f);
            Say();
            yield return new WaitForSeconds(0.4f);
            var lid = FindObjectsByType<Transform>().First(t => t.name == "lid" && t.root.name.StartsWith("bag_") && Vector3.Distance(t.root.position, new Vector3(x, 0f, z)) < 0.1f);
            float Open() => Quaternion.Angle(lid.localRotation, Quaternion.identity);
            bool Dark() => lid.root.GetComponentsInChildren<Transform>().Any(t => t.name == "Shade");
            void Uses(PlayerView v) { v.MyBagInUse = Me.Seat; Mine(v, p => { p.AtBag = Me.Seat; return p; }); }
            Say(Uses);
            var began = Time.time;
            foreach (var at in new[] { 0.4f, 1f, 1.5f, 1.95f })
            {
                yield return new WaitWhile(() => Time.time - began < at);
                var degrees = Open();
                if (at < 0.5f ? degrees > 5f : at < 1.1f ? degrees < 5f || degrees > 45f : at > 1.9f && degrees < 70f) Fail($"the lid is at {degrees:F0} degrees after {at} s");
                if (!Dark()) Fail($"the bag looks empty after {at} s");
                if (Wants("mala-a-abrir")) yield return Freeze($"mala-a-abrir-{Mathf.RoundToInt(at * 10)}");
            }
            Say(v => { Uses(v); v.IsBagOpen = true; v.Contents.AddRange(new[] { "alarm", "cheese", "fish" }.Select(KindOf)); });
            yield return new WaitForSeconds(0.3f);
            if (Dark() || Open() < 74f) Fail($"the open bag is {(Dark() ? "dark" : "clear")} at {Open():F0} degrees");
            if (Wants("mala-aberta")) yield return _shots.Take("mala-aberta");
            Say(v => { Uses(v); v.IsBagOpen = true; Mine(v, p => { p.Stains = (Stain)7; return p; }); v.Contents.AddRange(new[] { "alarm" }.Select(KindOf)); });
            if (Wants("mala-suja")) yield return _shots.Take("mala-suja");
            // Somebody else at it: an open lid, and nothing to see inside.
            Say(v => v.People[1] = new PlayerView.Person { InHand = PlayerView.None, AtBag = Me.Seat, OnTray = PlayerView.None, GaveTo = PlayerView.None });
            yield return new WaitForSeconds(2.2f);
            if (!Dark() || Open() < 74f || FindObjectsByType<ItemMotion>().Length > 0) Fail("somebody else's open bag says what is in it");
            if (Wants("mala-de-outro")) yield return _shots.Take("mala-de-outro");
            // Shut in the time that nobody can see it, and up at once for whoever comes back: nobody was told when it was opened.
            Say();
            Stand(1f, 1f, 90f, 0f);
            yield return new WaitForSeconds(0.3f);
            var away = Open();
            Say(v => v.People[1] = new PlayerView.Person { InHand = PlayerView.None, AtBag = Me.Seat, OnTray = PlayerView.None, GaveTo = PlayerView.None });
            yield return null;
            yield return null;
            yield return null;
            if (away > 1f || !TrainPlan.MaySee(1f, 1f, x, z, 0) && Open() < 74f) Fail($"a lid out of sight goes from {away:F0} to {Open():F0} degrees");
            Report += "the lid takes its time; ";
        }

        // The pose of this moment, for the time that a picture takes to settle.
        private IEnumerator Freeze(string name)
        {
            Time.timeScale = 0f;
            yield return _shots.Take(name);
            Time.timeScale = 1f;
        }

        /// <summary>Somebody who comes to an open door has the lamp of their room behind them, and is seen from the next one.</summary>
        private IEnumerator Doorways()
        {
            if (_shots == null || !(Wants("porta") || _only.Length == 0)) yield break;
            Say();
            Stand(1f, 1f, 90f, 0f);
            var lights = FindAnyObjectByType<Lights>();
            var place = new GameObject("Somebody").transform;
            var dolls = Enumerable.Range(0, 4).Select(i => Puppet.Create(Puppet.Passengers[i], place, i)).ToArray();
            foreach (var doll in dolls) foreach (var part in doll.GetComponentsInChildren<Renderer>(true)) lights.Follow(part);
            var worst = float.PositiveInfinity;
            foreach (var (door, from) in new[] { (Between(TrainPlan.Restaurant, TrainPlan.Luggage), TrainPlan.Luggage), (Between(TrainPlan.CorridorA, TrainPlan.Cabin1), TrainPlan.Cabin1), (Between(TrainPlan.MailRoom, TrainPlan.Bunks), TrainPlan.Bunks), (Between(TrainPlan.CorridorB, TrainPlan.Restaurant), TrainPlan.CorridorB) })
            {
                var d = TrainPlan.Doorways[door];
                var room = TrainPlan.Rooms[from];
                var way = d.WallAlongX ? new Vector3(0f, 0f, Mathf.Sign(room.CentreZ - d.Z)) : new Vector3(Mathf.Sign(room.CentreX - d.X), 0f, 0f);
                var middle = new Vector3(d.X, 0f, d.Z);
                foreach (var away in new[] { 2.4f, 2f, 1.6f, 1.2f, 0.8f, 0.4f })
                {
                    if (from == TrainPlan.CorridorB && away > 1.4f) continue;
                    place.SetPositionAndRotation(middle + way * away, Quaternion.LookRotation(-way));
                    LightShots.Look(middle - way * 1.7f + Vector3.up * 1.58f, Quaternion.LookRotation(way).eulerAngles.y, 5f);
                    for (var i = 0; i < dolls.Length; i++)
                    {
                        dolls[i].Shown = i == door % 4;
                        dolls[i].Show(new PuppetState(), 0.02f);
                    }
                    var seen = 0f;
                    yield return _shots.Take($"porta-{TrainPlan.Rooms[from].Name.Split('_')[^1]}-{Mathf.RoundToInt(away * 100)}", pixels => seen = Brightest(pixels, place.position));
                    Report += $"{TrainPlan.Rooms[from].Name.Split('_')[^1]} {away} m {seen:F0}, ";
                    worst = Mathf.Min(worst, seen);
                }
            }
            if (worst < LeastSeen) Fail($"somebody at a door is almost black: {worst:F0} of 255");
            Destroy(place.gameObject);
        }

        private static int Between(int a, int b) => Enumerable.Range(0, TrainPlan.Doorways.Count).First(i => TrainPlan.Doorways[i] is var d && (d.A == a && d.B == b || d.A == b && d.B == a));

        /// <summary>The mean of the brightest half of a person, from the belt to the eyes.</summary>
        private static float Brightest(Color32[] pixels, Vector3 feet)
        {
            var (low, high) = (Camera.main.WorldToViewportPoint(feet + Vector3.up * 0.95f), Camera.main.WorldToViewportPoint(feet + Vector3.up * 1.5f));
            var across = Mathf.Abs(Camera.main.WorldToViewportPoint(feet + Vector3.up + Camera.main.transform.right * 0.09f).x - low.x);
            var found = new List<float>();
            for (var y = (int)(low.y * LightShots.Height); y < high.y * LightShots.Height; y += 2)
                for (var x = (int)((low.x - across) * LightShots.Width); x < (low.x + across) * LightShots.Width; x += 2)
                    if (x >= 0 && x < LightShots.Width && y >= 0 && y < LightShots.Height && pixels[y * LightShots.Width + x] is var c) found.Add((c.r + c.g + c.b) / 3f);
            return found.Count == 0 ? 0f : found.OrderByDescending(v => v).Take(found.Count / 2 + 1).Average();
        }

        /// <summary>Things that people look at from near: signs, sills, lamps, the jambs of doors, china, and what each station leaves on the sideboard.</summary>
        private IEnumerator Train()
        {
            if (_shots == null) yield break;
            Stand(1f, 1f, 90f, 0f);
            var plaques = new[] { TrainPlan.Cabin1, TrainPlan.Cabin2, TrainPlan.Cabin3 }.Select(r => TrainPlan.Doorways[Between(TrainPlan.CorridorA, r)]).ToArray();
            var board = FurnitureList.All.First(p => p.Model == "sideboard").Box;
            var pot = FurnitureList.All.First(p => p.Model == "soup_tureen").Box;
            var jamb = TrainPlan.Doorways[Between(TrainPlan.Cabin1, TrainPlan.Cabin2)];
            var lamp = TrainPlan.Rooms[TrainPlan.Cabin2];
            // The one of the first review: from the corridor, along the wall, into a cabin.
            var hall = Between(TrainPlan.CorridorA, TrainPlan.Cabin2);
            var (hx, hz) = (TrainPlan.Doorways[hall].X, TrainPlan.Doorways[hall].Z);
            Vector3 At(float x, float y, float z) => new Vector3(x, y, z);
            var views = new List<(string Name, Vector3 From, Vector3 To, float Wide, int Station)>
            {
                ("peca-placa-2", At(plaques[1].X - 1.6f, 1.6f, 1f), At(plaques[1].X + 0.4f, 2.35f, 1.75f), 26f, 1), ("peca-placa-3", At(plaques[2].X - 1.6f, 1.6f, 1f), At(plaques[2].X + 0.4f, 2.35f, 1.75f), 26f, 1),
                ("peca-ombreira", At(jamb.X - 0.9f, 1.55f, jamb.Z - 0.28f), At(jamb.X + 0.05f, 1.35f, jamb.Z + 0.45f), 30f, 1), ("peca-ombreira-outra", At(jamb.X - 0.9f, 1.55f, jamb.Z + 0.28f), At(jamb.X + 0.05f, 1.35f, jamb.Z - 0.45f), 30f, 1),
                ("peca-parapeito", At(3.2f, 1.6f, 0.9f), At(3.9f, 0.95f, 0f), 34f, 1), ("peca-candeeiro", At(lamp.CentreX - 1.1f, 1.7f, lamp.CentreZ - 0.4f), At(lamp.CentreX, 2.6f, lamp.CentreZ), 28f, 1),
                ("peca-loica", At((pot.X0 + pot.X1) / 2f - 0.2f, 1.5f, 3.3f), At((pot.X0 + pot.X1) / 2f, 1f, 2.3f), 30f, 1), ("peca-prato", At(14.4f, 1.35f, 3.3f), At(14.0f, 0.76f, 4.1f), 34f, 1)
            };
            foreach (var side in new[] { -1f, 1f })
                foreach (var shut in new[] { "", "-fechada" }) views.Add(($"peca-ombreira-corredor{(side < 0f ? "-esquerda" : "-direita")}{shut}", At(hx - side * 0.25f, 1.55f, hz - 0.75f), At(hx + side * 0.47f, 1.45f, hz + 0.02f), 26f, 1));
            for (var station = 1; station <= 6; station++) views.Add(($"peca-aparador-{station}", At((board.X0 + board.X1) / 2f + 0.1f, 1.5f, 3.7f), At((board.X0 + board.X1) / 2f, 0.85f, 2.3f), 44f, station));
            foreach (var (name, from, to, wide, station) in views)
            {
                if (!Wants(name)) continue;
                Say(v => (v.Night, v.Station, v.ClosedDoors) = (12, station, name.EndsWith("-fechada") ? 1 << hall : 0));
                yield return null;
                yield return null;
                Walker.Watching = new Pose(from, Quaternion.LookRotation(to - from));
                yield return null;
                Camera.main.fieldOfView = wide;
                yield return _shots.Take(name);
            }
            // From behind, everybody has their colour somewhere.
            if (Wants("costas"))
            {
                Say();
                yield return null;
                var dolls = Enumerable.Range(0, 4).Select(i =>
                {
                    var place = new GameObject("Somebody").transform;
                    place.SetPositionAndRotation(new Vector3(4.4f + (i % 2) * 0.5f, 0f, 0.35f + 0.42f * i), Quaternion.Euler(0f, 90f, 0f));
                    var doll = Puppet.Create(Puppet.Passengers[i], place, i);
                    Lights.Put(place.gameObject, TrainPlan.CorridorA);
                    doll.Show(new PuppetState(), 0.02f);
                    return place.gameObject;
                }).ToList();
                Walker.Watching = new Pose(new Vector3(2.4f, 1.58f, 1f), Quaternion.Euler(5f, 90f, 0f));
                Camera.main.fieldOfView = 46f;
                yield return _shots.Take("costas");
                Walker.Watching = new Pose(new Vector3(0.4f, 1.58f, 1f), Quaternion.Euler(3f, 90f, 0f));
                yield return _shots.Take("costas-4m");
                foreach (var doll in dolls) Destroy(doll);
            }
            Camera.main.fieldOfView = Settings.Now.FieldOfView;
        }

        /// <summary>The lamps blink once when the tunnel is near, and it comes and goes softly. A draught does not shine in it.</summary>
        private IEnumerator Tunnel()
        {
            var lamp = FindObjectsByType<Light>().First(l => l.type == LightType.Spot && l.transform.parent != null && l.transform.parent.name == "Lamp" && TrainPlan.RoomAt(l.transform.position.x, l.transform.position.z) == TrainPlan.Cabin1);
            Walker.Watching = null;
            Stand(TrainPlan.Rooms[TrainPlan.Cabin1].CentreX - 0.6f, 4.2f, 165f, 0f);
            void Draught(PlayerView v) => v.Rings.Add(new PlayerView.Ring { Room = TrainPlan.Cabin1, Kind = BellKind.Window, Now = BellNow.Ringing, Left = 9 });
            Say(Draught);
            yield return new WaitForSeconds(0.5f);
            var full = lamp.intensity;
            if (Wants("tunel-antes")) yield return _shots.Take("tunel-antes");
            float Power() => lamp.isActiveAndEnabled ? lamp.intensity / full : 0f;
            IEnumerator Lows(Action<PlayerView> change, float seconds, Action<int, float> tell)
            {
                Say(change);
                var (lows, low, least) = (0, false, 1f);
                for (var end = Time.time + seconds; Time.time < end;)
                {
                    yield return null;
                    least = Mathf.Min(least, Power());
                    if (!low && Power() < 0.5f) (low, lows) = (true, lows + 1);
                    else if (low && Power() > 0.9f) low = false;
                }
                tell(lows, least);
            }
            yield return Lows(v => { Draught(v); v.IsTunnelNear = true; }, 1.5f, (lows, least) => { if (lows != 1 || Power() < 0.99f) Fail($"the lamps blink {lows} times before a tunnel, and then have {Power():F2}"); });
            var began = Time.time;
            Say(v => { Draught(v); v.IsDark = true; });
            yield return new WaitWhile(() => Power() > 0f && Time.time - began < 2f);
            var went = Time.time - began;
            if (went < 0.2f || went > 0.45f) Fail($"the tunnel takes {went:F2} s to come");
            if (Wants("tunel-dentro")) yield return _shots.Take("tunel-dentro");
            Settings.Change(s => s.FewerFlashes = true);
            Say(Draught);
            yield return new WaitForSeconds(1f);
            yield return Lows(v => { Draught(v); v.IsTunnelNear = true; }, 1.5f, (lows, least) => { if (lows != 0 || least > 0.7f) Fail($"with fewer flashes the lamps blink {lows} times, down to {least:F2}"); });
            Settings.Change(s => s.FewerFlashes = false);
            Say();
            yield return new WaitForSeconds(0.6f);
            Report += "one blink before the tunnel; ";
        }

        private IEnumerator Trial()
        {
            Walker.Watching = null;
            Stand(1f, 1f, 90f, 0f);
            Say();
            yield return null;
            yield return null;
            var yaw = 90f;
            Me.Driver = () => new WalkInput { Yaw = yaw };
            void Judge(PlayerView v, Stage stage)
            {
                while (v.Bags.Count < 4) v.Bags.Add(new PlayerView.Bag { Room = TrainPlan.Bunks, Place = 1 });
                (v.Phase, v.Stage, v.TrialKind, v.Accused) = (Phase.Braked, stage, KindOf("ham"), 1);
            }
            Say(v => Judge(v, Stage.Opening));
            // The first picture of the trial, as it was left at the end of its frame. Without a window nobody is told when a frame ends.
            yield return null;
            yield return null;
            var body = Body.Of(Me);
            var hips = body.Bone("Hips").position;
            if (Vector2.Distance(new Vector2(hips.x, hips.z), new Vector2(TrialView.OnBench(Me.Seat).x, BodyView.BenchZ)) > 0.12f || hips.y > 0.62f) Fail($"not seated in the first picture: hips at {hips}");
            if (Effects.Seen > 0f) Fail("the first picture of the trial is not covered");
            yield return new WaitForSeconds(0.6f);
            if (Effects.Seen < 1f) Fail("the picture stays black");
            float Turned(string bone) => Vector3.SignedAngle(Vector3.back, Vector3.ProjectOnPlane(body.Bone(bone).forward, Vector3.up), Vector3.up);
            foreach (var (stage, head) in new[] { (Stage.Opening, false), (Stage.Discussion, true), (Stage.Voting, false) })
            {
                Say(v => Judge(v, stage));
                yaw = 180f;
                yield return new WaitForSeconds(0.6f);
                var (chest, eyes) = (Turned("Chest"), Turned("Head"));
                yaw = 60f;
                yield return new WaitForSeconds(0.6f);
                var (turned, looks) = (Mathf.Abs(Turned("Chest") - chest), Mathf.Abs(Turned("Head") - eyes));
                if (Mathf.Abs(Turned("Root")) > 1f || turned > 8f) Fail($"{stage}: the body turned {turned:F0} degrees with the mouse");
                // Their own clip moves the head by eight degrees.
                if (head ? looks < 15f : looks > 9f) Fail($"{stage}: the head turned {looks:F0} degrees with the mouse");
                if (Wants("julgamento")) yield return _shots.Take("julgamento-" + stage.ToString().ToLowerInvariant());
            }
            Say(v => Judge(v, Stage.Discussion));
            var before = Camera.main.transform.position;
            yield return new WaitForSeconds(2f);
            var closer = Camera.main.transform.position.z - before.z;
            if (closer < 0.002f || closer > 0.14f) Fail($"the camera came {closer * 100f:F1} cm closer in 2 s");
            if (Wants("julgamento-perto"))
            {
                yield return new WaitForSeconds(13.5f);
                yield return _shots.Take("julgamento-perto");
            }
            // Convicted, a person or a stand-in: they hang their heads, and sit up again after the same time. One will do without pictures.
            foreach (var seat in _shots == null ? new[] { 1 } : new[] { Me.Seat, 1 })
            {
                Say(v => { Judge(v, Stage.Discussion); if (seat == 1 && _shots != null) v.Verdicts.Add(new PlayerView.Verdict { Kind = 0, Convicted = Me.Seat }); v.Verdicts.Add(new PlayerView.Verdict { Kind = 0, Convicted = seat }); });
                // The game counts these seconds by the clock of the window. With fifteen games on one PC a hitch can swallow them all.
                var bowed = false;
                for (var end = Time.time + 1f; Time.time < end; bowed |= BodyView.Bowed == seat) yield return null;
                if (!bowed) Fail($"seat {seat} does not bow");
                if (Wants("condenado")) yield return _shots.Take("condenado-" + seat);
                yield return new WaitForSeconds(3.2f);
                if (BodyView.Bowed != PlayerView.None) Fail($"seat {seat} bows for too long");
            }
            Say();
            yield return null;
            yield return null;
            if (Effects.Seen > 0f) Fail("the way back is not covered");
            yield return new WaitForSeconds(0.6f);
            Report += "seated at once, facing the table";
        }
    }
}
