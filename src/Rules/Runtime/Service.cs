using System;
using System.Collections.Generic;
using System.Linq;

namespace NotMyBag.Rules
{
    public enum Tray { None, Soup, Empty, Item }

    /// <summary>
    /// The journey with bells, trays and tips, on top of Round. Host only, like Round. Every command of a player goes through
    /// here, because most of them also touch the service. Who stands where is for the caller to check.
    /// The numbered rules are those of docs/MECANICAS.md, section 14.
    /// </summary>
    public sealed class Service
    {
        private const int Never = int.MaxValue, Nothing = -1;

        private sealed class PlayerState
        {
            public Tray Tray;
            public int Bell = Nothing;      // the bell being served
            public int DoneMs = Never;      // Never while waiting for a second person
            public int Order;
            public int ShownUntilMs = Nothing;
            public int LiftedMs = Nothing;
            public int Tips;
        }

        /// <summary>How a bell is going.</summary>
        public sealed class BellState
        {
            internal BellState(Bell bell) { Bell = bell; }
            public Bell Bell { get; }
            public bool IsRinging { get; internal set; }
            public int ComplaintMs { get; internal set; } = Never;
            public int ServedMs { get; internal set; } = Nothing;
            public int ComplainedMs { get; internal set; } = Nothing;
            public IReadOnlyList<int> ServedBy { get; internal set; } = Array.Empty<int>();
        }

        private readonly RoundSetup _setup;
        private readonly RulesConfig _config;
        private readonly PlayerState[] _players;
        private readonly BellState[] _bells;
        private int _order;

        public Service(RoundSetup setup, RulesConfig config, Round round, IReadOnlyList<Bell> bells)
        {
            _setup = setup;
            _config = config;
            Round = round;
            _players = Enumerable.Range(0, setup.PlayerCount).Select(_ => new PlayerState()).ToArray();
            _bells = bells.Select(b => new BellState(b)).ToArray();
        }

        public Round Round { get; }
        public IReadOnlyList<BellState> AllBells => _bells;
        public Tray TrayOf(int player) => _players[player].Tray;
        /// <summary>The bell this player is serving, or -1.</summary>
        public int Serving(int player) => _players[player].Bell;
        public bool IsWaitingForSecond(int player) => _players[player].Bell >= 0 && _players[player].DoneMs == Never;
        public int DoneMs(int player) => _players[player].DoneMs;
        /// <summary>Rule 41: the item that was served instead of soup is in the hand for all to see.</summary>
        public bool IsShown(int player) => _players[player].ShownUntilMs != Nothing;
        public bool IsLidOpen(int player, int nowMs) => _players[player].LiftedMs is var at && at != Nothing && nowMs - at < _config.LidOpenMs;
        public int Tips(int player) => Round.HasLeft(player) ? 0 : _players[player].Tips * _config.Tip * (_setup.IsLastStation ? _config.LastStationMultiplier : 1);
        public int TraysLeft => (_players.Length >= _config.TraysFullFrom ? _config.TraysFull : _config.Trays) - _players.Count(p => p.Tray != Tray.None);

        /// <summary>Rule 44, for every moment up to now: clock, bags and services that finish, complaints, bells.</summary>
        public void Advance(int nowMs)
        {
            while (NextMs() is var t && t <= nowMs && t < _setup.BrakeMs)
            {
                Round.Advance(t);
                foreach (var p in _players) if (p.ShownUntilMs != Nothing && p.ShownUntilMs <= t) p.ShownUntilMs = Nothing;
                foreach (var p in _players.Where(p => p.DoneMs <= t).OrderBy(p => p.Order).ToList()) if (p.DoneMs <= t) Finish(p, t);
                foreach (var bell in _bells.Where(b => b.IsRinging && b.ComplaintMs <= t))
                {
                    bell.ComplainedMs = t;
                    Round.Complain(bell.Bell.Room, t);
                    End(bell);
                }
                foreach (var bell in _bells.Where(b => b.ComplaintMs == Never && b.Bell.RingMs <= t))
                {
                    bell.IsRinging = true;
                    bell.ComplaintMs = Bells.ComplaintMs(_config, bell.Bell.RingMs, _setup.TunnelMs);
                }
            }
            Round.Advance(nowMs);
        }

