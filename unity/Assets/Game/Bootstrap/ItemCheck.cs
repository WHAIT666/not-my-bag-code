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
    /// Items, bags and trays in the built game: every model is there and has its size, and nothing is drawn that this player has not been told.
    /// With a window and a folder it also leaves pictures: tools/fotos.ps1 -Check checkItems.
    /// </summary>
    [Check("checkItems", "items and bags")]
    [Preserve]
    public sealed class ItemCheck : MonoBehaviour, ICheck
    {
        private static readonly Vector3 BagBox = new Vector3(0.7f, 0.36f, 0.45f), LidInside = new Vector3(0.56f, 0.36f, 0.4f);
        private const float LeastLarge = 0.37f, Slack = 0.004f;

        private PlayerView _pretended;
        private byte[] _told;
        private LightShots _shots;
        private Train _train;

        public string Problem { get; private set; }
        public string Report { get; private set; } = "";

        private static Walker Me => Walker.Mine;
        private static int Drawn => FindObjectsByType<ItemMotion>().Length;
        private static readonly Dictionary<string, string[]> Moving = new Dictionary<string, string[]>
        {
            ["clock"] = new[] { "pendulum", "door", "bird" }, ["chicken"] = new[] { "head" }, ["frog"] = new[] { "frog" }, ["alarm"] = new[] { "hammer", "bells" }
        };

        private static int KindOf(string id) => ItemKinds.All.Select(k => k.Id).ToList().IndexOf(id);

        private void Update()
        {
            if (_pretended != null) PlayerLink.Pretend(_pretended);
        }

        private void Fail(string what) => Problem = Problem == null ? what : Problem + "; " + what;

        public IEnumerator Run(string argument)
        {
            _train = FindAnyObjectByType<Train>();
            GetComponent<TableHost>().DealAtOnce = true;
            GetComponent<Session>().HostAlone();
            var end = Time.realtimeSinceStartup + 20f;
            while ((Me == null || PlayerLink.View.Bags.Count == 0) && Time.realtimeSinceStartup < end) yield return null;
            if (PlayerLink.View.Bags.Count == 0) { Fail("the bags were not dealt"); yield break; }
            _told = PlayerLink.View.ToBytes();
            Sizes();
            Bags();
            yield return Secrets();
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) yield break;
            var args = Environment.GetCommandLineArgs();
            var folder = Array.IndexOf(args, "-photos");
            _shots = new LightShots(folder < 0 ? null : args[folder + 1]);
            yield return Pictures();
            _pretended = null;
            Walker.Watching = null;
        }

        private void Sizes()
        {
            for (var kind = 0; kind < ItemKinds.All.Count; kind++)
            {
                var of = ItemKinds.All[kind];
                var item = ItemModels.Make("Items/" + of.Id);
                if (item == null) { Fail($"no model of {of.Id}"); continue; }
                if (Moving.TryGetValue(of.Id, out var parts)) foreach (var part in parts.Where(p => item.transform.Find(p) == null)) Fail($"{of.Id} has no {part} that moves");
                var size = ItemModels.BoundsOf(item).size;
                Report += $"{of.Id} {size.x:F2}x{size.y:F2}x{size.z:F2}, ";
                // How large it is at 12 m: the side of a square with the same outline. docs/MODELOS.md, section 1.
                var seen = Mathf.Sqrt(size.x * size.y);
                if (of.Size == ItemSize.Large && seen < LeastLarge) Fail($"{of.Id} is only {seen:F2} m to somebody far away");
                if (of.Size == ItemSize.Small && Mathf.Max(size.x, size.y, size.z) > 0.32f) Fail($"{of.Id} does not go in a coat: {size}");
                var sides = new[] { size.x, size.y, size.z }.OrderBy(s => s).ToArray();
                if (sides[0] > LidInside.y || sides[1] > LidInside.z || sides[2] > LidInside.x + 0.02f) Report += $"({of.Id} shrinks under a lid) ";
                DestroyImmediate(item);
            }
        }

        private void Bags()
        {
            for (var seat = 0; seat < Limits.MaxSeats; seat++)
            {
                var bag = ItemModels.Make("Bags/bag_" + seat);
                if (bag == null || ItemModels.Make("Service/napkin_" + seat) is not { } napkin) { Fail($"no bag or napkin for seat {seat}"); continue; }
                DestroyImmediate(napkin);
                foreach (var chalk in new[] { "chalk", "chalk_lid" }) bag.transform.Find(chalk).gameObject.SetActive(false);
                var shut = ItemModels.BoundsOf(bag);
                var over = shut.size - BagBox;
                if (Mathf.Max(over.x, over.y, over.z) > Slack || Mathf.Abs(shut.center.z) > 0.01f) Fail($"bag {seat} measures {shut.size} around {shut.center}");
                bag.transform.Find("lid").localRotation = Quaternion.Euler(-75f, 0f, 0f);
                var open = ItemModels.BoundsOf(bag);
                if (open.max.y < 0.6f || open.max.z > shut.max.z + 0.01f) Fail($"the lid of bag {seat} opens to {open}");
                if (seat == 0) Report += $"bags {shut.size.x:F2}x{shut.size.y:F2}x{shut.size.z:F2}; ";
                DestroyImmediate(bag);
            }
        }

        /// <summary>What the host said, as if the journey had begun, with one thing changed.</summary>
        private PlayerView Moment(Action<PlayerView> change)
        {
            var view = PlayerView.FromBytes(_told);
            view.Phase = Phase.Journey;
            (view.Carried, view.MyBagInUse, view.IsBagOpen, view.MyTray, view.TrialKind, view.Accused, view.Stage, view.TraysLeft) = (PlayerView.None, PlayerView.None, false, Tray.None, PlayerView.None, PlayerView.None, Stage.None, 3);
            view.Contents.Clear();
            view.Rings.Clear();
            (view.IsSealed, view.NoticeBag) = (false, PlayerView.None);
            for (var i = 0; i < view.People.Count; i++) view.People[i] = new PlayerView.Person { InHand = PlayerView.None, AtBag = PlayerView.None, OnTray = PlayerView.None, GaveTo = PlayerView.None };
            change(view);
            return view;
        }

        private static void Mine(PlayerView view, Func<PlayerView.Person, PlayerView.Person> change) => view.People[Me.Seat] = change(view.People[Me.Seat]);

        private IEnumerator Secrets()
        {
            int frog = KindOf("frog"), ham = KindOf("ham"), cheese = KindOf("cheese");
            IEnumerator Expect(string what, int items, Action<PlayerView> change)
            {
                _pretended = Moment(change);
                yield return new WaitForSeconds(0.35f);
                if (Drawn != items) Fail($"{what}: {Drawn} items are drawn instead of {items}");
            }
            foreach (var outside in new[] { false, true })
            {
                Walker.Watching = outside ? new Pose(new Vector3(1f, 1.6f, 1f), Quaternion.identity) : (Pose?)null;
                yield return Expect("a small one in my coat", 0, v => v.Carried = frog);
                yield return Expect("a large one in the hand", 1, v => { v.Carried = ham; Mine(v, p => { p.InHand = ham; return p; }); });
                yield return Expect("mine under a lid that is shut", 0, v => { v.Carried = ham; v.MyTray = Tray.Item; Mine(v, p => { p.HasTray = true; return p; }); });
                yield return Expect("under a lid that somebody lifts", 1, v => { v.MyTray = Tray.Item; Mine(v, p => { (p.HasTray, p.OnTray) = (true, ham); return p; }); });
                yield return Expect("soup under it", 0, v => { v.MyTray = Tray.Soup; Mine(v, p => { (p.HasTray, p.OnTray) = (true, PlayerView.Soup); return p; }); });
                yield return Expect("a bag that somebody else has open", 0, v => v.People[1] = new PlayerView.Person { InHand = PlayerView.None, AtBag = 0, OnTray = PlayerView.None, GaveTo = PlayerView.None });
                yield return Expect("a bag that is still opening", 0, v => v.MyBagInUse = 0);
                yield return Expect("my open bag", 3, v => { (v.MyBagInUse, v.IsBagOpen) = (0, true); v.Contents.AddRange(new[] { cheese, frog, ham }); });
                yield return Expect("the smell of a coat", 0, v => { v.Carried = cheese; Mine(v, p => { p.Smells = true; return p; }); });
                yield return Expect("shut again", 0, v => { });
            }
            _pretended = Moment(v => { (v.Phase, v.Stage, v.TrialKind, v.Accused) = (Phase.Braked, Stage.Discussion, ham, 1); Mine(v, p => { p.InHand = ham; return p; }); });
            yield return new WaitForSeconds(0.35f);
            if (Drawn != 1) Fail($"on trial: {Drawn} items on the table");
            Report += "only what this player was told is drawn; ";
            _pretended = Moment(v => { });
            yield return null;
        }

        private IEnumerator Shoot(string name, Pose from, Action<PlayerView> change, float fieldOfView = Walker.FieldOfView)
        {
            _pretended = Moment(change);
            // The view of the trial takes its own camera away when a trial ends.
            yield return null;
            yield return null;
            Walker.Watching = from;
            yield return null;
            Camera.main.fieldOfView = fieldOfView;
            yield return _shots.Take(name);
            Camera.main.fieldOfView = Walker.FieldOfView;
        }

        private IEnumerator ShootMine(string name, float yaw, float pitch, Action<PlayerView> change)
        {
            Me.Driver = () => new WalkInput { Yaw = yaw, Pitch = pitch };
            _pretended = Moment(change);
            Walker.Watching = null;
            yield return _shots.Take(name);
        }

        private static Pose Looking(Vector3 from, Vector3 to) => new Pose(from, Quaternion.LookRotation(to - from));

        private void Stand(float x, float z, float yaw)
        {
            Me.Driver = () => new WalkInput { Yaw = yaw };
            Me.PlaceAt(x, z, yaw, 0f);
        }

        private IEnumerator Pictures()
        {
            const float middle = TrainPlan.CorridorWidth / 2f;
            // In the corridor, near and at 12 m, with each large item.
            foreach (var kind in Enumerable.Range(0, ItemKinds.All.Count).Where(k => ItemKinds.All[k].Size == ItemSize.Large))
            {
                Stand(4.4f, middle, 270f);
                void Holds(PlayerView v) { v.Carried = kind; Mine(v, p => { (p.InHand, p.Smells) = (kind, ItemKinds.All[kind].Trait == ItemTrait.Smelly); return p; }); }
                yield return Shoot("mao-" + ItemKinds.All[kind].Id, Looking(new Vector3(2.35f, 1.5f, middle + 0.35f), new Vector3(4.4f, 1.0f, middle)), Holds, 50f);
                if (ItemKinds.All[kind].Id is "ham" or "bucket") yield return ShootMine("eu-" + ItemKinds.All[kind].Id, 270f, 6f, Holds);
            }
            // Small ones, in the three seconds in which they show.
            foreach (var id in new[] { "frog", "fish", "alarm" })
            {
                Stand(4.4f, middle, 270f);
                var kind = KindOf(id);
                void Shown(PlayerView v) { (v.Carried, v.IsShown) = (kind, true); Mine(v, p => { (p.InHand, p.HasTray) = (kind, true); return p; }); }
                yield return Shoot("mostra-" + id, Looking(new Vector3(3.2f, 1.45f, middle + 0.3f), new Vector3(4.4f, 1.05f, middle)), Shown, 50f);
                if (id == "frog") yield return ShootMine("eu-mostro-" + id, 270f, 5f, Shown);
            }
            // The smell at 8 m, and the tray.
            Stand(9.4f, middle, 270f);
            yield return Shoot("cheiro-8m", Looking(new Vector3(1.4f, 1.58f, middle), new Vector3(9.4f, 1.3f, middle)), v => { v.Carried = KindOf("cheese"); Mine(v, p => { p.Smells = true; return p; }); });
            Stand(4.4f, middle, 270f);
            yield return Shoot("cheiro-perto", Looking(new Vector3(1.9f, 1.55f, middle + 0.3f), new Vector3(4.4f, 1.25f, middle)), v => { v.Carried = KindOf("cheese"); Mine(v, p => { p.Smells = true; return p; }); }, 50f);
            foreach (var (name, on) in new[] { ("fechado", PlayerView.None), ("sopa", PlayerView.Soup), ("vazio", PlayerView.Empty), ("galinha", KindOf("chicken")), ("busto", KindOf("bust")) })
            {
                void Carries(PlayerView v) { v.MyTray = on >= 0 ? Tray.Item : Tray.Soup; Mine(v, p => { (p.HasTray, p.OnTray) = (true, on); return p; }); }
                yield return Shoot("tabuleiro-" + name, Looking(new Vector3(2.5f, 1.55f, middle + 0.4f), new Vector3(4.4f, 1.1f, middle)), Carries, 50f);
                if (on is PlayerView.None or PlayerView.Soup) yield return ShootMine("eu-tabuleiro-" + name, 270f, 8f, Carries);
            }
            yield return Shoot("balcao", Looking(new Vector3(17.2f, 1.6f, 4.6f), new Vector3(17.2f, 0.9f, 2.3f)), v => { });
            yield return BagPictures();
            yield return ServicePictures();
            yield return TrialPictures();
            Report += "pictures taken";
        }

        private IEnumerator BagPictures()
        {
            for (var i = 0; i < 4; i++)
            {
                var bag = PlayerLink.View.Bags[i];
                var (x, z) = TrainPlan.BagPlace(bag.Room, bag.Place);
                Me.PlaceAt(x, z - 0.95f, 0f, 42f);
                var bagIndex = i;
                var inside = new[] { new[] { "chicken" }, new[] { "bottle", "bust" }, new[] { "alarm", "cheese", "fish" }, new[] { "coal", "ham", "clock" } }[i];
                yield return ShootMine($"mala-{i}-fechada", 0f, 42f, v => { });
                if (i == 1) yield return ShootMine($"mala-{i}-selada", 0f, 40f, v => (v.IsSealed, v.NoticeBag) = (true, bagIndex));
                yield return ShootMine($"mala-{i}-aberta", 0f, 48f, v =>
                {
                    (v.MyBagInUse, v.IsBagOpen) = (bagIndex, true);
                    v.Contents.AddRange(inside.Select(KindOf));
                    Mine(v, p => { p.AtBag = bagIndex; return p; });
                });
                if (i == 0) yield return Shoot("mala-de-fora", Looking(new Vector3(x + (bag.Place == 0 ? 1.7f : -1.7f), 1.45f, z - 1.5f), new Vector3(x, 0.4f, z - 0.35f)), v => Mine(v, p => { p.AtBag = bagIndex; return p; }), 55f);
            }
        }

        private IEnumerator ServicePictures()
        {
            var room = TrainPlan.Cabin1;
            PlayerView.Ring Calls(BellKind kind, BellNow now = BellNow.Ringing, int by = 0) => new PlayerView.Ring { Room = room, Kind = kind, Now = now, Left = 9, ServedBy = by };
            var place = TrainPlan.Rooms[room];
            Me.PlaceAt(20f, 1f, 90f, 0f);
            yield return Shoot("luz-da-campainha", Looking(new Vector3(4.2f, 1.6f, 0.8f), new Vector3(1.6f, 1.75f, 1.95f)), v => v.Rings.Add(Calls(BellKind.Soup)));
            yield return Shoot("luz-da-campainha-perto", Looking(new Vector3(1.4f, 1.75f, 0.9f), new Vector3(1.83f, 2.12f, 1.95f)), v => v.Rings.Add(Calls(BellKind.Soup)), 45f);
            yield return Shoot("luz-da-campainha-dentro", Looking(new Vector3(1.4f, 1.6f, 4.4f), new Vector3(1.83f, 1.9f, 2.05f)), v => v.Rings.Add(Calls(BellKind.Soup)), 60f);
            yield return Shoot("luz-apagada", Looking(new Vector3(1.4f, 1.75f, 0.9f), new Vector3(1.83f, 2.12f, 1.95f)), v => { }, 45f);
            foreach (var (kind, name) in new[] { (BellKind.Soup, "mao-da-campainha"), (BellKind.Window, "janela"), (BellKind.Together, "cama") })
            {
                var (x, z) = TrainPlan.ServicePlace(room, kind);
                var at = kind == BellKind.Together ? new Vector3(x, 0.45f, z - 0.42f) : new Vector3(x, 1.2f, 2.1f);
                yield return Shoot(name, Looking(at + (kind == BellKind.Together ? new Vector3(0.7f, 1.0f, 1.3f) : new Vector3(0.45f, 0.35f, 1.2f)), at), v => v.Rings.Add(Calls(kind)), 55f);
            }
            var (bx, bz) = TrainPlan.ServicePlace(room, BellKind.Together);
            Stand(bx - 0.75f, bz, 90f);
            void Makes(PlayerView v) { v.Rings.Add(Calls(BellKind.Together)); Mine(v, p => { p.IsServing = true; return p; }); }
            yield return Shoot("lencol-um", Looking(new Vector3(bx + 0.6f, 1.6f, place.Z1 - 0.3f), new Vector3(bx - 0.4f, 0.8f, bz)), Makes, 60f);
            // A second person is only a puppet here, so the sheet is stretched by hand, with the same sum.
            var other = Puppet.Create(Puppet.Passengers[1], new GameObject("Other").transform, 1);
            other.transform.parent.SetPositionAndRotation(new Vector3(bx + 0.85f, 0f, bz), Quaternion.Euler(0f, 270f, 0f));
            Lights.Put(other.transform.parent.gameObject, room);
            var sheet = ItemModels.Make("Service/sheet_stretched");
            Lights.Put(sheet, room);
            ServiceView.StretchBetween(sheet.transform, Me.transform.position, other.transform.position);
            for (var t = 0f; t < 1f; t += 0.02f) other.Show(new PuppetState { IsServing = true }, 0.02f);
            yield return Shoot("lencol-dois", Looking(new Vector3(bx + 0.3f, 1.75f, place.Z1 - 0.15f), new Vector3(bx, 0.75f, bz)), v => Mine(v, p => { p.IsServing = true; return p; }), 65f);
            Destroy(other.transform.parent.gameObject);
            Destroy(sheet);
            Me.PlaceAt(20f, 1f, 90f, 0f);
            var (sx, _) = TrainPlan.ServicePlace(room, BellKind.Soup);
            yield return Shoot("guardanapo", Looking(new Vector3(sx + 0.5f, 1.45f, 3.0f), new Vector3(sx + 0.1f, 1.1f, 2.1f)), v => v.Rings.Add(Calls(BellKind.Soup, BellNow.Served, 1 << 2)), 45f);
            yield return Shoot("guardanapos-cama", Looking(new Vector3(bx + 0.4f, 1.3f, bz + 0.7f), new Vector3(bx, 0.42f, bz - 0.35f)), v => { v.Rings.Add(Calls(BellKind.Soup, BellNow.Served)); v.Rings.Add(Calls(BellKind.Together, BellNow.Served, 1 << 0 | 1 << 5)); v.Rings.Add(Calls(BellKind.Window, BellNow.Served, 1 << 3)); }, 45f);
            var (wx, _) = TrainPlan.ServicePlace(room, BellKind.Window);
            yield return Shoot("guardanapo-janela", Looking(new Vector3(wx - 0.5f, 1.4f, 3.0f), new Vector3(wx, 1.1f, 2.1f)), v => { v.Rings.Add(Calls(BellKind.Soup, BellNow.Served)); v.Rings.Add(Calls(BellKind.Together, BellNow.Served, 1 << 0 | 1 << 5)); v.Rings.Add(Calls(BellKind.Window, BellNow.Served, 1 << 3)); }, 45f);
        }

        private IEnumerator TrialPictures()
        {
            foreach (var id in new[] { "clock", "ham", "chicken", "bust", "cheese", "frog" })
            {
                _pretended = Moment(v => { (v.Phase, v.Stage, v.TrialKind, v.Accused, v.Deal) = (Phase.Braked, Stage.Discussion, KindOf(id), 1, PlayerLink.View.Deal); });
                yield return _shots.Take("julgamento-" + id);
            }
            foreach (var (people, id) in new[] { (3, "coal"), (5, "clock"), (6, "bucket") })
            {
                // The trial seats people when it starts.
                _pretended = Moment(v => { });
                yield return null;
                yield return null;
                _pretended = Moment(v =>
                {
                    while (v.Bags.Count < people) v.Bags.Add(new PlayerView.Bag { Room = TrainPlan.Bunks, Place = 1 });
                    while (v.People.Count < people) v.People.Add(v.People[1]);
                    for (var i = people; i < v.Bags.Count; i++) v.Bags[i] = new PlayerView.Bag { Room = PlayerView.None };
                    (v.Phase, v.Stage, v.TrialKind, v.Accused) = (Phase.Braked, Stage.Discussion, KindOf(id), people / 2);
                });
                yield return _shots.Take($"julgamento-{people}-pessoas");
            }
        }
    }
}
