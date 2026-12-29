#nullable enable
using System;
using System.Collections.Generic;

namespace NotMyBag.Client
{
    /// <summary>Where a player was at one moment, by the clock of their own PC. Sent over the network.</summary>
    public struct PoseAt
    {
        public uint Ms;
        public float X, Y, Z;
        /// <summary>In degrees.</summary>
        public float Yaw;
        public bool Crouch;
    }

    /// <summary>
    /// Turns positions that arrive late, unevenly or never into smooth movement, by showing the other player as they
    /// were a short, constant time ago. FishNet's NetworkTransform lets its queue grow when messages are lost and
    /// then skips ahead by almost a metre. Free of UnityEngine.
    /// </summary>
    public sealed class PoseBuffer
    {
        /// <summary>Covers two lost messages in a row, at 30 a second.</summary>
        public const double DelaySeconds = 0.12;
        private const double LongestGuessSeconds = 0.1, ClockCorrection = 0.05, ClockResetSeconds = 0.5;
        private const float FastestShown = 8.25f;       // one and a half times running
        private const float TeleportMetres = 3f;
        // Nobody leaves the floor by more than a step, and no message is overtaken for this long.
        private const float Lowest = -1f, Highest = 1f;
        private const uint LongestOvertakenMs = 1000;
        private const int Kept = 30;

        private readonly List<PoseAt> _poses = new List<PoseAt>();
        private double _clock;       // their clock minus ours, delay of the network included
        private PoseAt _shown;
        private bool _started;

        /// <returns>False when it says nothing new, or nothing possible. Then the host must not believe it either, or a changed game would be in one place for the rules and in another for the eyes of the others.</returns>
        public bool Add(PoseAt pose, double now)
        {
            if (TrainPlan.RoomAt(pose.X, pose.Z) < 0 || !(pose.Y >= Lowest && pose.Y <= Highest) || !float.IsFinite(pose.Yaw)) return false;
            if (_poses.Count > 0 && pose.Ms <= _poses[^1].Ms)
            {
                // An older message that was overtaken has nothing new to say.
                if (_poses[^1].Ms - pose.Ms <= LongestOvertakenMs) return false;
                // The clock itself went back. The one before was wrong, and must not hold them still for ever.
                _poses.Clear();
            }
            var clock = pose.Ms / 1000.0 - now;
            if (_poses.Count == 0 || Math.Abs(clock - _clock) > ClockResetSeconds) _clock = clock;
            else _clock += (clock - _clock) * ClockCorrection;
            _poses.Add(pose);
            if (_poses.Count > Kept) _poses.RemoveAt(0);
            return true;
        }

        /// <returns>False until something has arrived.</returns>
        public bool TryShow(double now, float deltaSeconds, out PoseAt shown)
        {
            shown = _shown;
            if (_poses.Count == 0) return false;
            var goal = At((now + _clock - DelaySeconds) * 1000.0);
            float dx = goal.X - _shown.X, dy = goal.Y - _shown.Y, dz = goal.Z - _shown.Z;
            var distance = MathF.Sqrt(dx * dx + dy * dy + dz * dz);
            var most = FastestShown * deltaSeconds;
            if (_started && distance > most && distance < TeleportMetres)
            {
                goal.X = _shown.X + dx * most / distance;
                goal.Y = _shown.Y + dy * most / distance;
                goal.Z = _shown.Z + dz * most / distance;
            }
            _started = true;
            _shown = shown = goal;
            return true;
        }

        private PoseAt At(double ms)
        {
            var next = _poses.FindIndex(p => p.Ms > ms);
            if (next == 0 || _poses.Count == 1) return _poses[0];
            if (next > 0) return Between(_poses[next - 1], _poses[next], ms);
            // Nothing newer has arrived: go on in the same direction for a moment.
            var last = _poses[^1];
            var guess = Between(_poses[^2], last, Math.Min(ms, last.Ms + LongestGuessSeconds * 1000.0));
            guess.Yaw = last.Yaw;
            return guess;
        }

        private static PoseAt Between(PoseAt a, PoseAt b, double ms)
        {
            var t = (float)((ms - a.Ms) / (b.Ms - a.Ms));
            var turn = (b.Yaw - a.Yaw) % 360f;
            if (turn > 180f) turn -= 360f;
            if (turn < -180f) turn += 360f;
            return new PoseAt
            {
                Ms = (uint)ms, X = a.X + (b.X - a.X) * t, Y = a.Y + (b.Y - a.Y) * t, Z = a.Z + (b.Z - a.Z) * t,
                Yaw = a.Yaw + turn * t, Crouch = b.Crouch
            };
        }
    }
}
