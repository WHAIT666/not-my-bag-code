using System.Linq;
using NotMyBag.Client;
using NotMyBag.Rules;
using UnityEngine;
using UnityEngine.Scripting;

namespace NotMyBag.Match
{
    /// <summary>What the player of this window can do with doors, bags and items. The screens say it in words.</summary>
    [StartsWithGame, Preserve]
    public sealed class Hands : MonoBehaviour
    {
        private const float WidestAimDegrees = 32f;

        private static readonly RulesConfig Config = new RulesConfig();

        public enum Target { None, Door, Bag, Counter, Serve, Lid }

        private Target _target;
        private int _index;         // the doorway, or the seat of the bag or of the person
        private int _inUse = PlayerView.None;
        private int _near = PlayerView.None;        // the person in front, to hand something to
        private BellKind _ring;     // of the bell to serve
        private bool _closing;
        private int _chosen;        // among what the bag holds, with a controller

        public static Hands Current { get; private set; }

        /// <summary>What the key of use would do now, and to which doorway, seat or person.</summary>
        public (Target Target, int Index, BellKind Ring) Aimed => (_target, _index, _ring);
        /// <summary>The person in front, or None.</summary>
        public int Near => _near;
        /// <summary>What the cross of a controller chose in the open bag, from 0.</summary>
        public int Chosen => _chosen;

        private void Awake() => Current = this;

        private void Update()
        {
            var me = Walker.Mine;
            var link = PlayerLink.Mine;
            if (me == null || link == null || me.Seat == Limits.WatcherSeat) return;
            var view = PlayerLink.View;
            if (_inUse != view.MyBagInUse)
            {
                _inUse = view.MyBagInUse;
                _closing = false;
            }
            Aim(view, me);
            // Walking closes the bag. The host does it too, but it sees this player late.
            if (_inUse != PlayerView.None && me.IsMoving && !_closing)
            {
                _closing = true;
                link.Request(Ask.CloseBag);
            }

            if (Walker.Frozen || !Walker.HasMouse || !Application.isFocused || Controls.Taken) return;
            if (Controls.Pressed(Act.Use))
            {
                if (_inUse != PlayerView.None) link.Request(Ask.CloseBag);
                else if (_target == Target.Door) link.Request(Ask.Door, _index | ((view.ClosedDoors >> _index & 1) != 0 ? 1 : 2) << Limits.DoorWantedBit);
                else if (_target == Target.Bag && view.IsSealed && _index == view.NoticeBag) TriedSealed?.Invoke();
                else if (_target == Target.Bag) link.Request(Ask.OpenBag, _index);
                else if (_target == Target.Counter) link.Request(view.MyTray == Tray.Soup ? Ask.ReturnTray : Ask.TakeTray);
                else if (_target == Target.Serve) link.Request(Ask.Serve);
                else if (_target == Target.Lid) link.Request(Ask.Lift, _index);
            }
            if (Controls.Pressed(Act.Cover) && view.Carried != PlayerView.None && view.MyTray != Tray.None) link.Request(view.MyTray == Tray.Item ? Ask.Uncover : Ask.Cover);
            if (Controls.Pressed(Act.Give))
            {
                if (view.OfferFrom != PlayerView.None && view.Carried == PlayerView.None) link.Request(Ask.Accept, view.OfferFrom);
                else if (_near != PlayerView.None && view.Carried != PlayerView.None) link.Request(Ask.Give, _near);
            }
            if (view.Phase == Phase.Journey)
            {
                if (Controls.Pressed(Act.Whistle)) link.Request(Ask.Noise, (int)NoiseKind.Whistle);
                if (Controls.Pressed(Act.Knock)) link.Request(Ask.Noise, (int)NoiseKind.Knock);
                if (Controls.Shouts) link.Request(Ask.Noise, (int)NoiseKind.Cry);
            }
            // Up is less than zero for a camera.
            if (Controls.Pressed(Act.Point)) link.Request(Ask.Gesture, (int)GestureKind.Point | -Mathf.RoundToInt(Mathf.DeltaAngle(0f, Camera.main.transform.eulerAngles.x)) * 8);
            if (!view.IsBagOpen)
            {
                if (Controls.Pressed(Act.ShowHands)) link.Request(Ask.Gesture, (int)GestureKind.ShowHands);
                if (Controls.Pressed(Act.Shrug)) link.Request(Ask.Gesture, (int)GestureKind.Shrug);
                return;
            }
            // On a controller the cross chooses, and one button takes with free hands and puts with an item.
            _chosen = view.Contents.Count == 0 ? 0 : (_chosen + (Controls.Pressed(Act.Next) ? 1 : 0) + (Controls.Pressed(Act.Before) ? view.Contents.Count - 1 : 0)) % view.Contents.Count;
            if (Controls.Pressed(Act.Put))
            {
                if (view.Carried != PlayerView.None) link.Request(Ask.Put);
                else if (Controls.UsesPad && view.Contents.Count > 0) link.Request(Ask.Take, view.Contents[_chosen]);
            }
            for (var i = 0; i < view.Contents.Count && i < 3; i++)
                if (Controls.Pressed((Act)((int)Act.First + i))) link.Request(Ask.Take, view.Contents[i]);
        }

