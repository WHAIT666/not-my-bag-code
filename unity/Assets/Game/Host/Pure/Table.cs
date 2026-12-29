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
    /// The match as the host keeps it: doors, bags, who is where, trials and coins. It knows every secret, so it exists
    /// only on the host, and View is the only way out. Free of UnityEngine.
    /// People are known by their seat outside, and by their place in _who inside the round.
    /// </summary>
    public sealed class Table
    {
        public const int MaxSeats = Limits.MaxSeats;
        private const int PracticeBags = 4, MovesPerItem = 10;
        // The host sees a guest where they were a moment ago, so it trusts the place they claim when it is near.
        private const float ClaimTolerance = 2.5f, StillTolerance = 0.5f;
        private const int CatchUpMs = 1000;
        // Long enough for every window to be told at least once.
        private const int SoundStaysMs = 500;
        // To look around without a clock: a journey with no notice, tunnel or brake.
        private const int Never = int.MaxValue / 2;

        /// <summary>What somebody has won so far. It follows the person, who may leave and come back to another chair.</summary>
        private sealed class Purse
        {
            public int Coins;
            public bool HasPlayed;
            /// <summary>Of the last station, by CoinsFor.</summary>
            public int[] Last = Array.Empty<int>();
            /// <summary>How often somebody else was convicted for their item, and how often they were for the item of somebody else.</summary>
            public int Lies, Wronged;
        }

        private sealed class Seat
        {
            public bool Taken;
            public float X, Z;
            public float StoodX, StoodZ;
            public bool Arrived;
            public int AskedMs;
            public Purse Purse = new Purse();
            public string Person = "";
            // How far the next message may move them, and when the last one did.
            public float Leash = float.MaxValue;
            public int MovedMs;
            // See PlayerView.Latches.
            public int Latches;
            public int QuietUntilMs, SoundsHeard, LinesHeard, SilentUntilMs;
            public GestureKind Hands;
            public bool WasShown;
            public int HandsUntilMs, Pitch;
            // An item that went under their lid, or came out, and until when it shows.
            public int Gesture, GestureUntilMs;
            // To whom they want to give what they carry, and to whom they have just given something.
            public int Offer = PlayerView.None, OfferUntilMs, GaveTo = PlayerView.None, GaveUntilMs;
        }

        private readonly RulesConfig _config;
        private readonly Func<double> _random;
        private readonly Seat[] _seats = Enumerable.Range(0, MaxSeats + 1).Select(_ => new Seat()).ToArray();     // the last one only watches
        private readonly List<PlayerView.Bag> _bags = new List<PlayerView.Bag>();       // by seat
        private readonly List<PlayerView.Move> _moves = new List<PlayerView.Move>();
        private readonly List<(int Ms, PlayerView.Sound Sound, int[] Ids)> _sounds = new List<(int, PlayerView.Sound, int[])>();       // an id per seat, or 0
        private readonly List<(int Ms, PlayerView.Line Line, int[] Ids)> _lines = new List<(int, PlayerView.Line, int[])>();
        private List<int> _who = new List<int>();       // the seats that play this station
        private int[] _kinds = Array.Empty<int>();      // per item. The index is the owner: it must never leave here
        private Passengers _passengers;
        // Those who left in the middle, with what they had.
        private readonly Dictionary<string, Purse> _gone = new Dictionary<string, Purse>();
        // By player of this station: who they were when it began. Coins follow the person and not the chair.
        private List<string> _names = new List<string>();
        // By player: the bag that they had open a moment ago.
        private int[] _open = Array.Empty<int>();
        private RoundSetup? _setup;
        private RulesConfig _now;       // the numbers of this station, which a special rule can change
        private Special _special;
        private Service? _service;
        private Round? _round;      // inside the service, which every command must go through
        private Hearing? _hearing;
        private int _startMs, _nowMs, _closedDoors, _deal, _station, _itemRings;
        // Seated when this station was dealt. The chair of a stand-in does not count, not even after a person sat in it.
        private int _boarded;
        // One bit for each chair whose person was gone when the match ended. Whoever closes the game on the last screen has already won.
        private int _away;
        private bool _timed, _paid, _final;
        private List<PlayerView.Find> _finds = new List<PlayerView.Find>();

        /// <param name="random">From 0 to 1, 1 excluded.</param>
        public Table(RulesConfig config, Func<double> random)
        {
            _config = _now = config;
            _random = random;
            _passengers = new Passengers(new int[0], random);
        }

        /// <summary>How long the PC of the host has just stood still, beyond what the clock of the match counted. People went on walking in that time. Back to 0 one frame later.</summary>
        public int StoodMs { get; set; }

        /// <summary>For the weather outside. It must never come from the draws of the rules, for everybody is told.</summary>
        public int Night { get; set; }

        /// <summary>Bells and trays. A change counts from the next station on.</summary>
        public bool HasService { get; set; } = true;

        private int People => _seats.Take(MaxSeats).Count(s => s.Taken);

        /// <param name="person">Something that stays the same when they come back, or empty. Whoever comes back finds their coins, and plays from the next station on.</param>
        public void Sit(int seat, float x, float z, string person = "")
        {
            // Whoever left a moment ago may not have been noticed yet, and their secret must not pass on.
            if (_seats[seat].Taken) Leave(seat, _nowMs);
            _seats[seat] = new Seat { Taken = true, X = x, Z = z, Person = person, Purse = person != "" && _gone.Remove(person, out var left) ? left : new Purse() };
            if (!_passengers.Contains(seat)) return;
            // The stand-in goes as a person would: whoever sits down plays from the next station on, and owes nothing for this one.
            _passengers.Remove(seat);
            if (_round != null && _who.Contains(seat)) Drop(seat);
        }

        public void Leave(int seat, int nowMs)
        {
            // Empty before the clock moves, or a station that ends right now would start another with too few people.
            _seats[seat].Taken = false;
            if (_seats[seat].Person != "") _gone[_seats[seat].Person] = _seats[seat].Purse;
            var round = _round;
            Tick(nowMs);
            if (_round == null || _round != round || !_who.Contains(seat)) return;
            Drop(seat);
        }

        private void Drop(int seat)
        {
            var player = _who.IndexOf(seat);
            if (_hearing != null)
            {
                _hearing.Leave(player);
                return;
            }
            var carried = _round!.CarriedBy(player);
            // What they carried goes to their own bag, and the replay has to say so.
            if (_service!.Leave(player, _nowMs - _startMs) && carried >= 0) Remember(new PlayerView.Move { Who = seat, Kind = _kinds[carried], Bag = seat, To = PlayerView.None });
        }

        /// <summary>New bags and no clock, to look around for as long as people like.</summary>
        public void Deal(int nowMs)
        {
            _station = 0;
            Board(nowMs, false);
        }

        /// <summary>The match is over for good, and everybody waits in the room.</summary>
        public void Clear()
        {
            (_round, _service, _hearing, _station) = (null, null, null, 0);
            (_timed, _final) = (false, false);
            _bags.Clear();
            _finds.Clear();
        }

        public void StartMatch(int nowMs)
        {
            foreach (var seat in _seats) seat.Purse = new Purse();
            _gone.Clear();
            _station = 1;
            Board(nowMs, true);
        }

        /// <summary>Goes on to the next stage of the trials. Only in practice, where nobody else is waiting to speak.</summary>
        public void Skip(int nowMs)
        {
            if (_hearing == null || People >= _config.FewestPlayers) return;
            _hearing.Skip(nowMs);
            Tick(nowMs);
        }

        private void Board(int nowMs, bool timed)
        {
            _timed = timed;
            _final = _paid = false;
            _hearing = null;
            _deal = (_deal + 1) % 256;
            _finds = new List<PlayerView.Find>();
            _moves.Clear();
            _boarded = People;
            var free = Enumerable.Range(0, MaxSeats).Where(s => !_seats[s].Taken).Take(People < _config.FewestPlayers ? PracticeBags - People : 0).ToList();
            _who = Enumerable.Range(0, MaxSeats).Where(s => _seats[s].Taken || free.Contains(s)).ToList();
            _open = _who.Select(_ => PlayerView.None).ToArray();
            _names = _who.Select(s => _seats[s].Taken ? _seats[s].Person : "").ToList();
            var count = _who.Count;
            _special = timed ? Specials.Draw(_config, _station, _station > 1 ? _special : Special.None, _random) : Special.None;
            _now = Specials.For(_config, _special);
            _kinds = Shuffled(_config.ItemKinds).Take(count).ToArray();
            if (_special == Special.Dog && !_kinds.Any(k => ItemKinds.All[k].Trait == ItemTrait.Smelly))
            {
                var smelly = Enumerable.Range(0, _config.ItemKinds).Where(k => ItemKinds.All[k].Trait == ItemTrait.Smelly).ToList();
                _kinds[(int)(_random() * count)] = smelly[(int)(_random() * smelly.Count)];
            }
            var places = new List<PlayerView.Bag>();
            var used = Shuffled(TrainPlan.BagRooms.Count).Take(TrainPlan.BagRoomsInUse).Select(i => TrainPlan.BagRooms[i]).ToList();
            foreach (var turn in new[] { Shuffled(used.Count), Shuffled(used.Count) })
                foreach (var room in turn.Select(i => used[i]).Take(count - places.Count))
                {
                    var other = places.FindIndex(b => b.Room == room);
                    places.Add(new PlayerView.Bag { Room = room, Place = other >= 0 ? 1 - places[other].Place : _random() < 0.5 ? 0 : 1 });
                }
            _bags.Clear();
            for (var seat = 0; seat <= _who.Last(); seat++)
                _bags.Add(_who.Contains(seat) ? places[_who.IndexOf(seat)] : new PlayerView.Bag { Room = PlayerView.None });

            // Drawn for each kind, not for each owner, because the order of the trials shows it.
            var ties = ItemKinds.All.Select(_ => _random()).ToArray();
            var items = _kinds.Select(k => new ItemSetup(ItemKinds.All[k].Id, ItemKinds.All[k].Size, ItemKinds.All[k].Trait, ties[k])).ToList();
            var rooms = places.Select(b => b.Room).ToList();
            if (timed)
            {
                var tunnel = Between(_config.TunnelFromMs, _config.TunnelToMs);
                var brake = Between(tunnel + _now.TunnelMs + _now.BrakeAfterTunnelMs, _now.JourneyMs);
                _setup = new RoundSetup(rooms, items, Between(_config.NoticeFromMs, _config.NoticeToMs), tunnel, brake,
                    _station == _config.Stations, true, _random(), rooms.Select(_ => _random()).ToList(), _special);
                // Doors open again, so that every station starts the same.
                _closedDoors = 0;
            }
            else _setup = new RoundSetup(rooms, items, Never, Never, Never, false, false, 0, new double[0]);
            _round = new Round(_setup, _now);
            _service = new Service(_setup, _now, _round, timed && HasService ? Bells.Draw(_now, count, rooms, _setup.NoticeMs, _setup.TunnelMs, _random) : new List<Bell>());
            foreach (var seat in _seats) (seat.GestureUntilMs, seat.HandsUntilMs, seat.Offer, seat.GaveTo) = (nowMs, nowMs, PlayerView.None, PlayerView.None);
            // Not the numbers of what was heard: a phrase said while boarding must not look like an old one.
            _sounds.Clear();
            _itemRings = 0;
            // A stand-in who takes the chair of somebody who left starts with nothing: those coins wait for that person.
            foreach (var s in free.Where(s => !_passengers.Contains(s))) _seats[s].Purse = new Purse();
            _passengers = new Passengers(free, _random);
            _nowMs = nowMs;
            _startMs = timed ? nowMs + _config.BoardingMs : nowMs;
        }

        public void Tick(int nowMs)
        {
            _nowMs = nowMs;
            _sounds.RemoveAll(s => nowMs - s.Ms > SoundStaysMs);
            _lines.RemoveAll(l => nowMs - l.Ms > SoundStaysMs);
            if (_round == null || _final) return;
            if (_timed)
                foreach (var p in _passengers.All)
                {
                    var others = _who.Where(s => s != p.Seat).Select(s => (_seats[s].X, _seats[s].Z)).ToList();
                    p.Step(nowMs, View(p.Seat), others, (ask, index) => { MoveTo(p.Seat, p.X, p.Z, nowMs); return Try(p.Seat, ask, index, p.X, p.Z, nowMs); });
                    MoveTo(p.Seat, p.X, p.Z, nowMs);
                }
            RingItems(nowMs - _startMs);
            _service!.Advance(nowMs - _startMs);
            HearCloses();
            for (var i = 0; i < _who.Count; i++)
            {
                var s = _seats[_who[i]];
                if (_service.IsShown(i) && !s.WasShown) Hear(NoiseKind.NotSoup, s.X, s.Z, PlayerView.None);
                s.WasShown = _service.IsShown(i);
            }
            if (!_round.IsBraked) return;

            if (_hearing == null)
            {
                _hearing = new Hearing(_setup!, _round, _config, _startMs + _setup!.BrakeMs);
                _finds = Inspected(_round, _hearing.Inspection);
            }
            _hearing.Advance(nowMs);
            if (_hearing.Result != null && !_paid)
            {
                _paid = true;
                foreach (var purse in _seats.Select(s => s.Purse).Concat(_gone.Values)) purse.Last = Array.Empty<int>();
                var purses = Enumerable.Range(0, _who.Count).Select(PurseOf).ToList();
                for (var i = 0; i < _who.Count; i++)
                {
                    if (purses[i] is not { } purse) continue;
                    purse.Last = _hearing.CoinsOf(i, _service.Tips(i));
                    purse.Coins += purse.Last.Sum();
                    purse.HasPlayed = true;
                }
                for (var t = 0; t < _hearing.Convicted.Count; t++)
                {
                    var (owner, convicted) = (_hearing.Inspection.Trials[t], _hearing.Convicted[t]);
                    if (convicted < 0 || convicted == owner) continue;
                    if (purses[owner] is { } liar) liar.Lies++;
                    if (purses[convicted] is { } victim) victim.Wronged++;
                }
            }
            if (_hearing.Stage != Stage.Over) return;
            if (_station >= _config.Stations || IsTooFew)
            {
                _final = true;
                _away = _who.Where(s => !_seats[s].Taken && !_passengers.Contains(s)).Sum(s => 1 << s);
            }
            else
            {
                _station++;
                Board(nowMs, true);
            }
        }

        private bool IsTooFew => People == 0 || (_boarded >= _config.FewestPlayers && People < _config.FewestPlayers);

        // Whoever came back may be in another chair, and a stranger may be in theirs. None when nobody can say who it was.
        private Purse? PurseOf(int player)
        {
            var (seat, name) = (_seats[_who[player]], _names[player]);
            if (name != "") return _gone.TryGetValue(name, out var left) ? left : _seats.FirstOrDefault(s => s.Taken && s.Person == name)?.Purse;
            return seat.Taken && _hearing!.HasLeft(player) ? null : seat.Purse;
        }

        // By seat, up to the last one who counts: whoever played the last station, and whoever came back to a chair that did not. Somebody with two chairs is where they sit now.
        private IEnumerable<int> Picture()
        {
            bool Counts(int seat)
            {
                var s = _seats[seat];
                if (s.Taken) return _who.Contains(seat) || s.Purse.HasPlayed;
                return _who.Contains(seat) && !_seats.Any(o => o.Taken && o.Purse == s.Purse);
            }
            var last = Enumerable.Range(0, MaxSeats).Where(Counts).DefaultIfEmpty(-1).Last();
            return Enumerable.Range(0, last + 1).Select(seat => Counts(seat) ? _seats[seat].Purse.Coins : PlayerView.NotShown);
        }

        /// <summary>The seat with the most, or None. The first one of a tie: two names do not fit, and nobody loses anything.</summary>
        private int Most(Func<Purse, int> count)
        {
            var best = PlayerView.None;
            foreach (var (_, seat) in Picture().Select((coins, seat) => (coins, seat)).Where(p => p.coins != PlayerView.NotShown))
                if (count(_seats[seat].Purse) > (best < 0 ? 0 : count(_seats[best].Purse))) best = seat;
            return best;
        }

        /// <summary>From the bag, where the sound comes from, and only for whoever is near at this moment: walking up to an open bag makes no latch, and walking away does not close it.</summary>
        private void HearBag(int seat, int bit)
        {
            var place = TrainPlan.BagPlace(_bags[seat].Room, _bags[seat].Place);
            foreach (var near in _seats.Where(o => o.Taken && Distance(o.X, o.Z, place.X, place.Z) * 1000f <= _config.LatchHeardMm))
                near.Latches = near.Latches & ~(3 << bit) | (near.Latches + (1 << bit) & 3 << bit);
        }

        private void HearCloses()
        {
            for (var p = 0; p < _who.Count; p++)
            {
                var (was, now) = (_open[p], _round!.BagInUse(p));
                if (was >= 0 && was != now && !_round.IsBraked) HearBag(_who[was], MaxSeats * 2 + _who[was] * 2);
                _open[p] = now;
            }
        }

        // Rule 11. At fixed moments of the journey, because "20 s after it was taken" would tell when somebody took it.
        private void RingItems(int now)
        {
            while (_timed && (_itemRings + 1) * _config.ItemRingMs <= now)
            {
                var at = ++_itemRings * _config.ItemRingMs;
                // By kind: two that ring at once would otherwise be heard in the order of their owners.
                foreach (var item in Enumerable.Range(0, _kinds.Length).OrderBy(i => _kinds[i]))
                {
                    if (ItemKinds.All[_kinds[item]].Trait != ItemTrait.Noisy || !_round!.IsAwake(item)) continue;
                    var (x, z) = PlaceOf(item);
                    _service!.Ring(item, TrainPlan.RoomAt(x, z), at);
                    if (!_round.IsBraked) Hear(ItemKinds.All[_kinds[item]].Id == "alarm" ? NoiseKind.Alarm : NoiseKind.Item, x, z, PlayerView.None);
                }
            }
        }

        private (float X, float Z) PlaceOf(int item)
        {
            if (_round!.HolderOf(item) is var holder && holder >= 0) return (_seats[_who[holder]].X, _seats[_who[holder]].Z);
            var bag = _bags[_who[_round.BagOf(item)]];
            return TrainPlan.BagPlace(bag.Room, bag.Place);
        }

        // Each seat counts its own: a number that jumped would tell of a noise that was too far away to hear.
        private void Hear(NoiseKind kind, float x, float z, int who) => _sounds.Add((_nowMs,
            new PlayerView.Sound { Kind = kind, X = (int)MathF.Round(x * 10f), Z = (int)MathF.Round(z * 10f), Who = who },
            _seats.Select(s => s.Taken && Distance(s.X, s.Z, x, z) * 1000f <= HeardMm(kind) ? ++s.SoundsHeard : 0).ToArray()));

        private int HeardMm(NoiseKind kind) => kind switch
        {
            NoiseKind.Whistle => _config.WhistleHeardMm, NoiseKind.Knock => _config.KnockHeardMm, NoiseKind.Item or NoiseKind.Alarm => _config.ItemRingHeardMm, _ => _config.ShoutHeardMm
        };

        public Phase Phase => _round == null ? Phase.None : _final ? Phase.Final : !_timed ? Phase.Free : _nowMs < _startMs ? Phase.Boarding : _round.IsBraked ? Phase.Braked : Phase.Journey;

        // Sorted by kind, because the order of the round follows the owners.
        private List<PlayerView.Find> Inspected(Round round, Inspection inspection)
        {
            var finds = new List<PlayerView.Find>();
            foreach (var bag in inspection.OpenedBags)
            {
                var inside = Enumerable.Range(0, _kinds.Length).Where(i => round.BagOf(i) == bag).Select(i => _kinds[i]).OrderBy(k => k).DefaultIfEmpty(PlayerView.None);
                finds.AddRange(inside.Select(kind => new PlayerView.Find { Bag = _who[bag], Person = PlayerView.None, Kind = kind }));
            }
            for (var i = 0; i < _who.Count; i++)
                if (round.CarriedBy(i) is var item && item >= 0) finds.Add(new PlayerView.Find { Bag = PlayerView.None, Person = _who[i], Kind = _kinds[item] });
            return finds;
        }

        private int Between(int from, int to) => from + (int)(_random() * (to - from + 1));

        // Somebody with a changed game can say that they are anywhere. The host only follows as fast as people run.
        private (float X, float Z) Followed(Seat s, float x, float z, int nowMs)
        {
            var most = _config.CatchUpMm / 1000f;
            // Between stations the game itself puts people in other places.
            if (_config.FastestMmPerSecond <= 0 || Phase != Phase.Journey || s.Leash > most) (s.Leash, s.MovedMs) = (Phase == Phase.Journey ? most : float.MaxValue, nowMs);
            if (Phase != Phase.Journey || _config.FastestMmPerSecond <= 0) return (x, z);
            s.Leash = MathF.Min(most, s.Leash + (nowMs - s.MovedMs) * _config.FastestMmPerSecond / 1e6f);
            s.MovedMs = nowMs;
            var away = Distance(x, z, s.X, s.Z);
            // Not a number.
            if (!(away >= 0f)) return (s.X, s.Z);
            var reach = s.Leash + StoodMs * (_config.FastestMmPerSecond / 1e6f);
            var part = away <= reach ? 1f : reach / away;
            // Never a little below zero, by rounding: whoever then stood still would be nowhere, for zero divides it.
            s.Leash = MathF.Max(0f, s.Leash - away * part);
            return (s.X + (x - s.X) * part, s.Z + (z - s.Z) * part);
        }

        public void MoveTo(int seat, float x, float z, int nowMs)
        {
            var s = _seats[seat];
            // Outside the train, or not a number: only a changed game says that, and from out there no wall is in the way of its eyes. It counts as standing still, for whoever says nothing must not keep a bag open either.
            if (TrainPlan.RoomAt(x, z) < 0) (x, z) = (s.X, s.Z);
            (x, z) = Followed(s, x, z, nowMs);
            s.X = x;
            s.Z = z;
            if (_round == null || !_who.Contains(seat) || (_round.BagInUse(_who.IndexOf(seat)) < 0 && _service!.Serving(_who.IndexOf(seat)) < 0)) return;
            var away = Distance(x, z, s.StoodX, s.StoodZ);
            s.Arrived |= away < StillTolerance / 2 || nowMs - s.AskedMs > CatchUpMs;
            if (s.Arrived && away > StillTolerance) _service!.Walk(_who.IndexOf(seat), nowMs - _startMs);
        }

        /// <param name="index">A doorway, the seat of a bag's owner, an item kind, or the seat voted for or whose lid to lift, by what is asked.</param>
        /// <param name="x">Where the player says they are.</param>
        /// <param name="z">Where the player says they are.</param>
        /// <returns>False when it is not allowed. Then nothing changes.</returns>
        /// <summary>For a film: a stand-in votes as the story needs. Do refuses to act for a chair where nobody sits.</summary>
        public bool VoteAs(int seat, int candidate, int nowMs) => _passengers.Contains(seat) && _hearing != null && _hearing.Vote(_who.IndexOf(seat), _who.IndexOf(candidate), nowMs);

        public bool Do(int seat, Ask ask, int index, float x, float z, int nowMs)
        {
            if (seat < 0 || seat >= MaxSeats || !_seats[seat].Taken) return false;
            Tick(nowMs);
            return Try(seat, ask, index, x, z, nowMs);
        }

        private bool Try(int seat, Ask ask, int index, float x, float z, int nowMs)
        {
            if (ask == Ask.Vote) return _hearing != null && _hearing.Vote(_who.IndexOf(seat), _who.IndexOf(index), nowMs);
            if (ask == Ask.Say) return Say(seat, index);
            if (ask == Ask.Gesture) return Gesture(seat, index);
            // People sit still while they board and once the train brakes.
            if (Phase == Phase.Boarding || Phase == Phase.Braked || Phase == Phase.Final) return false;
            var s = _seats[seat];
            // Written this way round, a place that is not a number is refused too.
            if (!(Distance(x, z, s.X, s.Z) <= ClaimTolerance)) return false;
            // Nor on the other side of a wall. A door may have closed behind them a moment ago.
            if (ask != Ask.Door && !TrainPlan.MaySee(s.X, s.Z, x, z, _closedDoors)) return false;
            if (ask == Ask.Door)
            {
                var wanted = index >> Limits.DoorWantedBit;
                if (wanted < 0 || wanted > 2) return false;
                index &= (1 << Limits.DoorWantedBit) - 1;
                if (index >= TrainPlan.Doorways.Count) return false;
                var door = TrainPlan.Doorways[index];
                if (!door.HasDoor || Distance(x, z, door.X, door.Z) > Limits.DoorReach) return false;
                // Not through a wall.
                var room = TrainPlan.RoomAt(x, z);
                if (room != door.A && room != door.B) return false;
                // Two people at one door, or one who presses again before the answer comes, want the same and not the opposite.
                if (wanted == 0 || wanted - 1 != (_closedDoors >> index & 1)) _closedDoors ^= 1 << index;
                return true;
            }

            if (_round == null || !_who.Contains(seat)) return false;
            if (ask == Ask.Noise) return Shout(seat, index, x, z, nowMs);
            if (ask == Ask.Give) return Offer(seat, index, x, z);
            if (ask == Ask.Accept) return Accept(seat, index, x, z, nowMs - _startMs);
            if (ask == Ask.OpenBag)
            {
                if (!_who.Contains(index)) return false;
                var place = TrainPlan.BagPlace(_bags[index].Room, _bags[index].Place);
                // Rule 22 of docs/MECANICAS.md. The room too, or a changed game could reach through a wall.
                if (TrainPlan.RoomAt(x, z) != _bags[index].Room || Distance(x, z, place.X, place.Z) * 1000f > _config.BagReachMm) return false;
            }
            if (ask == Ask.TakeTray && !HasService) return false;
            if ((ask == Ask.TakeTray || ask == Ask.ReturnTray) && !IsNear(x, z, TrainPlan.Restaurant, TrainPlan.Counter, _config.ServiceReachMm)) return false;
            if (ask == Ask.Lift && !IsInReach(x, z, index, _config.LidReachMm)) return false;
            if (ask == Ask.Serve)
            {
                index = TrainPlan.RoomAt(x, z);
                var bell = _service!.AllBells.FirstOrDefault(b => b.IsRinging && b.Bell.Room == index);
                if (bell == null || !IsNear(x, z, index, TrainPlan.ServicePlace(index, bell.Bell.Kind), _config.ServiceReachMm)) return false;
            }
            if (!Act(seat, ask, index, nowMs - _startMs)) return false;
            if (ask == Ask.OpenBag) HearBag(index, index * 2);
            HearCloses();
            if (ask == Ask.OpenBag || ask == Ask.Serve) (s.StoodX, s.StoodZ, s.Arrived, s.AskedMs) = (x, z, false, nowMs);
            return true;
        }

        private bool Say(int seat, int index)
        {
            var (phrase, about, room) = Saying.Unpack(index);
            if (_round == null || !_who.Contains(seat) || phrase > Phrase.WasServing || _nowMs < _seats[seat].SilentUntilMs) return false;
            if (Saying.NeedsPerson(phrase) ? !_who.Contains(about) || about == seat : about != PlayerView.None) return false;
            if (Saying.NeedsRoom(phrase) ? room < 0 || room >= TrainPlan.Rooms.Count : room != PlayerView.None) return false;
            var me = _seats[seat];
            me.SilentUntilMs = _nowMs + _config.PhraseGapMs;
            var reach = Phase != Phase.Journey && Phase != Phase.Free ? float.PositiveInfinity : _round.IsDark(_nowMs - _startMs) ? _config.VoiceInTunnelMm : _config.VoiceHeardMm;
            _lines.Add((_nowMs, new PlayerView.Line { Who = seat, Phrase = phrase, About = about, Room = room },
                _seats.Select(s => s.Taken && Distance(s.X, s.Z, me.X, me.Z) * 1000f <= reach ? ++s.LinesHeard : 0).ToArray()));
            return true;
        }

        /// <param name="index">The gesture, and for pointing also how high, in degrees from -90 to 90, times 8.</param>
        private bool Gesture(int seat, int index)
        {
            var kind = (GestureKind)(index & 7);
            var pitch = index >> 3;
            if (_round == null || !_who.Contains(seat) || kind == GestureKind.None || kind > GestureKind.Shrug || pitch < -90 || pitch > 90) return false;
            if (Phase != Phase.Journey && Phase != Phase.Free && (kind != GestureKind.Point || Phase != Phase.Braked)) return false;
            var s = _seats[seat];
            (s.Hands, s.HandsUntilMs, s.Pitch) = (kind, _nowMs + _config.HandsMs, kind == GestureKind.Point ? pitch : 0);
            return true;
        }

        /// <summary>Everybody near hears it, whether it counts or not.</summary>
        private bool Shout(int seat, int kind, float x, float z, int nowMs)
        {
            if (kind < 0 || kind >= (int)NoiseKind.Item || nowMs < _seats[seat].QuietUntilMs) return false;
            _seats[seat].QuietUntilMs = nowMs + _config.NoiseGapMs;
            _service!.Noise(_who.IndexOf(seat), TrainPlan.RoomAt(x, z), nowMs - _startMs);
            Hear((NoiseKind)kind, x, z, seat);
            return true;
        }

        private bool Offer(int seat, int to, float x, float z)
        {
            var player = _who.IndexOf(seat);
            if (to == seat || _round!.CarriedBy(player) < 0 || _service!.IsShown(player) || !IsInReach(x, z, to, _config.HandOverMm) || !_seats[to].Taken) return false;
            (_seats[seat].Offer, _seats[seat].OfferUntilMs) = (to, _nowMs + _config.OfferMs);
            return true;
        }

        private bool HasOffer(int from, int to) => from >= 0 && from < MaxSeats && _seats[from].Offer == to && _nowMs < _seats[from].OfferUntilMs && _who.Contains(from) && _round!.CarriedBy(_who.IndexOf(from)) >= 0;

        private bool Accept(int seat, int from, float x, float z, int now)
        {
            if (!HasOffer(from, seat) || !IsInReach(x, z, from, _config.HandOverMm)) return false;
            int giver = _who.IndexOf(from), taker = _who.IndexOf(seat), kind = _kinds[_round!.CarriedBy(giver)];
            var wasUnder = _service!.TrayOf(giver) == Tray.Item;
            if (!_service.Pass(giver, taker, true, now)) return false;
            (_seats[from].Offer, _seats[from].GaveTo, _seats[from].GaveUntilMs) = (PlayerView.None, seat, GestureEnds());
            // Rule 39, for both trays.
            if (wasUnder) (_seats[from].Gesture, _seats[from].GestureUntilMs) = (kind, GestureEnds());
            if (_service.TrayOf(taker) == Tray.Item) (_seats[seat].Gesture, _seats[seat].GestureUntilMs) = (kind, GestureEnds());
            Remember(new PlayerView.Move { Who = from, Kind = kind, Bag = PlayerView.None, To = seat });
            return true;
        }

        private static bool IsNear(float x, float z, int room, (float X, float Z) place, int reachMm) =>
            TrainPlan.RoomAt(x, z) == room && Distance(x, z, place.X, place.Z) * 1000f <= reachMm;

        // In the same room, or straight through an open doorway.
        private bool IsInReach(float x, float z, int target, int reachMm)
        {
            if (!_who.Contains(target)) return false;
            var (other, reach) = (_seats[target], reachMm / 1000f);
            if (!(Distance(x, z, other.X, other.Z) <= reach)) return false;
            int here = TrainPlan.RoomAt(x, z), there = TrainPlan.RoomAt(other.X, other.Z);
            if (here == there) return here >= 0;
            return Enumerable.Range(0, TrainPlan.Doorways.Count).Any(i => (_closedDoors >> i & 1) == 0 && TrainPlan.Doorways[i] is var d
                && ((d.A == here && d.B == there) || (d.A == there && d.B == here)) && IsThrough(d, x, z, other.X, other.Z));
        }

        private static bool IsThrough(Doorway d, float x, float z, float x2, float z2)
        {
            // Across the wall of the doorway, and along it.
            var (across, across2, along, along2, wall, middle) = d.WallAlongX ? (z, z2, x, x2, d.Z, d.X) : (x, x2, z, z2, d.X, d.Z);
            var part = across == across2 ? 0f : (wall - across) / (across2 - across);
            return MathF.Abs(along + (along2 - along) * part - middle) <= TrainPlan.DoorWidth / 2;
        }

        // What the rules say, wherever the player is.
        private bool Act(int seat, Ask ask, int index, int now)
        {
            var player = _who.IndexOf(seat);
            var bag = _round!.BagInUse(player);
            var carried = _round.CarriedBy(player);
            var wasUnder = _service!.TrayOf(player) == Tray.Item;
            var done = ask switch
            {
                Ask.OpenBag => _service.Open(player, _who.IndexOf(index), now),
                Ask.CloseBag => _service.Close(player, now),
                Ask.Take => _service.Take(player, Array.IndexOf(_kinds, index), now),
                Ask.Put => _service.Put(player, now),
                Ask.TakeTray => _service.TakeTray(player, now),
                Ask.ReturnTray => _service.ReturnTray(player, now),
                Ask.Cover => _service.Cover(player, now),
                Ask.Uncover => _service.Uncover(player, now),
                Ask.Lift => _service.Lift(player, _who.IndexOf(index), now),
                Ask.Serve => _service.Serve(player, index, now),
                _ => false
            };
            if (done && (ask == Ask.Take || ask == Ask.Put))
                Remember(new PlayerView.Move { Who = seat, Kind = ask == Ask.Take ? index : _kinds[carried], Bag = _who[bag], Out = ask == Ask.Take, To = PlayerView.None });
            // Rule 39: the lid hides the trip, and not the act.
            var isUnder = _service.TrayOf(player) == Tray.Item;
            if (done && wasUnder != isUnder) (_seats[seat].Gesture, _seats[seat].GestureUntilMs) = (_kinds[isUnder ? _round.CarriedBy(player) : carried], GestureEnds());
            return done;
        }

        // Rule 39: a gesture made in the tunnel is never seen, not even when the light comes back a moment later.
        private int GestureEnds() => _round!.IsDark(_nowMs - _startMs) ? _nowMs : _nowMs + _config.GestureMs;

        // For the replay. Taking an item out and putting it back many times counts once, so that nobody can fill the list to hide the truth.
        private void Remember(PlayerView.Move move)
        {
            _moves.Add(move);
            var same = Enumerable.Range(0, _moves.Count).Where(i => _moves[i].Kind == move.Kind).ToList();
            if (same.Count >= 4 && _moves[same[^1]].Equals(_moves[same[^3]]) && _moves[same[^2]].Equals(_moves[same[^4]]))
            {
                _moves.RemoveAt(same[^1]);
                _moves.RemoveAt(same[^2]);
            }
            else if (same.Count > MovesPerItem) _moves.RemoveAt(same[0]);
        }

        /// <summary>Whether the voice of one seat reaches another. Doors only make it duller. Outside a journey everybody hears everybody.</summary>
        public bool Hears(int listener, int speaker)
        {
            if (speaker == Limits.WatcherSeat) return false;
            if (listener < 0 || speaker < 0 || listener > Limits.WatcherSeat || speaker >= MaxSeats || (Phase != Phase.Journey && Phase != Phase.Free)) return true;
            var (a, b) = (_seats[listener], _seats[speaker]);
            return Distance(a.X, a.Z, b.X, b.Z) * 1000f <= (_round!.IsDark(_nowMs - _startMs) ? _config.VoiceInTunnelMm : _config.VoiceHeardMm);
        }

        /// <summary>What this player may know now.</summary>
        public PlayerView View(int viewer)
        {
            var view = new PlayerView { ClosedDoors = _closedDoors, Phase = Phase, Deal = _deal, Night = Night };
            if (_round == null) return view;
            if (_timed) (view.Station, view.Stations, view.Special) = (_station, _hearing?.Result != null && IsTooFew ? _station : _config.Stations, _special);
            (view.NoticeBag, view.IsSealed, view.IsDark) = (_round.NoticeBag < 0 ? PlayerView.None : _who[_round.NoticeBag], _round.IsSealed, _round.IsDark(_nowMs - _startMs));
            view.IsTunnelNear = Phase == Phase.Journey && _nowMs - _startMs is var journey && journey < _setup!.TunnelMs && journey >= _setup.TunnelMs - _config.TunnelNoticeMs;
            view.Left = Phase == Phase.Boarding ? SecondsTo(_startMs) : Phase == Phase.Journey && _round.NoticeBag >= 0 && !_round.IsSealed ? SecondsTo(_startMs + _setup!.NoticeMs + _config.NoticeToSealMs)
                : _hearing != null && !_final ? SecondsTo(_hearing.EndMs) : 0;
            view.Latches = _seats[viewer].Latches;
            view.Finds.AddRange(_finds);
            view.Bags.AddRange(_bags);
            if (_timed) view.Passengers.AddRange(_passengers.All.Select(p => new PlayerView.Passenger { Seat = p.Seat, X = (int)MathF.Round(p.X * 100f), Z = (int)MathF.Round(p.Z * 100f), Yaw = (int)MathF.Round(p.Yaw) }));
            if (Phase == Phase.Final || (Phase == Phase.Boarding && _station > 1))
            {
                view.Coins.AddRange(_bags.Select((_, seat) => _seats[seat].Purse.Last.Sum()));
                view.Totals.AddRange(Phase == Phase.Final ? Picture() : _bags.Select((_, seat) => _seats[seat].Purse.Coins));
                if (viewer < _bags.Count) view.MyCoins.AddRange(_seats[viewer].Purse.Last);
            }
            if (Phase == Phase.Final) (view.BestLiar, view.Victim, view.Away) = (Most(p => p.Lies), Most(p => p.Wronged), _away);

            var me = _seats[viewer];
            // Lamps are lit for whoever has the open doors between them. People, bags and hands need a clear line.
            var inSight = TrainPlan.OpenTo(TrainPlan.RoomAt(me.X, me.Z), _closedDoors);
            bool Sees(float x, float z) => !view.IsDark && TrainPlan.MaySee(me.X, me.Z, x, z, _closedDoors);
            for (var seat = 0; seat < _bags.Count; seat++)
            {
                var person = new PlayerView.Person { InHand = PlayerView.None, AtBag = PlayerView.None, OnTray = PlayerView.None, GaveTo = PlayerView.None };
                var player = _who.IndexOf(seat);
                if (player >= 0)
                {
                    var s = _seats[seat];
                    var here = s.Taken || _passengers.Contains(seat);
                    var seen = here && TrainPlan.RoomAt(s.X, s.Z) >= 0 && Sees(s.X, s.Z);
                    var heard = here && Distance(me.X, me.Z, s.X, s.Z) * 1000f <= _config.LatchHeardMm;
                    var item = _round.CarriedBy(player);
                    if (seen && _nowMs < s.HandsUntilMs) (person.Gesture, person.Pitch) = (s.Hands, s.Pitch);
                    var tray = _service!.TrayOf(player);
                    // The inspector takes the lids off.
                    var isOpen = tray == Tray.Item && _round.IsBraked;
                    if (seen && item >= 0 && (isOpen || (tray != Tray.Item && (_service.IsShown(player) || ItemKinds.All[_kinds[item]].Size == ItemSize.Large)))) person.InHand = _kinds[item];
                    if (seen && _hearing == null)
                    {
                        person.HasTray = tray != Tray.None;
                        person.IsServing = _service.Serving(player) >= 0;
                        person.Smells = item >= 0 && Has(item, ItemTrait.Smelly);
                        if (_nowMs < s.GaveUntilMs) person.GaveTo = s.GaveTo;
                        if (_service.IsLidOpen(player, _nowMs - _startMs)) person.OnTray = tray == Tray.Item ? _kinds[item] : tray == Tray.Soup ? PlayerView.Soup : PlayerView.Empty;
                        else if (person.HasTray && _nowMs < s.GestureUntilMs) person.OnTray = s.Gesture;
                    }
                    // After the brake everybody stands together, and what somebody was doing behind a door waits for the replay.
                    // A latch has no name: whoever only hears it is told of the bag, and not of the hands.
                    if (_hearing == null && _round.BagInUse(player) is var bag && bag >= 0)
                    {
                        if (seen || seat == viewer) person.AtBag = _who[bag];
                        else if (heard) view.HeardAt += 1 << _who[bag] * 3;
                    }
                    // On trial, everyone's hands are on the table.
                    if (seen || seat == viewer || _hearing != null)
                        for (var i = 0; i < _kinds.Length; i++)
                            if ((_round.StainsOf(player) >> i & 1) != 0) person.Stains |= ItemKinds.All[_kinds[i]].Stain;
                }
                view.People.Add(person);
            }
            foreach (var bell in _service!.AllBells)
            {
                if (!bell.IsRinging && bell.ServedMs < 0 && bell.ComplainedMs < 0) continue;
                var now = bell.IsRinging ? BellNow.Ringing : bell.ServedMs >= 0 ? BellNow.Served : BellNow.Complained;
                var place = TrainPlan.ServicePlace(bell.Bell.Room, bell.Bell.Kind);
                var seesIt = Sees(place.X, place.Z);
                view.Rings.Add(new PlayerView.Ring
                {
                    Room = bell.Bell.Room, Kind = bell.Bell.Kind, Now = now, Left = now == BellNow.Ringing ? SecondsLeft(bell) : 0,
                    ServedBy = seesIt ? bell.ServedBy.Aggregate(0, (seats, p) => seats | 1 << _who[p]) : 0
                });
            }
            if (TrainPlan.MaySee(me.X, me.Z, TrainPlan.Counter.X, TrainPlan.Counter.Z, _closedDoors)) view.TraysLeft = HasService ? _service.TraysLeft : 0;
            for (var item = 0; item < _kinds.Length && !view.IsDark && _hearing == null; item++)
            {
                if (_round.HolderOf(item) >= 0) continue;
                var bag = _who[_round.BagOf(item)];
                var place = TrainPlan.BagPlace(_bags[bag].Room, _bags[bag].Place);
                if (!Sees(place.X, place.Z)) continue;
                if (Has(item, ItemTrait.Alive)) view.Shaking |= 1 << bag;
            }
            foreach (var (_, sound, ids) in _sounds)
            {
                if (ids[viewer] == 0) continue;
                var heard = sound;
                heard.Id = ids[viewer];
                if (sound.Who >= 0 && sound.Who != viewer && !Sees(_seats[sound.Who].X, _seats[sound.Who].Z)) heard.Who = PlayerView.None;
                view.Sounds.Add(heard);
            }
            foreach (var (_, line, ids) in _lines)
            {
                if (ids[viewer] == 0) continue;
                var heard = line;
                heard.Id = ids[viewer];
                view.Lines.Add(heard);
            }
            // Through the glass over a closed door the lamp still shows.
            foreach (var door in TrainPlan.Doorways)
                if (door.WallAlongX && TrainPlan.RoomAt(me.X, me.Z) is var here && (door.A == here || door.B == here)) inSight |= 1 << door.A | 1 << door.B;
            if (!_round.IsBraked)
                foreach (var pair in _round.NoticeBag < 0 ? _round.PointsBeforeNotice : _round.PointsAfterNotice)
                    if ((inSight >> pair.Key & 1) != 0) view.Lamps.Add(new PlayerView.Unrest { Room = pair.Key, Points = pair.Value });
            if (_hearing != null) Tell(view, _hearing, _who.IndexOf(viewer));
            var mine = _who.IndexOf(viewer);
            if (mine < 0 || !(me.Taken || _passengers.Contains(viewer)) || _round.HasLeft(mine) || (_hearing != null && _hearing.HasLeft(mine))) return view;

            view.MyItem = _kinds[mine];
            view.Carried = _round.CarriedBy(mine) is var carried && carried >= 0 ? _kinds[carried] : PlayerView.None;
            view.MyBagInUse = _round.BagInUse(mine) is var open && open >= 0 ? _who[open] : PlayerView.None;
            view.IsBagOpen = _round.IsBagOpen(mine);
            (view.MyTray, view.IsWaiting, view.IsShown, view.MyTips) = (_service.TrayOf(mine), _service.IsWaitingForSecond(mine), _service.IsShown(mine), _service.Tips(mine));
            view.MyNoise = _round.NoiseSpent(mine);
            if (!_round.IsBraked)
            {
                if (HasOffer(viewer, me.Offer)) view.MyOffer = me.Offer;
                view.OfferFrom = Enumerable.Range(0, MaxSeats).Where(s => HasOffer(s, viewer)).DefaultIfEmpty(PlayerView.None).First();
            }
            // Bells ring in the order of the list, so those that rang are the first ones.
            if (_service.Serving(mine) is var serving && serving >= 0) view.MyRing = serving;
            if (view.IsBagOpen)
                view.Contents.AddRange(Enumerable.Range(0, _kinds.Length).Where(i => _round.BagOf(i) == _round.BagInUse(mine)).Select(i => _kinds[i]).OrderBy(k => k));
            return view;
        }

        private int SecondsTo(int ms) => Math.Max(0, (ms - _nowMs + 999) / 1000);

        // Rule 45: a trait sleeps until the item leaves the bag where it started.
        private bool Has(int item, ItemTrait trait) => ItemKinds.All[_kinds[item]].Trait == trait && _round!.IsAwake(item);

        // The tunnel stops the clock of whoever was already ringing.
        private int SecondsLeft(Service.BellState bell)
        {
            var now = _nowMs - _startMs;
            var tunnelEnd = _setup!.TunnelMs + _now.TunnelMs;
            var stopped = bell.ComplaintMs - bell.Bell.RingMs > _config.BellPatienceMs && now < tunnelEnd ? tunnelEnd - Math.Max(now, _setup.TunnelMs) : 0;
            return (bell.ComplaintMs - now - stopped + 999) / 1000;
        }

        private void Tell(PlayerView view, Hearing hearing, int viewer)
        {
            var trials = hearing.Inspection.Trials;
            (view.Stage, view.Trial, view.Trials) = (hearing.Stage, hearing.Trial, trials.Count);
            for (var t = 0; t < hearing.Convicted.Count; t++)
                view.Verdicts.Add(new PlayerView.Verdict { Kind = _kinds[trials[t]], Convicted = hearing.Convicted[t] < 0 ? PlayerView.None : _who[hearing.Convicted[t]] });
            if (hearing.Stage == Stage.Guessing || hearing.Stage == Stage.Discussion || hearing.Stage == Stage.Voting)
            {
                var item = hearing.ItemOnTrial;
                view.TrialKind = _kinds[item];
                view.Accused = _who[_round!.HolderOf(item) >= 0 ? _round.HolderOf(item) : _round.BagOf(item)];
                // Whoever sits down in the chair of somebody who left must not see that vote.
                if (viewer >= 0 && !hearing.HasLeft(viewer) && (hearing.Stage == Stage.Guessing ? hearing.Guesses : hearing.Votes)[hearing.Trial][viewer] is var vote && vote >= 0) view.MyVote = _who[vote];
            }
            if (hearing.Result == null) return;

            view.Truths.AddRange(_kinds.Select((kind, owner) => new PlayerView.Truth { Kind = kind, Owner = _who[owner] }).OrderBy(t => t.Kind));
            view.Moves.AddRange(_moves);
            for (var t = 0; t < trials.Count; t++)
                for (var p = 0; p < _who.Count; p++)
                    if (hearing.Votes[t][p] >= 0) view.Votes.Add(new PlayerView.Vote { Kind = _kinds[trials[t]], Who = _who[p], For = _who[hearing.Votes[t][p]] });
        }

        private static float Distance(float x, float z, float x2, float z2) => MathF.Sqrt((x - x2) * (x - x2) + (z - z2) * (z - z2));

        private List<int> Shuffled(int count)
        {
            var list = Enumerable.Range(0, count).ToList();
            for (var i = count - 1; i > 0; i--)
            {
                var j = (int)(_random() * (i + 1));
                (list[i], list[j]) = (list[j], list[i]);
            }
            return list;
        }
    }
}
