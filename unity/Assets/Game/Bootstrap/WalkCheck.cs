using System.Collections;
using NotMyBag.Client;
using NotMyBag.Net;
using UnityEngine;
using UnityEngine.Scripting;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace NotMyBag.Bootstrap
{
    /// <summary>Walks the real train with the real controller: every doorway, some walls, and the three speeds.</summary>
    [Check("checkWalk", "walking")]
    [Preserve]
    public sealed class WalkCheck : MonoBehaviour, ICheck
    {
        public string Problem { get; private set; }
        public string Report { get; private set; } = "";

        public IEnumerator Run(string argument)
        {
            GetComponent<Session>().Host(false, 6);
            var end = Time.realtimeSinceStartup + 15f;
            while (Walker.Mine == null && Time.realtimeSinceStartup < end) yield return null;
            var me = Walker.Mine;
            if (me == null)
            {
                Problem = "the player never appeared";
                yield break;
            }
            yield return null;

            var start = Time.time;
            for (var d = 0; d < TrainPlan.Doorways.Count && Problem == null; d++)
            {
                foreach (var step in TrainPlan.Route(me.Room, TrainPlan.Doorways[d].A)) yield return Cross(me, step);
                yield return Cross(me, d);
            }
            if (Problem != null) yield break;
            Report = $"{TrainPlan.Doorways.Count} doorways in {Time.time - start:F0} s";

            // Into the front wall, the side wall and a corner. The player must stop there.
            foreach (var step in TrainPlan.Route(me.Room, TrainPlan.CorridorA)) yield return Cross(me, step);
            foreach (var push in new[] { 180f, 270f, 225f })
            {
                me.Driver = () => new WalkInput { Yaw = push, Move = Vector2.up, Run = true };
                yield return new WaitForSeconds(2.5f);
                if (me.Room < 0 || Mathf.Abs(me.transform.position.y) > 0.1f) Fail($"left the train at {me.transform.position}");
            }

            // From the front corner, along the corridor.
            yield return Speed(me, "walking", 3.5f, new WalkInput { Yaw = 90f, Move = Vector2.up });
            yield return Speed(me, "running", 5.5f, new WalkInput { Yaw = 270f, Move = Vector2.up, Run = true });
            yield return Speed(me, "diagonal", 3.5f, new WalkInput { Yaw = 45f, Move = new Vector2(1f, 1f) });
            yield return Speed(me, "crouching", 1.8f, new WalkInput { Yaw = 270f, Move = Vector2.up, Crouch = true });
            if (Mathf.Abs(me.CurrentHeight - Walker.CrouchHeight) > 0.01f) Fail($"crouching, but {me.CurrentHeight} m high");
            yield return Keys(me);

            // Back to the menu and in again.
            var session = GetComponent<Session>();
            session.Leave();
            yield return new WaitForSecondsRealtime(0.5f);
            if (Walker.Mine != null) Fail("still walking after leaving");
            session.Host(false, 6);
            end = Time.realtimeSinceStartup + 15f;
            while (Walker.Mine == null && Time.realtimeSinceStartup < end) yield return null;
            if (Walker.Mine == null) Fail("could not play a second time");
            session.Leave();
        }

        /// <summary>The same walk with a keyboard and a mouse, made of software so that nobody has to press anything.</summary>
        private IEnumerator Keys(Walker me)
        {
            if (Problem != null) yield break;
            yield return GoTo(me, 5.5f, TrainPlan.CorridorWidth / 2, "the keyboard test");
            me.Driver = () => new WalkInput { Yaw = 90f };
            yield return null;
            me.Driver = null;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            var keys = InputSystem.AddDevice<Keyboard>();
            var mouse = InputSystem.AddDevice<Mouse>();

            InputSystem.QueueStateEvent(keys, new KeyboardState(Key.W));
            var from = me.transform.position;
            yield return new WaitForSeconds(0.3f);
            if (Vector3.Distance(from, me.transform.position) > 0.01f) Fail("moved while the mouse was free");

            Walker.HasMouse = true;
            yield return new WaitForSeconds(0.3f);
            if (me.transform.position.x - from.x < 0.8f) Fail($"W moved the player by {me.transform.position - from}, mouse {Walker.HasMouse}, focus {Application.isFocused}");
            var yaw = me.transform.eulerAngles.y;
            InputSystem.QueueStateEvent(mouse, new MouseState { delta = new Vector2(500f, 0f) });
            yield return null;
            yield return null;
            if (Mathf.Abs(Mathf.DeltaAngle(yaw, me.transform.eulerAngles.y) - 40f) > 1f) Fail($"the mouse turned the player from {yaw} to {me.transform.eulerAngles.y}");
            InputSystem.QueueStateEvent(keys, new KeyboardState(Key.Escape));
            yield return null;
            yield return null;
            if (Walker.HasMouse) Fail("Esc did not free the mouse");
            InputSystem.RemoveDevice(keys);
            InputSystem.RemoveDevice(mouse);
            Report += ", keyboard and mouse work";
        }

        private IEnumerator Speed(Walker me, string what, float expected, WalkInput input)
        {
            if (Problem != null) yield break;
            // Start in the middle of the corridor, so that the walls do not slow the player down.
            yield return GoTo(me, 5.5f, TrainPlan.CorridorWidth / 2, what);
            me.Driver = () => input;
            yield return new WaitForSeconds(0.2f);
            var from = me.transform.position;
            var start = Time.time;
            yield return new WaitForSeconds(0.5f);
            var speed = Vector3.Distance(from, me.transform.position) / (Time.time - start);
            Report += $", {what} {speed:F2} m/s";
            if (Mathf.Abs(speed - expected) > expected * 0.03f) Fail($"{what} at {speed:F2} m/s instead of {expected}");
        }

        /// <summary>Goes from one side of a doorway to the other.</summary>
        private IEnumerator Cross(Walker me, int doorway)
        {
            if (Problem != null) yield break;
            var d = TrainPlan.Doorways[doorway];
            var to = d.Other(me.Room);
            var side = me.Room == TrainPlan.RoomAt(d.X - (d.WallAlongX ? 0f : 0.2f), d.Z - (d.WallAlongX ? 0.2f : 0f)) ? -0.6f : 0.6f;
            foreach (var away in new[] { side, -side })
                yield return GoTo(me, d.X + (d.WallAlongX ? 0f : away), d.Z + (d.WallAlongX ? away : 0f), TrainPlan.Rooms[to].Name);
            if (Problem == null && me.Room != to) Fail($"doorway {doorway} led to room {me.Room} instead of {to}");
        }

        private IEnumerator GoTo(Walker me, float x, float z, string what)
        {
            var end = Time.time + 8f;
            Vector2 Left() => new Vector2(x - me.transform.position.x, z - me.transform.position.z);
            me.Driver = () => Autopilot.Towards(me, x, z);
            while (Left().magnitude > 0.1f && Time.time < end) yield return null;
            if (Left().magnitude > 0.1f) Fail($"stuck at {me.transform.position} on the way to {what}");
        }

        private void Fail(string problem) => Problem = Problem == null ? problem : Problem + "; " + problem;
    }
}