        private int NextMs()
        {
            var next = Never;
            foreach (var p in _players)
            {
                next = Math.Min(next, p.DoneMs);
                if (p.ShownUntilMs != Nothing) next = Math.Min(next, p.ShownUntilMs);
            }
            foreach (var b in _bells)
                if (b.ComplaintMs == Never) next = Math.Min(next, b.Bell.RingMs); else if (b.IsRinging) next = Math.Min(next, b.ComplaintMs);
            return next;
        }

        /// <summary>Walking stops whatever the hands were doing.</summary>
        public bool Walk(int player, int nowMs)
        {
            if (!IsHere(player, nowMs)) return false;
            Round.Close(player, nowMs);
            Stop(player);
            return true;
        }

        public bool Open(int player, int bag, int nowMs)
        {
            if (!IsFree(player, nowMs) || !Round.Open(player, bag, nowMs)) return false;
            Stop(player);
            return true;
        }

        public bool Close(int player, int nowMs) => IsFree(player, nowMs) && Round.Close(player, nowMs);

        public bool Take(int player, int item, int nowMs)
        {
            if (!IsFree(player, nowMs) || !Round.Take(player, item, nowMs)) return false;
            Received(player);
            return true;
        }

        public bool Put(int player, int nowMs)
        {
            if (!IsFree(player, nowMs) || !Round.Put(player, nowMs)) return false;
            GaveAway(player);
            return true;
        }

        public bool Pass(int player, int to, bool accepted, int nowMs)
        {
            if (!IsFree(player, nowMs) || !Round.Pass(player, to, accepted, nowMs)) return false;
            GaveAway(player);
            Received(to);
            return true;
        }

        public bool Noise(int player, int room, int nowMs)
        {
            Advance(nowMs);
            return Round.Noise(player, room, nowMs);
        }

        public bool Ring(int item, int room, int nowMs)
        {
            Advance(nowMs);
            return Round.Ring(item, room, nowMs);
        }

        public bool Leave(int player, int nowMs)
        {
            Advance(nowMs);
            if (!Round.Leave(player, nowMs)) return false;
            Stop(player);
            _players[player].Tray = Tray.None;
            _players[player].LiftedMs = _players[player].ShownUntilMs = Nothing;
            return true;
        }

        /// <summary>At the counter: takes a tray with soup, or fills an empty one.</summary>
        public bool TakeTray(int player, int nowMs)
        {
            if (!IsFree(player, nowMs)) return false;
            var p = _players[player];
            if (p.Tray == Tray.Soup || p.Tray == Tray.Item || (p.Tray == Tray.None && TraysLeft <= 0)) return false;
            p.Tray = Tray.Soup;
            Received(player);
            return true;
        }

        /// <summary>At the counter.</summary>
        public bool ReturnTray(int player, int nowMs)
        {
            if (!IsFree(player, nowMs) || _players[player].Tray == Tray.None || _players[player].Tray == Tray.Item) return false;
            DropTray(_players[player]);
            return true;
        }

        public bool Cover(int player, int nowMs)
        {
            if (!IsFree(player, nowMs) || Round.CarriedBy(player) < 0 || _players[player].Tray == Tray.None || _players[player].Tray == Tray.Item) return false;
            Stop(player);
            _players[player].Tray = Tray.Item;
            return true;
        }

        public bool Uncover(int player, int nowMs)
        {
            if (!IsFree(player, nowMs) || _players[player].Tray != Tray.Item || IsLarge(Round.CarriedBy(player))) return false;
            Stop(player);
            _players[player].Tray = Tray.Empty;
            return true;
        }

