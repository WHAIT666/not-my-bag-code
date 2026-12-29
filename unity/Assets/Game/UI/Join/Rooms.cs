using System;
using System.Collections.Generic;
using NotMyBag.Client;
using NotMyBag.Net;
using NotMyBag.Steam;
using NotMyBag.Text;
using NotMyBag.Voice;
using UnityEngine;

namespace NotMyBag.UI
{
    /// <summary>Joins a Steam room to the match connection, and opens the microphone while there is one.</summary>
    public sealed class Rooms : MonoBehaviour
    {
        private SteamSession _steam;
        private Session _session;
        private LocalVoice _voice;
        private readonly HashSet<ulong> _invited = new HashSet<ulong>();
        private string _message = "";
        private bool _listens, _busy;
        private Latch _talk;

        public SteamRoom Room { get; private set; }
        /// <summary>What went wrong, for the player, or empty.</summary>
        public string Message { get => _message; private set { _message = value; Changed?.Invoke(); } }
        /// <summary>Another message, or Steam began or finished answering.</summary>
        public event Action Changed;

        /// <summary>Nobody hears this player, whatever they press.</summary>
        public bool Silent { get; set; }

        /// <summary>The voice of this player goes out now.</summary>
        public bool IsHeard => Room.IsIn && _voice.Active != null && !_voice.Muted;

        /// <summary>The key of the voice, when there is one to hold, and the key of the phrases.</summary>
        public string HowToTalk
        {
            get
            {
                var wheel = Controls.NameOf(Act.Wheel);
                if (!Room.IsIn || _voice.Active == null || Settings.Now.Talk == Talk.Open) return Say.Of("viagem.hint_phrases", ("wheel", wheel));
                return Say.Of(Settings.Now.Talk == Talk.Hold ? "viagem.hint_talk" : "viagem.hint_talk_press", ("talk", Controls.NameOf(Act.Talk)), ("wheel", wheel));
            }
        }

        public bool WasInvited(SteamPerson friend) => _invited.Contains(friend.Id);

        public void Invite(SteamPerson friend)
        {
            if (Room.Invite(friend)) _invited.Add(friend.Id);
        }

        /// <returns>False when Steam is not available. Message says why.</returns>
        public bool Open()
        {
            if (!_steam.Open())
            {
                Message = Say.Of("sala.no_steam");
                Debug.LogWarning("[steam] " + _steam.Error);
                return false;
            }
            Room.Prepare();
            GetComponent<RoomLink>().MyName = _steam.MyName;
            Message = "";
            return true;
        }

        public void Leave(string message = "")
        {
            Message = message;
            _listens = false;
            _talk.Release();
            _voice.Close();
            _session.Leave();
            Room.Leave();
            _invited.Clear();
        }

        private void Awake()
        {
            _steam = GetComponent<SteamSession>();
            _session = GetComponent<Session>();
            _voice = GetComponent<LocalVoice>();
            Room = gameObject.AddComponent<SteamRoom>();
            // An invitation can fail while this player is in another room, which is already gone by then.
            Room.Failed += text => Leave(text);
            Room.Entered += host =>
            {
                Message = "";
                if (Room.IsHost) _session.Host(true, SteamRoom.Size); else _session.Join(true, host);
            };
            _session.Lost += () => Leave(Say.Of("sala.lost"));
        }

        public void Create()
        {
            if (Open()) Room.Create();
        }

        public void Enter(string code)
        {
            // A wrong letter does not need Steam to be found.
            if (!RoomCode.TryReadLobby(code, out _)) Message = Say.Of("sala.wrong_code");
            else if (Open()) Room.JoinByCode(code);
        }

        /// <summary>Whether the others hear this player now, as they chose in the options.</summary>
        public static bool MayTalk(bool held, ref Latch latch) => latch.Step(held, Settings.Now.Talk == Talk.Toggle) || Settings.Now.Talk == Talk.Open;

        private void Update()
        {
            if (_busy != Room.IsBusy)
            {
                _busy = Room.IsBusy;
                Changed?.Invoke();
            }
            if (!Room.IsIn) return;
            if (Settings.Now.UsesMicrophone != _listens)
            {
                _listens = Settings.Now.UsesMicrophone;
                if (_listens) _voice.Open(); else _voice.Close();
            }
            _voice.Muted = Silent || !MayTalk(Controls.Held(Act.Talk), ref _talk);
        }
    }
}
