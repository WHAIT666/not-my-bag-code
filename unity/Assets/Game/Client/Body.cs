using System;
using System.Linq;
using UnityEngine;

namespace NotMyBag.Client
{
    /// <summary>
    /// What the others see of a player: a puppet in the place of the capsule. It follows Walker, and Match tells it the rest in State.
    /// It hangs from the player and not from Walker.Body, which Walker paints and squeezes.
    /// </summary>
    [DefaultExecutionOrder(50)]
    public sealed class Body : MonoBehaviour
    {
        private const float Jump = 1.5f;

        private Walker _walker;
        private Puppet _puppet;
        private Vector3 _last, _velocity, _place;
        private bool _placed, _sat;
        private int _seat = -1, _character = -1, _colour = -1;

        /// <summary>0 to 3: which character plays in a seat.</summary>
        public static Func<int, int> CharacterOf { get; set; } = seat => Mathf.Max(0, seat) % Puppet.Passengers.Length;

        /// <summary>What everybody knows of this person. Velocity and Crouch are filled in here.</summary>
        public PuppetState State;

        /// <summary>A place in the world other than that of the player, such as a bench. The body is there at once, wherever the network says that the player is.</summary>
        public Vector3? Seat { get; set; }

        /// <summary>The body of a player, made when it is first asked for. Null until they have a seat.</summary>
        public static Body Of(Walker walker)
        {
            if (walker == null || walker.Seat < 0 || walker.Seat >= Walker.WatcherSeat) return null;
            var body = walker.TryGetComponent<Body>(out var there) ? there : walker.gameObject.AddComponent<Body>();
            body._walker = walker;
            if (body._seat != walker.Seat || body._character != CharacterOf(walker.Seat) || body._colour != Walker.ColourOf(walker.Seat)) body.Dress();
            return body;
        }

        /// <summary>Whether this window draws it.</summary>
        public bool Shown => _puppet.Shown;

        /// <summary>A bone of the puppet, to hang from it what it holds: Prop.R, Prop.L, Tray or Coat.</summary>
        public Transform Bone(string name) => _puppet.Bone(name);

        /// <summary>How loud this person speaks now, from 0 to 1.</summary>
        public void Speak(float volume) => _puppet.Speak(volume);

        private void Dress()
        {
            if (_puppet != null) Destroy(_puppet.gameObject);
            (_seat, _character, _colour) = (_walker.Seat, CharacterOf(_walker.Seat), Walker.ColourOf(_walker.Seat));
            _puppet = Puppet.Create(Puppet.Passengers[_character], transform, _seat);
            // The capsule stays, because others copy and measure it, but nobody sees it.
            foreach (var part in _walker.Body.GetComponentsInChildren<Renderer>()) part.forceRenderingOff = true;
            (_last, _velocity, _placed) = (transform.position, Vector3.zero, true);
        }

        private void LateUpdate()
        {
            var seconds = Time.deltaTime;
            if (seconds <= 0f) return;
            var step = transform.position - _last;
            _last = transform.position;
            // Being put somewhere else is not a step, and neither is sitting down for a trial: nobody may be seen on the way.
            var place = Seat ?? transform.position;
            if (Seat.HasValue != _sat || (place - _place).sqrMagnitude > Jump * Jump) (_placed, _velocity) = (true, Vector3.zero);
            else if (step.sqrMagnitude < Jump * Jump) _velocity = Vector3.Lerp(_velocity, step / seconds, 1f - Mathf.Exp(-seconds / 0.05f));
            State.Velocity = Seat.HasValue ? Vector3.zero : _velocity;
            State.Crouch = Seat.HasValue ? 0f : (Walker.Height - _walker.CurrentHeight) / (Walker.Height - Walker.CrouchHeight);
            _sat = Seat.HasValue;
            _puppet.transform.position = _place = place;
            _puppet.Shown = _walker.Seat < Walker.WatcherSeat && (_walker.IsOwner ? Walker.Watching.HasValue : !Puppet.IsInTheWay(place));
            _puppet.Show(State, _placed ? 1f : seconds);
            _placed = false;
        }
    }
}
