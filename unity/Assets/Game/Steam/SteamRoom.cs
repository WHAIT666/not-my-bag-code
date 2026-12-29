using System;
using System.Collections.Generic;
using System.Linq;
using NotMyBag.Text;
using Steamworks;
using UnityEngine;

namespace NotMyBag.Steam
{
    public readonly struct SteamPerson
    {
        public SteamPerson(ulong id, string name)
        {
            Id = id; Name = name;
        }

        public ulong Id { get; }
        /// <summary>Chosen by that person: show it as plain text.</summary>
        public string Name { get; }
    }

    /// <summary>
    /// A room of friends on Steam. It only gathers people: the match itself runs through Session.
    /// The room is invisible, so the ways in are an invitation or the code.
    /// </summary>
    public sealed class SteamRoom : MonoBehaviour
    {
        /// <summary>Six play, and a seventh only watches.</summary>
        public const int Size = 7;
        private const string GameKey = "game", GameName = "not-my-bag", VersionKey = "version", HostKey = "host";

        private CallResult<LobbyCreated_t> _created;
        private CallResult<LobbyEnter_t> _entered;
        private Callback<GameLobbyJoinRequested_t> _invited;
        private Callback<LobbyInvite_t> _asked;
        private CSteamID _askedTo;
        private CSteamID _lobby;

        /// <summary>Waiting for an answer from Steam.</summary>
        public bool IsBusy { get; private set; }
        public bool IsIn => _lobby.IsValid();
        public bool IsHost { get; private set; }
        public string Code { get; private set; } = "";

        /// <summary>The friend who last invited this player, until they answer. Null without one.</summary>
        public SteamPerson? InvitedBy { get; private set; }

        /// <summary>This player is in. The text is the SteamID of the host.</summary>
        public event Action<string> Entered;
        /// <summary>Could not create or enter. The text is for the player.</summary>
        public event Action<string> Failed;

        /// <summary>Call once Steam is open. Invitations only arrive after this.</summary>
        public void Prepare()
        {
            if (_created != null) return;
            _created = CallResult<LobbyCreated_t>.Create(OnCreated);
            _entered = CallResult<LobbyEnter_t>.Create(OnEntered);
            _invited = Callback<GameLobbyJoinRequested_t>.Create(request => Join(request.m_steamIDLobby));
            _asked = Callback<LobbyInvite_t>.Create(invite =>
            {
                // Somebody may also invite to another game.
                if (invite.m_ulGameID != new CGameID(SteamUtils.GetAppID()).m_GameID) return;
                _askedTo = new CSteamID(invite.m_ulSteamIDLobby);
                InvitedBy = Person(new CSteamID(invite.m_ulSteamIDUser));
            });
        }

        public void Create()
        {
            Leave();
            IsBusy = true;
            _created.Set(SteamMatchmaking.CreateLobby(ELobbyType.k_ELobbyTypeInvisible, Size));
        }

        /// <summary>Goes to the room of InvitedBy.</summary>
        public void Accept()
        {
            if (InvitedBy != null) Join(_askedTo);
        }

        public void JoinByCode(string typed)
        {
            if (RoomCode.TryReadLobby(typed, out var id)) Join(new CSteamID(id));
            else Failed?.Invoke(Say.Of("sala.wrong_code"));
        }

        public void Leave()
        {
            // Without this, an answer that is still on its way would put the player back in a room.
            _created?.Cancel();
            _entered?.Cancel();
            IsBusy = false;
            if (IsIn) SteamMatchmaking.LeaveLobby(_lobby);
            _lobby = CSteamID.Nil;
            IsHost = false;
            Code = "";
        }

        public List<SteamPerson> People()
        {
            var count = IsIn ? SteamMatchmaking.GetNumLobbyMembers(_lobby) : 0;
            return Enumerable.Range(0, count).Select(i => Person(SteamMatchmaking.GetLobbyMemberByIndex(_lobby, i))).ToList();
        }

