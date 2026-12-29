using FishNet.Object;
using FishNet.Transporting;
using UnityEngine;

namespace NotMyBag.Client
{
    /// <summary>The owner says where they are, 30 times a second. The host passes it on, and PoseBuffer makes it smooth.</summary>
    public sealed class PoseSync : NetworkBehaviour
    {
        private readonly PoseBuffer _buffer = new PoseBuffer();
        // The host sends each one on to everybody else. After a hitch of its PC all that waited comes at once, and the last ones are the ones that count: 30 a second, for the 15 after which everybody would be gone.
        private readonly Allowance _allowance = new Allowance(60, 500);
        private Vector3 _latest;
        private bool _heard;

        /// <summary>The last place heard of, without the delay that makes movement smooth.</summary>
        public Vector3 Latest => IsOwner || !_heard ? transform.position : _latest;

        /// <summary>The owner sets it. The others see it a moment later.</summary>
        public bool Crouching { get; set; }

        public override void OnStartNetwork() => TimeManager.OnTick += Send;

        public override void OnStopNetwork() => TimeManager.OnTick -= Send;

        private void Send()
        {
            if (!IsOwner || !IsClientStarted) return;
            var at = transform.position;
            var pose = new PoseAt
            {
                Ms = (uint)(Time.unscaledTimeAsDouble * 1000.0), X = at.x, Y = at.y, Z = at.z, Yaw = transform.eulerAngles.y, Crouch = Crouching
            };
            if (IsServerStarted) Show(pose); else Report(pose);
        }

        private void Update()
        {
            if (IsOwner || !_buffer.TryShow(Time.unscaledTimeAsDouble, Time.unscaledDeltaTime, out var pose)) return;
            transform.SetPositionAndRotation(new Vector3(pose.X, pose.Y, pose.Z), Quaternion.Euler(0f, pose.Yaw, 0f));
            Crouching = pose.Crouch;
        }

        [ServerRpc]
        private void Report(PoseAt pose, Channel channel = Channel.Unreliable)
        {
            if (_allowance.Take(Time.unscaledTimeAsDouble) && Receive(pose)) Show(pose);
        }

        [ObserversRpc(ExcludeOwner = true, ExcludeServer = true)]
        private void Show(PoseAt pose, Channel channel = Channel.Unreliable) => Receive(pose);

        private bool Receive(PoseAt pose)
        {
            if (!_buffer.Add(pose, Time.unscaledTimeAsDouble)) return false;
            _latest = new Vector3(pose.X, pose.Y, pose.Z);
            _heard = true;
            return true;
        }
    }
}
