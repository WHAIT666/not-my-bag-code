using System;
using System.Collections.Generic;

namespace NotMyBag.Rules
{
    /// <summary>
    /// The journey of one station, from boarding to the brake. Host only: it knows who owns every item.
    /// Times are milliseconds since the journey began and must not go backwards. A command that the rules
    /// forbid returns false and changes nothing. The numbered rules are those of docs/MECANICAS.md, section 13.
    /// </summary>
    public sealed class Round
    {
        private const int Nobody = -1;
        private const int Never = int.MinValue;

        private sealed class PlayerState
        {
            public bool Left;
            public int Stains;              // one bit per item that left a mark
            public int Carried = Nobody;
            public int Bag = Nobody;        // bag open or being opened
            public int ReadyMs;             // when that bag becomes open
            public bool BagOpen;
            public int NoiseSpent;
            public int LastNoiseMs = Never;
        }

        private readonly RoundSetup _setup;
        private readonly RulesConfig _config;
        private readonly PlayerState[] _players;
        private readonly int[] _bagOf;      // per item: bag index, or Nobody while carried
        private readonly int[] _holderOf;   // per item: player index, or Nobody while in a bag
        private readonly bool[] _isAwake;
        private readonly SortedDictionary<int, int> _before = new SortedDictionary<int, int>();
        private readonly SortedDictionary<int, int> _after = new SortedDictionary<int, int>();

        public Round(RoundSetup setup, RulesConfig config)
        {
            _setup = setup ?? throw new ArgumentNullException(nameof(setup));
            _config = config ?? throw new ArgumentNullException(nameof(config));
            if (setup.Items.Count != setup.PlayerCount) throw new ArgumentException("One item per player.", nameof(setup));
            _players = new PlayerState[setup.PlayerCount];
            _bagOf = new int[setup.PlayerCount];
            _holderOf = new int[setup.PlayerCount];
            _isAwake = new bool[setup.PlayerCount];
            for (var i = 0; i < _players.Length; i++)
            {
                _players[i] = new PlayerState();
                _bagOf[i] = i;
                _holderOf[i] = Nobody;
            }
        }

        public int NoticeBag { get; private set; } = Nobody;
        public bool IsSealed { get; private set; }
        public bool IsBraked { get; private set; }
        public bool IsDark(int nowMs) => nowMs >= _setup.TunnelMs && nowMs < _setup.TunnelMs + _config.TunnelMs && !IsBraked;
        public IReadOnlyDictionary<int, int> PointsBeforeNotice => _before;
        public IReadOnlyDictionary<int, int> PointsAfterNotice => _after;

        public int BagOf(int item) => _bagOf[item];
        public int HolderOf(int item) => _holderOf[item];
        /// <summary>Rule 45: true once it has left the bag where it started. Before that its smell or noise would name the owner.</summary>
        public bool IsAwake(int item) => _isAwake[item];
        /// <summary>The bag this player has open or is opening, or -1.</summary>
        public int BagInUse(int player) => _players[player].Bag;
        public bool IsBagOpen(int player) => _players[player].BagOpen;
        /// <summary>The item this player carries, or -1.</summary>
        public int CarriedBy(int player) => _players[player].Carried;
        public bool IsStained(int player) => _players[player].Stains != 0;
        /// <summary>One bit per item that has dirtied these hands.</summary>
        public int StainsOf(int player) => _players[player].Stains;
        public bool HasLeft(int player) => _players[player].Left;
        public int NoiseSpent(int player) => _players[player].NoiseSpent;

        /// <summary>Runs every clock moment up to and including this time. Rule 1: the clock goes before players.</summary>
        public void Advance(int nowMs)
        {
            if (IsBraked) return;
            var sealMs = _setup.NoticeMs + _config.NoticeToSealMs;
            if (NoticeBag == Nobody && nowMs >= _setup.NoticeMs)
            {
                FinishOpenings(_setup.NoticeMs);
                NoticeBag = Sniffed() is var bag && bag != Nobody ? bag : Draw(_before, _setup.NoticeDraw, null);
            }
            if (!IsSealed && nowMs >= sealMs)
            {
                FinishOpenings(sealMs);
                IsSealed = true;
                foreach (var p in _players) if (p.Bag == NoticeBag) CloseBag(p);
            }
            FinishOpenings(nowMs);
            if (nowMs >= _setup.BrakeMs) IsBraked = true;
        }

