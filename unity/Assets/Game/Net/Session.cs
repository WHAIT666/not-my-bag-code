using System;
using System.Collections.Generic;
using FishNet.Connection;
using FishNet.Managing;
using FishNet.Managing.Transporting;
using FishNet.Object;
using FishNet.Transporting;
using FishNet.Transporting.Tugboat;
using UnityEngine;

namespace NotMyBag.Net
{
    /// <summary>Starts and stops a match connection. Tugboat runs several windows on one PC; the game itself goes through Steam.</summary>
    public sealed class Session : MonoBehaviour
    {
        /// <summary>For windows on this PC. Checks that run at the same time need one each.</summary>
        public static ushort LocalPort { get; set; } = 7770;

        // A PC that hangs for longer than this is gone, and the others go on without that person.
        private const ushort SecondsToGiveUp = 15;

        [SerializeField] private NetworkManager _manager;       // always inactive: only its copies run
        [SerializeField] private NetworkObject _playerPrefab;

        private readonly List<NetworkObject> _seats = new List<NetworkObject>();
        private readonly Dictionary<string, int> _seatOf = new Dictionary<string, int>();
        private NetworkManager _running;
        private bool _open, _overSteam;

        /// <summary>Where a new player appears, by seat, from 0. Set before hosting.</summary>
        public Func<int, Pose> StartPlace { get; set; } = _ => Pose.identity;

        /// <summary>The one after these only watches. The host takes it at once when HostWatches, and otherwise it is for a seventh person.</summary>
        public const int PlayingSeats = 6;
        public bool HostWatches { get; set; }

        /// <summary>On the host: a player appeared in this seat. Connection numbers will not do, because the Steam host has 32767.</summary>
        public event Action<NetworkObject, int> Seated;

        private bool _isBroken;

        /// <summary>A connection is about to start.</summary>
        public event Action<NetworkManager> Opened;

        /// <summary>The match is over for this window, whoever ended it.</summary>
        public event Action Closed;

        /// <summary>The connection ended, or never started, without Leave being called.</summary>
        public event Action Lost;

        /// <summary>Players that have appeared in this window, its own included.</summary>
        public int PlayersSeen => _open && _running.IsClientStarted ? _running.ClientManager.Objects.Spawned.Count : 0;

        /// <summary>Milliseconds to the host and back.</summary>
        public long Ping => _open ? _running.TimeManager.RoundTripTime : 0;

        /// <summary>A game that nobody joins. With the usual port, it would silently join another copy of the game that is still open.</summary>
        public void HostAlone()
        {
            using (var free = new System.Net.Sockets.UdpClient(0)) LocalPort = (ushort)((System.Net.IPEndPoint)free.Client.LocalEndPoint).Port;
            Host(false, 1);
        }

        public void Host(bool overSteam, int maximumClients)
        {
            Activate(overSteam);
            _running.SceneManager.OnClientLoadedStartScenes += SpawnPlayer;
            _running.TransportManager.Transport.SetMaximumClients(maximumClients);
            _running.ServerManager.StartConnection();
            _running.ClientManager.StartConnection();
        }

        /// <param name="address">An IP address, or the host's SteamID.</param>
        /// <param name="port">Only for this PC. Steam has no ports.</param>
        public void Join(bool overSteam, string address, ushort? port = null)
        {
            Activate(overSteam);
            if (!overSteam) _running.TransportManager.Transport.SetPort(port ?? LocalPort);
            _running.ClientManager.StartConnection(address);
        }

        public void Leave()
        {
            if (!_open) return;
            _open = false;
            _seatOf.Clear();
            _running.ClientManager.OnClientConnectionState -= OnConnectionState;
            _running.SceneManager.OnClientLoadedStartScenes -= SpawnPlayer;
            // One player who did not end well must not keep the room open, nor the rest of the game waiting for it to close.
            Try(() => _running.ClientManager.StopConnection());
            Try(() => { if (_running.IsServerStarted) _running.ServerManager.StopConnection(true); });
            Closed?.Invoke();
        }

        private void Try(Action stop)
        {
            try { stop(); }
            catch (Exception e)
            {
                Debug.LogWarning("The connection did not end well: " + e);
                _isBroken = true;
            }
        }

        private void Activate(bool overSteam)
        {
            // From one room straight into another, the old connection has had no time to end, and takes the new one with it.
            var isLate = _open;
            Leave();
            if (_running == null || _isBroken || isLate || _overSteam != overSteam) Prepare(overSteam);
            _isBroken = false;
            if (!overSteam) _running.TransportManager.Transport.SetPort(LocalPort);
            _running.ClientManager.OnClientConnectionState += OnConnectionState;
            _open = true;
            Opened?.Invoke(_running);
        }

        // A manager only prepares the transport that it finds when it wakes up, so going from one to the other takes a new manager.
        private void Prepare(bool overSteam)
        {
            // At once, because two managers cannot be awake together.
            if (_running != null) DestroyImmediate(_running.gameObject);
            _overSteam = overSteam;
            _running = Instantiate(_manager);
            var (steam, local) = (_running.GetComponent<FishySteamworks.FishySteamworks>(), _running.GetComponent<Tugboat>());
            _running.GetComponent<TransportManager>().Transport = overSteam ? steam : local;
            // FishySteamworks throws on every frame while it is enabled but not the chosen transport.
            steam.enabled = overSteam;
            local.enabled = !overSteam;
            // Only this PC. If it listened to the network, Windows would ask whoever plays alone whether to let the game through, and the network could knock.
            local.SetServerBindAddress("127.0.0.1", IPAddressType.IPv4);
            local.SetServerBindAddress("::1", IPAddressType.IPv6);
            _running.gameObject.SetActive(true);
            _running.ServerManager.SetRemoteClientTimeout(RemoteTimeoutType.Release, SecondsToGiveUp);
            // Of itself a guest would wait a minute in a match that stopped.
            _running.ClientManager.SetRemoteServerTimeout(RemoteTimeoutType.Release, SecondsToGiveUp);
        }

        private void OnConnectionState(ClientConnectionStateArgs args)
        {
            if (args.ConnectionState == LocalConnectionState.Stopped) Lost?.Invoke();
        }

        /// <summary>The same for a person every time they connect: their Steam number. Empty on this PC, where all the windows look alike.</summary>
        public string PersonOf(NetworkConnection connection) => _overSteam ? _running.TransportManager.Transport.GetConnectionAddress(connection.ClientId) ?? "" : "";

        private void SpawnPlayer(NetworkConnection connection, bool asServer)
        {
            if (!asServer) return;
            // The seat of a player who left holds a destroyed object, which Unity says is null.
            while (_seats.Count <= PlayingSeats) _seats.Add(null);
            var person = PersonOf(connection);
            // Whoever comes back gets their old seat, with its colour, unless somebody took it.
            var seat = HostWatches && connection.IsLocalClient ? PlayingSeats
                : person != "" && _seatOf.TryGetValue(person, out var before) && _seats[before] == null ? before : _seats.FindIndex(p => p == null);
            if (seat < 0)
            {
                seat = _seats.Count;
                _seats.Add(null);
            }
            var place = StartPlace(seat);
            var player = Instantiate(_playerPrefab, place.position, place.rotation);
            _seats[seat] = player;
            if (person != "") _seatOf[person] = seat;
            _running.ServerManager.Spawn(player, connection);
            Seated?.Invoke(player, seat);
            _running.SceneManager.AddOwnerToDefaultScene(player);
        }
    }
}
