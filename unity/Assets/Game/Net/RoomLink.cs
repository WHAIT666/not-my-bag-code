using System;
using FishNet.Broadcast;
using FishNet.Connection;
using FishNet.Managing;
using FishNet.Object;
using FishNet.Transporting;
using NotMyBag.Rules;
using UnityEngine;

namespace NotMyBag.Net
{
    /// <summary>The whole of RoomChoices, from the host to everybody.</summary>
    public struct ChoicesSent : IBroadcast
    {
        public byte[] Bytes;
    }

    /// <summary>One person says who they are. The host knows from which seat it comes.</summary>
    public struct ChoiceAsked : IBroadcast
    {
        public string Name;
        public int Character, Colour;
        public bool Ready;
    }

    /// <summary>Keeps RoomChoices the same in every window. It lives beside Session, and starts again with each connection.</summary>
    [RequireComponent(typeof(Session))]
    public sealed class RoomLink : MonoBehaviour
    {
        private Session _session;
        private NetworkManager _manager;
        private NetworkObject[] _seats = new NetworkObject[0];
        private ChoiceAsked _mine = new ChoiceAsked { Name = "", Character = -1, Colour = -1 };
        private bool _told, _isNews;

        /// <summary>Never null.</summary>
        public static RoomChoices Now { get; private set; } = new RoomChoices();
        public static event Action Changed;
        public static RoomLink Current { get; private set; }

        /// <summary>The numbers of the match, on the host.</summary>
        public Func<RulesConfig> RulesOfHost { get; set; } = () => new RulesConfig();

        /// <summary>On the host. During a match the colours stay as they are, because the bags have them.</summary>
        public Func<bool> MatchIsOn { get; set; } = () => false;

        /// <summary>The name of the person at this PC, for the others. Set before a room opens.</summary>
        public string MyName { set => _mine.Name = value; }

        private void Awake()
        {
            Current = this;
            _session = GetComponent<Session>();
            _session.Opened += Listen;
            _session.Closed += Forget;
            _session.Seated += (player, seat) =>
            {
                if (_seats.Length == 0) Now = new RoomChoices(RulesOfHost());
                if (seat >= _seats.Length) Array.Resize(ref _seats, seat + 1);
                _seats[seat] = player;
                Now.Take(seat, "", -1, Now.People[Math.Min(seat, RoomChoices.Seats - 1)].Colour, false);
                Send();
            };
        }

        /// <summary>The person at this PC chooses. A value of -1 stays as it is.</summary>
        public void Choose(int character = -1, int colour = -1, bool? ready = null)
        {
            if (character >= 0) _mine.Character = character;
            if (colour >= 0) _mine.Colour = colour;
            if (ready.HasValue) _mine.Ready = ready.Value;
            if (_told) _manager.ClientManager.Broadcast(_mine);
        }

        /// <summary>On the host.</summary>
        public void ChooseMatch(int stations, bool hasService)
        {
            Now.Rules.Stations = stations;
            Now.HasService = hasService;
            Send();
        }

        /// <summary>On the host, after a match: nobody is ready for the next one yet.</summary>
        public void AskAgain()
        {
            for (var seat = 0; seat < RoomChoices.Seats; seat++) Now.People[seat].IsReady = false;
            Send();
        }

        private void Listen(NetworkManager manager)
        {
            _manager = manager;
            _seats = new NetworkObject[0];
            _mine.Ready = false;
            _manager.ServerManager.RegisterBroadcast<ChoiceAsked>(OnAsked);
            _manager.ClientManager.RegisterBroadcast<ChoicesSent>(OnSent);
        }

        private void Forget()
        {
            if (_manager == null) return;
            _manager.ServerManager.UnregisterBroadcast<ChoiceAsked>(OnAsked);
            _manager.ClientManager.UnregisterBroadcast<ChoicesSent>(OnSent);
            _manager = null;
            _told = _isNews = false;
            Now = new RoomChoices();
            Changed?.Invoke();
        }

        private void Update()
        {
            if (_manager == null) return;
            // Once this person has a body, the host knows their seat.
            if (!_told && _manager.IsClientStarted && _manager.ClientManager.Connection.FirstObject != null)
            {
                _told = true;
                Choose();
            }
            if (!_manager.IsServerStarted) return;
            for (var seat = 0; seat < _seats.Length; seat++)
            {
                // Destroyed: that person left.
                if (_seats[seat] is null || _seats[seat] != null) continue;
                _seats[seat] = null;
                Now.Leave(seat);
                _isNews = true;
            }
            if (_isNews) Send();
        }

        private void OnAsked(NetworkConnection from, ChoiceAsked choice, Channel channel)
        {
            var seat = Array.FindIndex(_seats, s => s != null && s.Owner == from);
            if (seat < 0) return;
            Now.Take(seat, choice.Name ?? "", choice.Character, (choice.Colour < 0 || MatchIsOn()) && seat < RoomChoices.Seats ? Now.People[seat].Colour : choice.Colour, choice.Ready);
            // Once for each frame, however many somebody sends: each goes whole to everybody.
            _isNews = true;
        }

        private void Send()
        {
            _isNews = false;
            if (_manager == null || !_manager.IsServerStarted) return;
            _manager.ServerManager.Broadcast(new ChoicesSent { Bytes = Now.ToBytes() });
            Changed?.Invoke();
        }

        private void OnSent(ChoicesSent sent, Channel channel)
        {
            // The host already has it, and must not lose what changed on the way.
            if (_manager.IsServerStarted) return;
            Now = RoomChoices.FromBytes(sent.Bytes);
            Changed?.Invoke();
        }
    }
}
