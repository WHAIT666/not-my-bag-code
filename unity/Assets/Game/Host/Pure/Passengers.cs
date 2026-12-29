#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using NotMyBag.Client;
using NotMyBag.Match;
using NotMyBag.Rules;

namespace NotMyBag.Host
{
    /// <summary>
    /// Stand-ins for the empty places when fewer than three people play, so that somebody alone can learn and try a whole match.
    /// They walk, hide things, serve and vote. Each knows only its own PlayerView, like a person, so it can never play with secrets. Host only.
    /// </summary>
    public sealed class Passengers
    {
        private readonly List<Passenger> _all;

        public Passengers(IEnumerable<int> seats, Func<double> random) => _all = seats.Select(s => new Passenger(s, random)).ToList();

        public IReadOnlyList<Passenger> All => _all;
        public bool Contains(int seat) => _all.Any(p => p.Seat == seat);

        /// <summary>A person sat down here.</summary>
        public void Remove(int seat) => _all.RemoveAll(p => p.Seat == seat);
    }

    public sealed class Passenger
    {
        private const float MetresPerSecond = 3.2f, FromBag = 0.85f, Near = 0.12f, OpensDoorsFrom = 1f, Room = 0.6f, Aside = 0.7f;
        private const int WaitsAtMostMs = 1200;
        private const double Hides = 0.7, Serves = 0.75, SavesItem = 0.6, TrustsEyes = 0.85, BlamesOwner = 0.45, Talks = 0.12;

        private readonly Func<double> _random;
        private readonly Dictionary<int, int> _carrier = new Dictionary<int, int>();        // by kind of item: whom they saw with it
        private readonly HashSet<int> _bells = new HashSet<int>();      // the bells that they decided about
        private readonly HashSet<int> _mine = new HashSet<int>();       // and those that they will serve
        private int _deal, _lastMs, _waitUntilMs, _trial = -1, _voteAtMs, _hiddenIn = PlayerView.None, _to = PlayerView.None;
        private bool _wantsToMove, _knowsNotice;
        private (float X, float Z)? _walk;
        private IReadOnlyList<(float X, float Z)> _others = Array.Empty<(float, float)>();
        private int _politeMs;
        private List<(float X, float Z)> _way = new List<(float, float)>();
        private (float X, float Z) _goal = (float.NaN, float.NaN);

        public Passenger(int seat, Func<double> random) { Seat = seat; _random = random; }

        public int Seat { get; }
        public float X { get; private set; }
        public float Z { get; private set; }
        /// <summary>Degrees around the vertical. 0 looks at the windows of the rooms.</summary>
        public float Yaw { get; private set; }

        /// <param name="view">What this passenger may know: never more than a person would.</param>
        /// <param name="others">Where everybody else is. All windows are told, to draw them.</param>
        /// <param name="ask">Asks the host for something, from where the passenger is now.</param>
        public void Step(int nowMs, PlayerView view, IReadOnlyList<(float X, float Z)> others, Func<Ask, int, bool> ask)
        {
            _others = others;
            var seconds = Math.Max(0, nowMs - _lastMs) / 1000f;
            _lastMs = nowMs;
            if (_deal != view.Deal) Board(view, nowMs);
            if (view.Phase == Phase.Braked) Judge(view, nowMs, ask);
            if (view.Phase != Phase.Journey || view.Bags.Count == 0) return;
            Look(view);
            // Hands that open or serve must be still.
            if ((view.MyBagInUse >= 0 && !view.IsBagOpen) || view.MyRing >= 0 || view.IsShown || nowMs < _waitUntilMs) return;
            if (view.NoticeBag >= 0 && !_knowsNotice)
            {
                _knowsNotice = true;
                _wantsToMove |= _hiddenIn == view.NoticeBag && _random() < SavesItem;
            }

            if (view.Carried >= 0) Hide(view, nowMs, seconds, ask);
            else if (_wantsToMove && !(view.IsSealed && _hiddenIn == view.NoticeBag)) Fetch(view, nowMs, seconds, ask);
            else if (NextBell(view) is var bell && bell >= 0) Serve(view, bell, nowMs, seconds, ask);
            else Wander(view, nowMs, seconds, ask);
        }

        private void Board(PlayerView view, int nowMs)
        {
            _deal = view.Deal;
            _carrier.Clear();
            _bells.Clear();
            _mine.Clear();
            (_trial, _hiddenIn, _to, _walk, _knowsNotice) = (-1, Seat, PlayerView.None, null, false);
            _wantsToMove = _random() < Hides;
            _waitUntilMs = nowMs + Between(11000, 24000);       // boarding included
            if (Seat >= view.Bags.Count || view.Bags[Seat].Room < 0) return;
            var (x, z) = TrainPlan.BagPlace(view.Bags[Seat].Room, view.Bags[Seat].Place);
            (X, Z, Yaw) = (x, z - FromBag, 0f);
            _goal = (float.NaN, float.NaN);
        }