        /// <summary>Rule 40: looks under the lid of somebody close.</summary>
        public bool Lift(int player, int target, int nowMs)
        {
            if (!IsFree(player, nowMs) || target == player || target < 0 || target >= _players.Length || Round.HasLeft(target) || Round.IsDark(nowMs)) return false;
            var q = _players[target];
            if (q.Tray == Tray.None || (q.LiftedMs != Nothing && nowMs - q.LiftedMs < _config.LidWaitMs)) return false;
            q.LiftedMs = nowMs;
            Stop(player);
            return true;
        }

        /// <summary>Rule 34: starts to serve the bell that rings in this room.</summary>
        public bool Serve(int player, int room, int nowMs)
        {
            if (!IsFree(player, nowMs)) return false;
            var p = _players[player];
            var index = Array.FindIndex(_bells, b => b.IsRinging && b.Bell.Room == room);
            if (index < 0 || p.Bell >= 0 || Round.BagInUse(player) >= 0) return false;
            var kind = _bells[index].Bell.Kind;
            if (kind == BellKind.Soup && p.Tray != Tray.Soup && p.Tray != Tray.Item) return false;
            if (kind == BellKind.Together && At(index).Count >= 2) return false;
            p.Bell = index;
            p.Order = ++_order;
            if (kind == BellKind.Together) Pair(index, nowMs); else p.DoneMs = nowMs + (kind == BellKind.Soup ? _config.SoupMs : _config.WindowMs);
            return true;
        }

        private void Finish(PlayerState p, int t)
        {
            var bell = _bells[p.Bell];
            var player = Array.IndexOf(_players, p);
            if (bell.Bell.Kind == BellKind.Soup)
            {
                var wasItem = p.Tray == Tray.Item;
                DropTray(p);
                if (wasItem)
                {
                    // Rule 41. The bell goes on ringing, also for whoever else is serving it.
                    p.ShownUntilMs = t + _config.ShownMs;
                    (p.Bell, p.DoneMs) = (Nothing, Never);
                    Round.Noise(player, bell.Bell.Room, t);
                    return;
                }
            }
            var by = bell.Bell.Kind == BellKind.Together ? At(p.Bell) : new List<PlayerState> { p };
            foreach (var q in by) q.Tips = Math.Min(_config.TipsPerStation, q.Tips + 1);
            bell.ServedMs = t;
            bell.ServedBy = by.Select(q => Array.IndexOf(_players, q)).OrderBy(i => i).ToList();
            End(bell);
        }

        private void End(BellState bell)
        {
            bell.IsRinging = false;
            foreach (var p in At(Array.IndexOf(_bells, bell))) (p.Bell, p.DoneMs) = (Nothing, Never);
        }

        private List<PlayerState> At(int bell) => _players.Where(p => p.Bell == bell).ToList();

        private void Pair(int bell, int nowMs)
        {
            var both = At(bell);
            foreach (var p in both) p.DoneMs = both.Count == 2 ? nowMs + _config.TogetherMs : Never;
        }

        private void Stop(int player)
        {
            var p = _players[player];
            var bell = p.Bell;
            (p.Bell, p.DoneMs) = (Nothing, Never);
            if (bell >= 0 && _bells[bell].Bell.Kind == BellKind.Together) Pair(bell, 0);
        }

        // Rule 38: with a tray, a large item is always under the lid.
        private void Received(int player)
        {
            if (_players[player].Tray == Tray.None || Round.CarriedBy(player) is var item && (item < 0 || !IsLarge(item))) return;
            Stop(player);
            _players[player].Tray = Tray.Item;
        }

        private void GaveAway(int player)
        {
            if (_players[player].Tray == Tray.Item) _players[player].Tray = Tray.Empty;
        }

        private static void DropTray(PlayerState p)
        {
            p.Tray = Tray.None;
            p.LiftedMs = Nothing;
        }

        private bool IsLarge(int item) => _setup.Items[item].Size == ItemSize.Large;

        private bool IsHere(int player, int nowMs)
        {
            if (player < 0 || player >= _players.Length) return false;
            Advance(nowMs);
            return !Round.IsBraked && !Round.HasLeft(player);
        }

        private bool IsFree(int player, int nowMs) => IsHere(player, nowMs) && !IsShown(player);
    }
}
