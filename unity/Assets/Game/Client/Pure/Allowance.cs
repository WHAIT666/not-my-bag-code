#nullable enable
using System;

namespace NotMyBag.Client
{
    /// <summary>How often somebody may send something. Our own game never comes near it, and what a changed one sends beyond it is not even looked at. Free of UnityEngine.</summary>
    public sealed class Allowance
    {
        private readonly double _perSecond, _most;
        private double _left, _at;

        /// <param name="most">At once, after a silence.</param>
        public Allowance(double perSecond, double most) => (_perSecond, _most, _left) = (perSecond, most, most);

        /// <param name="now">In seconds. It never goes back.</param>
        public bool Take(double now)
        {
            _left = Math.Min(_most, _left + Math.Max(0.0, now - _at) * _perSecond);
            _at = now;
            if (_left < 1.0) return false;
            _left--;
            return true;
        }
    }
}
