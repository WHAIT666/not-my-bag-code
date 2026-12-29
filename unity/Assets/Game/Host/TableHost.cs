using System;
using System.Linq;
using System.Security.Cryptography;
using FishNet.Object;
using NotMyBag.Client;
using NotMyBag.Match;
using NotMyBag.Net;
using NotMyBag.Rules;
using UnityEngine;

namespace NotMyBag.Host
{
    /// <summary>Runs the Table on the host and sends each player their view when it changes. Does nothing on a guest.</summary>
    public sealed class TableHost : MonoBehaviour, IHost
    {
        private const float ViewsPerSecond = 30f;
        // If this PC hangs, the match waits. Otherwise a whole vote could pass before the votes that are waiting get counted.
        private const float LongestStep = 0.25f;
        // Each request moves the clock and can be answered. Thousands in one frame would stop the match for everybody.
        private const double AsksPerSecond = 30, AsksAtOnce = 60;

        private readonly PlayerLink[] _links = new PlayerLink[Table.MaxSeats + 1];
        private readonly byte[][] _told = new byte[Table.MaxSeats + 1][];
        private Table _table;
        private float _nextView;
        private double _clock;

        /// <summary>Deals the bags as soon as somebody sits, for a player alone.</summary>
        public bool DealAtOnce { get; set; }
        /// <summary>The numbers of the match. Set before anybody sits.</summary>
        public RulesConfig Config { get; set; } = new RulesConfig();
        public bool IsHosting => _table != null;

        private int NowMs => (int)(_clock * 1000.0);

        /// <summary>New bags, to look around for as long as people like.</summary>
        public void Deal() => _table?.Deal(NowMs);

        public void StartMatch()
        {
            if (_table == null) return;
            _table.Night = RandomNumberGenerator.GetInt32(1, short.MaxValue);
            Config.Stations = RoomLink.Now.Rules.Stations;
            _table.HasService = RoomLink.Now.HasService;
            _table.StartMatch(NowMs);
        }

        public void BackToRoom()
        {
            _table?.Clear();
            RoomLink.Current.AskAgain();
        }

        /// <summary>Goes on to the next stage of the trials. Does nothing with enough people to play.</summary>
        public void Skip() => _table?.Skip(NowMs);

        /// <summary>For a film: a passenger votes as the story needs. Nothing in a match asks for it.</summary>
        public void VoteAs(int seat, int candidate) => _table?.VoteAs(seat, candidate, NowMs);

        private void Awake()
        {
            var session = GetComponent<Session>();
            System.Threading.ThreadPool.QueueUserWorkItem(_ => Paths.Prepare());
            session.Seated += Sit;
            RoomLink.Current.RulesOfHost = () => Config;
            RoomLink.Current.MatchIsOn = () => _table?.Phase is Phase.Boarding or Phase.Journey or Phase.Braked;
            MetaVoiceChat.NetProviders.FishNet.FishNetNetProvider.MayHear = Hears;
            session.Closed += () =>
            {
                _table = null;
                Array.Clear(_links, 0, _links.Length);
                Array.Clear(_told, 0, _told.Length);
                // What was chosen for one room, or for practice, is not for the next.
                Config.Stations = new RulesConfig().Stations;
            };
        }

        // The library asks once for each voice frame and listener: 250 times a second with six people.
        private bool Hears(MetaVoiceChat.NetProviders.FishNet.FishNetNetProvider speaker, FishNet.Connection.NetworkConnection listener)
        {
            if (_table == null) return true;
            var from = -1;
            var to = -1;
            foreach (var walker in Walker.All)
            {
                if (walker.gameObject == speaker.gameObject) from = walker.Seat;
                if (walker.Owner == listener) to = walker.Seat;
            }
            return _table.Hears(to, from);
        }

        private void Sit(NetworkObject player, int seat)
        {
            // The seed is a secret: with it, a guest could work out every draw.
            _table ??= new Table(Config, () => RandomNumberGenerator.GetInt32(int.MaxValue) / (double)int.MaxValue);
            if (seat > Limits.WatcherSeat) return;
            var link = player.GetComponent<PlayerLink>();
            var table = _table;
            var allowance = new Allowance(AsksPerSecond, AsksAtOnce);
            link.Asked += (ask, index, x, z) =>
            {
                if (!allowance.Take(Time.unscaledTimeAsDouble)) return;
                Stood();
                // After a hitch of this PC the place known from the last frame is far behind, and a good request would be refused.
                var at = link.GetComponent<PoseSync>().Latest;
                table.MoveTo(seat, at.x, at.z, NowMs);
                // For checks and for the log of a test evening. It stays on this PC, and never says what somebody holds.
                if (table.Do(seat, ask, index, x, z, NowMs)) return;
                // Asked twice, because the first answer was still on its way.
                if (ask == Ask.OpenBag && table.View(seat).MyBagInUse == index) return;
                Debug.Log($"[refused] seat {seat} {ask} from {x:F2} {z:F2}, seen at {at}");
                // Walking closes a bag by itself, and noises and gestures have pauses that nobody needs to read about.
                if (ask != Ask.CloseBag && ask != Ask.Noise && ask != Ask.Gesture && ask != Ask.Say && ask != Ask.Vote) link.Refuse(link.Owner);
            };
            _links[seat] = link;
            _told[seat] = null;
            table.Sit(seat, player.transform.position.x, player.transform.position.z, GetComponent<Session>().PersonOf(player.Owner));
            if (DealAtOnce) Deal();
        }

        // What arrived during a hitch is read before Update, in the same frame.
        private void Stood()
        {
            if (_table != null) _table.StoodMs = (int)(Mathf.Max(0f, Time.unscaledDeltaTime - LongestStep) * 1000f);
        }

        private void Update()
        {
            // Somebody who plays alone has stopped the game.
            if (Time.timeScale == 0f) return;
            Stood();
            _clock += Mathf.Min(Time.unscaledDeltaTime, LongestStep);
            if (_table == null || Time.unscaledTime < _nextView) return;
            _nextView = Time.unscaledTime + 1f / ViewsPerSecond;
            var now = NowMs;
            for (var seat = 0; seat < _links.Length; seat++)
            {
                if (_links[seat] is null) continue;
                if (_links[seat] == null)
                {
                    // Destroyed: the player left.
                    _links[seat] = null;
                    _table.Leave(seat, now);
                    continue;
                }
                var at = _links[seat].GetComponent<PoseSync>().Latest;
                _table.MoveTo(seat, at.x, at.z, now);
            }
            _table.Tick(now);
            for (var seat = 0; seat < _links.Length; seat++)
            {
                if (_links[seat] == null || !_links[seat].IsReady) continue;
                var view = _table.View(seat).ToBytes();
                if (_told[seat] != null && view.SequenceEqual(_told[seat])) continue;
                _told[seat] = view;
                _links[seat].Tell(_links[seat].Owner, view);
            }
        }
    }
}