        /// <summary>Friends who are online and not in the room.</summary>
        public List<SteamPerson> FriendsToInvite()
        {
            var here = new HashSet<ulong>(People().Select(p => p.Id));
            return Enumerable.Range(0, SteamFriends.GetFriendCount(EFriendFlags.k_EFriendFlagImmediate))
                .Select(i => SteamFriends.GetFriendByIndex(i, EFriendFlags.k_EFriendFlagImmediate))
                .Where(id => !here.Contains(id.m_SteamID) && SteamFriends.GetFriendPersonaState(id) != EPersonaState.k_EPersonaStateOffline)
                .Select(Person).OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        public bool Invite(SteamPerson friend) => IsIn && SteamMatchmaking.InviteUserToLobby(_lobby, new CSteamID(friend.Id));

        private void OnDestroy()
        {
            // SteamSession closes Steam on its own OnDestroy, in no fixed order: leaving then is Steam's job.
            _created?.Dispose();
            _entered?.Dispose();
            _invited?.Dispose();
            _asked?.Dispose();
        }

        private void Join(CSteamID lobby)
        {
            if (lobby == _lobby) return;
            Leave();
            InvitedBy = null;
            IsBusy = true;
            _entered.Set(SteamMatchmaking.JoinLobby(lobby));
        }

        private void OnCreated(LobbyCreated_t answer, bool lost)
        {
            IsBusy = false;
            if (lost || answer.m_eResult != EResult.k_EResultOK)
            {
                Failed?.Invoke(Say.Of("sala.not_created"));
                return;
            }
            _lobby = new CSteamID(answer.m_ulSteamIDLobby);
            Code = RoomCode.FromLobby(answer.m_ulSteamIDLobby) ?? "";
            var me = SteamUser.GetSteamID().ToString();
            if (Code == "" || !SteamMatchmaking.SetLobbyData(_lobby, GameKey, GameName) ||
                !SteamMatchmaking.SetLobbyData(_lobby, VersionKey, Application.version) || !SteamMatchmaking.SetLobbyData(_lobby, HostKey, me))
            {
                Leave();
                Failed?.Invoke(Say.Of("sala.badly_created"));
                return;
            }
            IsHost = true;
            Entered?.Invoke(me);
        }

        private void OnEntered(LobbyEnter_t answer, bool lost)
        {
            IsBusy = false;
            var response = (EChatRoomEnterResponse)answer.m_EChatRoomEnterResponse;
            if (lost || response != EChatRoomEnterResponse.k_EChatRoomEnterResponseSuccess)
            {
                Failed?.Invoke(lost ? Say.Of("sala.no_answer") : response switch
                {
                    EChatRoomEnterResponse.k_EChatRoomEnterResponseDoesntExist => Say.Of("sala.gone"),
                    EChatRoomEnterResponse.k_EChatRoomEnterResponseFull => Say.Of("sala.full", ("size", Size)),
                    _ => Say.Of("sala.refused", ("reason", response))
                });
                return;
            }
            _lobby = new CSteamID(answer.m_ulSteamIDLobby);
            Code = RoomCode.FromLobby(answer.m_ulSteamIDLobby) ?? "";
            var host = SteamMatchmaking.GetLobbyData(_lobby, HostKey);
            string problem = null;
            if (SteamMatchmaking.GetLobbyData(_lobby, GameKey) != GameName) problem = Say.Of("sala.other_game");
            else if (SteamMatchmaking.GetLobbyData(_lobby, VersionKey) != Application.version) problem = Say.Of("sala.other_version");
            else if (People().All(p => p.Id.ToString() != host)) problem = Say.Of("sala.host_left");
            if (problem != null)
            {
                Leave();
                Failed?.Invoke(problem);
                return;
            }
            Entered?.Invoke(host);
        }

        private static SteamPerson Person(CSteamID id) => new SteamPerson(id.m_SteamID, SteamFriends.GetFriendPersonaName(id));
    }
}
