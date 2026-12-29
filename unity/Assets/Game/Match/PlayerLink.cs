using System;
using FishNet.Connection;
using FishNet.Object;
using NotMyBag.Client;

namespace NotMyBag.Match
{
    /// <summary>The two messages of a match: a player asks, and the host tells that player alone what they may know.</summary>
    public sealed class PlayerLink : NetworkBehaviour
    {
        /// <summary>The player of this window, or null outside a match.</summary>
        public static PlayerLink Mine { get; private set; }
        /// <summary>What this window has been told. Never null.</summary>
        public static PlayerView View { get; private set; } = new PlayerView();
        public static event Action ViewChanged;

        /// <summary>Only for the checks: draws a moment that the host has not told, until it tells the next one.</summary>
        public static void Pretend(PlayerView view) => View = view;

        /// <summary>On the host: this player asked for something. The numbers are the arguments of Table.Do.</summary>
        public event Action<Ask, int, float, float> Asked;
        /// <summary>On the host: this player's window can receive.</summary>
        public bool IsReady { get; private set; }

        public void Request(Ask ask, int index = 0) => Send(ask, index, transform.position.x, transform.position.z);

        public override void OnStartClient()
        {
            if (!IsOwner) return;
            Mine = this;
            View = new PlayerView();
            Ready();
        }

        public override void OnStopClient()
        {
            if (Mine != this) return;
            Mine = null;
            View = new PlayerView();
            ViewChanged?.Invoke();
        }

        [ServerRpc]
        private void Ready() => IsReady = true;

        [ServerRpc]
        private void Send(Ask ask, int index, float x, float z) => Asked?.Invoke(ask, index, x, z);

        /// <summary>When the host last refused something that this player asked for, in the time of this window.</summary>
        public static float RefusedAt { get; private set; } = float.NegativeInfinity;

        /// <summary>Always the same, whatever the reason.</summary>
        [TargetRpc]
        public void Refuse(NetworkConnection to) => RefusedAt = UnityEngine.Time.unscaledTime;

        [TargetRpc]
        public void Tell(NetworkConnection to, byte[] view)
        {
            View = PlayerView.FromBytes(view);
            ViewChanged?.Invoke();
        }
    }
}
