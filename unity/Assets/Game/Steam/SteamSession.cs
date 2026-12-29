using System;
using System.IO;
using Steamworks;
using UnityEngine;

namespace NotMyBag.Steam
{
    /// <summary>Owns the Steam API: opens it, runs its callbacks and closes it.</summary>
    public sealed class SteamSession : MonoBehaviour
    {
        private static readonly AppId_t ExampleGame = new AppId_t(480);

        /// <summary>False for a copy without the number of the game beside it, such as the one on itch.io: it has no rooms, and nothing of Steam.</summary>
        public static readonly bool HasRooms = File.Exists(Path.Combine(Path.GetDirectoryName(Application.dataPath), "steam_appid.txt"));

        public bool IsOpen { get; private set; }
        public string Error { get; private set; } = "";

        /// <summary>True when the player pressed Play on Steam, which leaves the number of the game here. Opening Steam otherwise would show a game that is only being tried.</summary>
        public static bool StartedGame => uint.TryParse(Environment.GetEnvironmentVariable("SteamAppId"), out var id) && id != 0;

        /// <summary>The one chosen for this game on Steam, such as "brazilian". Null without Steam, and with its example game, which is not ours.</summary>
        public string Language => IsOpen && SteamUtils.GetAppID() != ExampleGame ? SteamApps.GetCurrentGameLanguage() : null;

        public string MyName => IsOpen ? SteamFriends.GetPersonaName() : "";

        /// <summary>True once Steam says that its relay network can be used.</summary>
        public bool RelayReady =>
            IsOpen && SteamNetworkingUtils.GetRelayNetworkStatus(out _) == ESteamNetworkingAvailability.k_ESteamNetworkingAvailability_Current;

        /// <summary>Needs Steam running and, until the game has its own id, a steam_appid.txt next to the game.</summary>
        public bool Open()
        {
            if (IsOpen) return true;
            if (!HasRooms) return false;
            if (!SteamAccess.IsAllowed(Environment.GetCommandLineArgs()))
            {
                Error = "not while a check, photos or a tour run";
                return false;
            }
            var result = SteamAPI.InitEx(out var message);
            IsOpen = result == ESteamAPIInitResult.k_ESteamAPIInitResult_OK;
            Error = IsOpen ? "" : $"{result}: {message}";
            if (IsOpen) SteamNetworkingUtils.InitRelayNetworkAccess();
            return IsOpen;
        }

        private void Update()
        {
            if (IsOpen) SteamAPI.RunCallbacks();
        }

        private void OnDestroy()
        {
            if (IsOpen) SteamAPI.Shutdown();
            IsOpen = false;
        }
    }
}