        /// <summary>This player pulled at the bag that is sealed. Nobody else hears it.</summary>
        public static event System.Action TriedSealed;

        /// <summary>What is in reach and closest to the middle of the picture.</summary>
        private void Aim(PlayerView view, Walker me)
        {
            (_target, _index) = (Target.None, PlayerView.None);
            var eye = Camera.main.transform;
            var at = me.transform.position;
            var best = WidestAimDegrees;
            for (var i = 0; i < TrainPlan.Doorways.Count; i++)
            {
                var d = TrainPlan.Doorways[i];
                // A little less than the host allows, so that it never refuses what the screen offers.
                if (!d.HasDoor || (me.Room != d.A && me.Room != d.B) || Flat(at, d.X, d.Z) > Limits.DoorReach - 0.05f) continue;
                if (Closer(LookedAt(d, eye), eye, ref best)) (_target, _index) = (Target.Door, i);
            }
            for (var i = 0; i < view.Bags.Count; i++)
            {
                if (view.Bags[i].Room < 0) continue;
                var (x, z) = TrainPlan.BagPlace(view.Bags[i].Room, view.Bags[i].Place);
                if (view.Bags[i].Room != me.Room || Flat(at, x, z) > Config.BagReachMm / 1000f - 0.05f) continue;
                if (Closer(new Vector3(x, 0.3f, z), eye, ref best)) (_target, _index) = (Target.Bag, i);
            }
            if (view.Phase != Phase.Journey && view.Phase != Phase.Free) return;
            var reach = Config.ServiceReachMm / 1000f - 0.05f;
            var (cx, cz) = TrainPlan.Counter;
            if (Net.RoomLink.Now.HasService && me.Room == TrainPlan.Restaurant && view.MyTray != Tray.Item && Flat(at, cx, cz) <= reach && Closer(new Vector3(cx, 1f, cz - 0.2f), eye, ref best)) _target = Target.Counter;
            foreach (var ring in view.Rings)
            {
                if (ring.Room != me.Room || ring.Now != BellNow.Ringing || view.MyRing != PlayerView.None) continue;
                var (x, z) = TrainPlan.ServicePlace(ring.Room, ring.Kind);
                var together = ring.Kind == BellKind.Together;
                // A bed takes two, and the host refuses a third.
                if (together && Enumerable.Range(0, view.People.Count).Count(p => p != me.Seat && view.People[p].IsServing && PassengerView.At(p) is { } there && TrainPlan.RoomAt(there.x, there.z) == ring.Room) >= 2) continue;
                if (Flat(at, x, z) <= reach && Closer(new Vector3(x, together ? 0.3f : 1.2f, together ? z : z - 0.3f), eye, ref best)) (_target, _ring) = (Target.Serve, ring.Kind);
            }
            _near = PlayerView.None;
            var front = WidestAimDegrees;
            foreach (var other in Walker.All)
            {
                if (other == me || other.Seat < 0 || other.Seat >= view.People.Count) continue;
                var p = other.transform.position;
                // Nobody hands anything through a wall, and the name of whoever is behind it is not for this player.
                if (!TrainPlan.Sees(at.x, at.z, p.x, p.z, view.ClosedDoors)) continue;
                if (Flat(at, p.x, p.z) <= Config.HandOverMm / 1000f - 0.05f && Closer(p + Vector3.up * 1.1f, eye, ref front)) _near = other.Seat;
                if (!view.People[other.Seat].HasTray || view.IsDark) continue;
                if (Flat(at, p.x, p.z) <= Config.LidReachMm / 1000f - 0.05f && Closer(p + Vector3.up * 1.1f, eye, ref best)) (_target, _index) = (Target.Lid, other.Seat);
            }
        }

        /// <summary>The point of the door closest to where the player looks. Its middle would not do for somebody who touches it.</summary>
        private static Vector3 LookedAt(Doorway d, Transform eye)
        {
            var at = eye.position;
            float gap = d.WallAlongX ? d.Z - at.z : d.X - at.x, speed = d.WallAlongX ? eye.forward.z : eye.forward.x;
            // Looking away from the wall: take the point straight ahead of the eye.
            var hit = gap * speed > 0.001f ? at + eye.forward * (gap / speed) : at;
            const float half = TrainPlan.DoorWidth / 2;
            var y = Mathf.Clamp(hit.y, 0f, TrainPlan.DoorHeight);
            return d.WallAlongX ? new Vector3(Mathf.Clamp(hit.x, d.X - half, d.X + half), y, d.Z) : new Vector3(d.X, y, Mathf.Clamp(hit.z, d.Z - half, d.Z + half));
        }

        private static bool Closer(Vector3 point, Transform eye, ref float best)
        {
            var angle = Vector3.Angle(eye.forward, point - eye.position);
            if (angle >= best) return false;
            best = angle;
            return true;
        }

        private static float Flat(Vector3 at, float x, float z) => new Vector2(at.x - x, at.z - z).magnitude;
    }
}
