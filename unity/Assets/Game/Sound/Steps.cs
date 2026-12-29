using System.Collections.Generic;
using System.Linq;
using NotMyBag.Client;
using NotMyBag.Match;
using UnityEngine;
using UnityEngine.Scripting;

namespace NotMyBag.Audio
{
    /// <summary>The steps of everybody, from how their bodies move. Running is heard from further away, and crouching almost not at all.</summary>
    [StartsWithGame, Preserve]
    public sealed class Steps : MonoBehaviour
    {
        private const float WalkStride = 0.75f, RunStride = 1.1f, RunsFrom = 4.4f, Teleport = 1f, CrouchReach = 1.5f, WalkDb = -4f, CrouchDb = -12f;      // The files are as loud as running: a source cannot go above its file.

        private readonly (Vector3 At, float Walked)?[] _seats = new (Vector3, float)?[Limits.MaxSeats];

        private void Update()
        {
            // By seat, because the stand-ins walk too.
            for (var seat = 0; seat < _seats.Length; seat++)
            {
                // Between the train and the table nobody walks: the game puts them there.
                if (Walker.Frozen || !(PassengerView.At(seat) is { } at)) { _seats[seat] = null; continue; }
                var was = _seats[seat] ?? (at, 0f);
                var moved = new Vector2(at.x - was.At.x, at.z - was.At.z).magnitude;
                var speed = moved / Mathf.Max(0.001f, Time.deltaTime);
                var runs = speed > RunsFrom;
                var walked = moved > Teleport ? 0f : was.Walked + moved;
                if (walked >= (runs ? RunStride : WalkStride))
                {
                    walked = 0f;
                    var walker = Walker.All.Find(w => w.Seat == seat);
                    var crouches = walker != null && walker.CurrentHeight < Walker.Height - 0.2f;
                    // The corridors have a carpet.
                    var carpet = at.z < TrainPlan.CorridorWidth;
                    var reach = crouches ? CrouchReach : (runs ? 8f : 5f) - (carpet ? 1f : 0f);
                    if (SoundPlayer.Current != null) SoundPlayer.Current.Play(new Cue(carpet ? "step_carpet" : "step_wood", seat, at.x, at.z, reach), crouches ? CrouchDb : runs ? 0f : WalkDb);
                }
                _seats[seat] = (at, walked);
            }
        }
    }
}