        public bool Open(int player, int bag, int nowMs)
        {
            if (!CanAct(player, nowMs) || bag < 0 || bag >= _players.Length) return false;
            var p = _players[player];
            if (p.Bag == bag || (IsSealed && bag == NoticeBag)) return false;
            p.Bag = bag;
            p.BagOpen = false;
            p.ReadyMs = nowMs + _config.OpenMs;
            return true;
        }

        public bool Close(int player, int nowMs)
        {
            if (!CanAct(player, nowMs) || _players[player].Bag == Nobody) return false;
            CloseBag(_players[player]);
            return true;
        }

        public bool Take(int player, int item, int nowMs)
        {
            if (!CanAct(player, nowMs)) return false;
            var p = _players[player];
            if (!p.BagOpen || p.Carried != Nobody || item < 0 || item >= _bagOf.Length || _bagOf[item] != p.Bag) return false;
            Give(player, item);
            return true;
        }

        public bool Put(int player, int nowMs)
        {
            if (!CanAct(player, nowMs)) return false;
            var p = _players[player];
            if (!p.BagOpen || p.Carried == Nobody || CountIn(p.Bag) >= _config.BagCapacity) return false;
            _bagOf[p.Carried] = p.Bag;
            _holderOf[p.Carried] = Nobody;
            p.Carried = Nobody;
            return true;
        }

        public bool Pass(int player, int to, bool accepted, int nowMs)
        {
            if (!CanAct(player, nowMs) || !accepted || to == player || to < 0 || to >= _players.Length) return false;
            var p = _players[player];
            var q = _players[to];
            if (p.Carried == Nobody || q.Left || q.Carried != Nobody) return false;
            var item = p.Carried;
            p.Carried = Nobody;
            Give(to, item);
            return true;
        }

        /// <summary>A shout, very loud laugh, whistle or knock. Speech never gets here.</summary>
        public bool Noise(int player, int room, int nowMs)
        {
            if (!CanAct(player, nowMs) || !Counts(room, nowMs)) return false;
            var p = _players[player];
            if (p.NoiseSpent >= _config.NoisePointsPerPlayer) return false;
            if (p.LastNoiseMs != Never && nowMs - p.LastNoiseMs < _config.NoiseCooldownMs) return false;
            p.NoiseSpent++;
            p.LastNoiseMs = nowMs;
            AddPoint(room);
            return true;
        }

        /// <summary>A passenger nobody served. It costs nobody a point. Rule 36.</summary>
        public bool Complain(int room, int nowMs)
        {
            Advance(nowMs);
            if (IsBraked || !Counts(room, nowMs)) return false;
            AddPoint(room);
            return true;
        }

        public bool Ring(int item, int room, int nowMs)
        {
            Advance(nowMs);
            if (IsBraked || item < 0 || item >= _setup.Items.Count || _setup.Items[item].Trait != ItemTrait.Noisy || !Counts(room, nowMs)) return false;
            AddPoint(room);
            return true;
        }

        public bool Leave(int player, int nowMs)
        {
            if (!CanAct(player, nowMs)) return false;
            var p = _players[player];
            p.Left = true;
            CloseBag(p);
            if (p.Carried != Nobody)
            {
                _bagOf[p.Carried] = player;     // even when sealed or full
                _holderOf[p.Carried] = Nobody;
                p.Carried = Nobody;
            }
            return true;
        }

        /// <summary>The inspector's work after the brake: which bags open and which items go to trial, in order.</summary>
        public Inspection Inspect()
        {
            Advance(_setup.BrakeMs);
            var opened = new List<int> { NoticeBag };
            var wanted = _setup.PlayerCount >= _config.FullTablePlayers ? _config.BagsOpenedFull : _config.BagsOpened;
            var draw = 0;
            while (opened.Count < _players.Length && (opened.Count < wanted || Found(opened).Count == 0))
            {
                var value = draw < _setup.BrakeDraws.Count ? _setup.BrakeDraws[draw] : 0.0;
                draw++;
                opened.Add(Draw(_after, value, opened));
            }
            var found = Found(opened);
            found.Sort((a, b) =>
            {
                var x = _setup.Items[a];
                var y = _setup.Items[b];
                if (x.Size != y.Size) return x.Size == ItemSize.Large ? -1 : 1;
                var byDraw = x.TieBreak.CompareTo(y.TieBreak);
                return byDraw != 0 ? byDraw : string.CompareOrdinal(x.Id, y.Id);
            });
            var trials = Math.Min(found.Count, _config.MaxTrials);
            return new Inspection(opened, found.GetRange(0, trials), found.GetRange(trials, found.Count - trials));
        }