        // What anybody would remember: who had which large item in the hand, or under a lid that somebody lifted.
        private void Look(PlayerView view)
        {
            for (var seat = 0; seat < view.People.Count; seat++)
            {
                if (seat == Seat) continue;
                if (view.People[seat].InHand >= 0) _carrier[view.People[seat].InHand] = seat;
                if (view.People[seat].OnTray >= 0) _carrier[view.People[seat].OnTray] = seat;
            }
        }

        private void Fetch(PlayerView view, int nowMs, float seconds, Func<Ask, int, bool> ask)
        {
            if (!view.IsBagOpen || view.MyBagInUse != _hiddenIn)
            {
                if (GoToBag(view, _hiddenIn, seconds, ask)) ask(Ask.OpenBag, _hiddenIn);
                return;
            }
            // Somebody may have taken it away.
            if (view.Contents.Contains(view.MyItem)) ask(Ask.Take, view.MyItem);
            _wantsToMove = false;
            ask(Ask.CloseBag, 0);
            Rest(nowMs, 300, 900);
        }

        private void Hide(PlayerView view, int nowMs, float seconds, Func<Ask, int, bool> ask)
        {
            if (_to < 0 || (view.IsSealed && _to == view.NoticeBag))
            {
                var bags = Enumerable.Range(0, view.Bags.Count).Where(b => view.Bags[b].Room >= 0 && b != Seat && b != view.NoticeBag).ToList();
                _to = bags.Count == 0 ? Seat : bags[(int)(_random() * bags.Count)];
            }
            if (!view.IsBagOpen || view.MyBagInUse != _to)
            {
                if (GoToBag(view, _to, seconds, ask)) ask(Ask.OpenBag, _to);
                return;
            }
            if (ask(Ask.Put, 0)) (_hiddenIn, _to) = (_to, PlayerView.None);
            // Full: another one.
            else _to = PlayerView.None;
            ask(Ask.CloseBag, 0);
            Rest(nowMs, 400, 2500);
        }

        /// <returns>The place in the list of a bell that they mean to serve, or -1.</returns>
        private int NextBell(PlayerView view)
        {
            for (var i = 0; i < view.Rings.Count; i++)
            {
                if (view.Rings[i].Now != BellNow.Ringing) continue;
                if (_bells.Add(i) && _random() < Serves) _mine.Add(i);
                var soup = view.Rings[i].Kind == BellKind.Soup && view.MyTray != Tray.Soup;
                if (_mine.Contains(i) && !(soup && view.TraysLeft == 0)) return i;
            }
            return -1;
        }

        private void Serve(PlayerView view, int bell, int nowMs, float seconds, Func<Ask, int, bool> ask)
        {
            var ring = view.Rings[bell];
            if (ring.Kind == BellKind.Soup && view.MyTray != Tray.Soup)
            {
                var place = FreeBeside(TrainPlan.Counter.X, TrainPlan.Counter.Z + 0.6f);
                if (!Walk(place.X, place.Z, seconds, view, ask)) return;
                Yaw = 180f;
                ask(Ask.TakeTray, 0);
                Rest(nowMs, 400, 900);
                return;
            }
            var (x, z) = TrainPlan.ServicePlace(ring.Room, ring.Kind);
            var together = ring.Kind == BellKind.Together;
            // One on each side of the bed, so that two do not stand in one another.
            var side = _others.Any(o => Away(o, x + 0.6f, z) < Room) ? -0.6f : _others.Any(o => Away(o, x - 0.6f, z) < Room) || Seat % 2 == 0 ? 0.6f : -0.6f;
            var spot = together ? (X: x + side, Z: z) : FreeBeside(x, z + 0.15f);
            if (!Walk(spot.X, spot.Z, seconds, view, ask)) return;
            Yaw = together ? (side > 0f ? 270f : 90f) : 180f;
            if (!ask(Ask.Serve, 0)) _mine.Remove(bell);
            Rest(nowMs, 100, 300);
        }

        private void Wander(PlayerView view, int nowMs, float seconds, Func<Ask, int, bool> ask)
        {
            if (_walk == null)
            {
                var room = TrainPlan.Rooms[(int)(_random() * TrainPlan.Rooms.Count)];
                _walk = Paths.FreeNear(room.X0 + (float)_random() * (room.X1 - room.X0), room.Z0 + (float)_random() * (room.Z1 - room.Z0));
            }
            var (x, z) = _walk.Value;
            // Not into somebody who stands there.
            var taken = Away((X, Z), x, z) < 2f && _others.Any(o => Away(o, x, z) < Room);
            if (!taken && !Walk(x, z, seconds, view, ask)) return;
            _walk = null;
            if (taken) return;
            if (_random() < Talks) ask(Ask.Say, Saying.Pack(_random() < 0.5 ? Phrase.NotMine : Phrase.TrustMe));
            else if (_random() < Talks) ask(Ask.Gesture, (int)GestureKind.Shrug);
            Rest(nowMs, 800, 4500);
        }