        private bool CanAct(int player, int nowMs)
        {
            Advance(nowMs);
            return !IsBraked && player >= 0 && player < _players.Length && !_players[player].Left;
        }

        private void FinishOpenings(int nowMs)
        {
            foreach (var p in _players)
            {
                if (p.Bag == Nobody || p.BagOpen || p.ReadyMs > nowMs || p.ReadyMs >= _setup.BrakeMs) continue;
                if (p.Bag == NoticeBag && p.ReadyMs >= _setup.NoticeMs + _config.NoticeToSealMs) continue;
                p.BagOpen = true;
                for (var i = 0; i < _bagOf.Length; i++)
                    if (_bagOf[i] == p.Bag && _setup.Items[i].Trait == ItemTrait.Dirty) p.Stains |= 1 << i;
            }
        }

        private void Give(int player, int item)
        {
            _bagOf[item] = Nobody;
            _holderOf[item] = player;
            _players[player].Carried = item;
            _isAwake[item] = true;
            if (_setup.Items[item].Trait == ItemTrait.Dirty) _players[player].Stains |= 1 << item;
        }

        private static void CloseBag(PlayerState p)
        {
            p.Bag = Nobody;
            p.BagOpen = false;
        }

        private bool Counts(int room, int nowMs)
        {
            if (!_setup.NoiseRule || (nowMs >= _setup.TunnelMs && nowMs < _setup.TunnelMs + _config.TunnelMs)) return false;
            foreach (var r in _setup.BagRooms) if (r == room) return true;
            return false;
        }

        private void AddPoint(int room)
        {
            var points = NoticeBag == Nobody ? _before : _after;
            points.TryGetValue(room, out var n);
            points[room] = n + 1;
        }

        private int CountIn(int bag)
        {
            var n = 0;
            foreach (var b in _bagOf) if (b == bag) n++;
            return n;
        }

        private List<int> Found(List<int> opened)
        {
            var found = new List<int>();
            for (var i = 0; i < _bagOf.Length; i++)
                if (_holderOf[i] != Nobody || opened.Contains(_bagOf[i])) found.Add(i);
            return found;
        }

        // With the dog: the bag that holds what smells. Of two, the one drawn first for its kind, because its owner must not matter.
        private int Sniffed()
        {
            var best = Nobody;
            for (var i = 0; _setup.Special == Special.Dog && i < _bagOf.Length; i++)
                if (_setup.Items[i].Trait == ItemTrait.Smelly && _bagOf[i] != Nobody && (best == Nobody || _setup.Items[i].TieBreak < _setup.Items[best].TieBreak)) best = i;
            return best == Nobody ? Nobody : _bagOf[best];
        }

        // Weight is 1 + points/2, kept as the integer 2 + points.
        private int Draw(SortedDictionary<int, int> points, double value, List<int>? excluded)
        {
            var total = 0;
            for (var bag = 0; bag < _players.Length; bag++) total += Weight(points, bag, excluded);
            var sum = 0;
            var last = Nobody;
            for (var bag = 0; bag < _players.Length; bag++)
            {
                var weight = Weight(points, bag, excluded);
                if (weight == 0) continue;
                sum += weight;
                last = bag;
                if ((double)sum / total > value) return bag;
            }
            return last;
        }

        private int Weight(SortedDictionary<int, int> points, int bag, List<int>? excluded)
        {
            if (excluded != null && excluded.Contains(bag)) return 0;
            points.TryGetValue(_setup.BagRooms[bag], out var n);
            if (_setup.Special != Special.Suspicious) return 2 + n;
            // The other way round: how much quieter it is than the noisiest room with bags.
            var most = 0;
            foreach (var room in _setup.BagRooms) if (points.TryGetValue(room, out var loud) && loud > most) most = loud;
            return 2 + most - n;
        }
    }

    public sealed class Inspection
    {
        public Inspection(IReadOnlyList<int> openedBags, IReadOnlyList<int> trials, IReadOnlyList<int> untried)
        {
            OpenedBags = openedBags; Trials = trials; Untried = untried;
        }

        public IReadOnlyList<int> OpenedBags { get; }
        /// <summary>Items to be tried, in order.</summary>
        public IReadOnlyList<int> Trials { get; }
        /// <summary>Items found but confiscated without a trial.</summary>
        public IReadOnlyList<int> Untried { get; }
    }
}