        private void Judge(PlayerView view, int nowMs, Func<Ask, int, bool> ask)
        {
            if (view.Stage != Stage.Voting) return;
            if (_trial != view.Trial) (_trial, _voteAtMs) = (view.Trial, nowMs + Between(300, 3500));
            if (nowMs < _voteAtMs || view.MyVote >= 0) return;
            var people = Enumerable.Range(0, view.Bags.Count).Where(s => s != Seat && view.Bags[s].Room >= 0).ToList();
            var seen = _carrier.TryGetValue(view.TrialKind, out var who) && _random() < TrustsEyes ? who : PlayerView.None;
            var blame = view.TrialKind != view.MyItem && seen >= 0 ? seen : _random() < BlamesOwner ? view.Accused : PlayerView.None;
            ask(Ask.Vote, people.Contains(blame) ? blame : people[(int)(_random() * people.Count)]);
            _voteAtMs = int.MaxValue;
        }

        private bool GoToBag(PlayerView view, int bag, float seconds, Func<Ask, int, bool> ask)
        {
            var (x, z) = TrainPlan.BagPlace(view.Bags[bag].Room, view.Bags[bag].Place);
            (x, z) = FreeBeside(x, z - FromBag);
            if (!Walk(x, z, seconds, view, ask)) return false;
            Yaw = 0f;
            return true;
        }

        /// <summary>This place, or one next to it when somebody already stands here.</summary>
        private (float X, float Z) FreeBeside(float x, float z)
        {
            foreach (var aside in new[] { 0f, Aside, -Aside })
            {
                var (toX, toZ) = Paths.FreeNear(x + aside, z);
                if (MathF.Abs(toX - x - aside) + MathF.Abs(toZ - z) < 0.2f && _others.All(o => Away(o, toX, toZ) >= Room)) return aside == 0f ? (x, z) : (toX, toZ);
            }
            return (x, z);
        }

        private static float Away((float X, float Z) o, float x, float z) => MathF.Sqrt((o.X - x) * (o.X - x) + (o.Z - z) * (o.Z - z));

        /// <returns>True once they are there.</returns>
        private bool Walk(float x, float z, float seconds, PlayerView view, Func<Ask, int, bool> ask)
        {
            if (_goal != (x, z)) (_goal, _way) = ((x, z), Paths.Way(X, Z, x, z));
            var left = MetresPerSecond * seconds;
            while (true)
            {
                if (_way.Count == 0 || MathF.Abs(x - X) + MathF.Abs(z - Z) < Near)
                {
                    _goal = (float.NaN, float.NaN);
                    return true;
                }
                if (left <= 0f) return false;
                float dx = _way[0].X - X, dz = _way[0].Z - Z;
                var away = MathF.Sqrt(dx * dx + dz * dz);
                if (away < 0.02f)
                {
                    _way.RemoveAt(0);
                    continue;
                }
                for (var d = 0; d < TrainPlan.Doorways.Count; d++)
                    if ((view.ClosedDoors >> d & 1) != 0 && IsInTheWay(TrainPlan.Doorways[d], dx / away, dz / away) && ask(Ask.Door, d)) return false;
                var step = MathF.Min(away, left);
                // Let people pass, but not for ever: two in a doorway would wait for each other.
                var ahead = _others.Any(o => Away(o, X, Z) is var now && now < Room + step && Away(o, X + dx * step / away, Z + dz * step / away) < now);
                _politeMs = ahead ? _politeMs + (int)(seconds * 1000f) : 0;
                if (ahead && _politeMs < WaitsAtMostMs) return false;
                (X, Z, Yaw, left) = (X + dx * step / away, Z + dz * step / away, MathF.Atan2(dx, dz) * 180f / MathF.PI, left - step);
            }
        }

        private bool IsInTheWay(Doorway d, float dirX, float dirZ)
        {
            float dx = d.X - X, dz = d.Z - Z;
            return dx * dx + dz * dz < OpensDoorsFrom * OpensDoorsFrom && dx * dirX + dz * dirZ > 0f;
        }

        private int Between(int from, int to) => from + (int)(_random() * (to - from + 1));
        private void Rest(int nowMs, int from, int to) => _waitUntilMs = nowMs + Between(from, to);
    }
}
