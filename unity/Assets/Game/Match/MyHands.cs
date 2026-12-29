using System;
using NotMyBag.Client;
using NotMyBag.Rules;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Scripting;

namespace NotMyBag.Match
{
    /// <summary>
    /// The hands that the player of this window sees of themselves, while they do something: the same puppet, the same clips and the same
    /// marks that the others see, held up in front of the eyes. The sleeves always end below the picture, wherever the hands are.
    /// </summary>
    [StartsWithGame, Preserve, DefaultExecutionOrder(100)]
    public sealed class MyHands : MonoBehaviour
    {
        /// <summary>What this player holds hangs from here: in the axes of the camera, and in metres.</summary>
        public static Transform Holder => _holder != null ? _holder : _holder = NewHolder();
        private static Transform _holder;

        // Where the feet of the puppet are, seen from the eye, to bring the hands of each clip to their place in the picture.
        private static readonly Vector3 Carry = new Vector3(0.26f, -1.36f, 0.45f), Show = new Vector3(0.12f, -1.36f, 0.2f), Tray = new Vector3(0f, -1.5f, 0.5f), Serve = new Vector3(0.1f, -1.36f, 0.35f),
            Give = new Vector3(0.1f, -1.36f, 0.25f), Palms = new Vector3(0f, -1.47f, 0.32f), Point = new Vector3(0.13f, -1.47f, 0.2f), Shrug = new Vector3(0f, -1.3f, 0.42f);
        // The wrist at a handle of the tray, from the middle of it, and where a sleeve ends.
        private static readonly Vector3 Handle = new Vector3(0.335f, 0.01f, -0.1f), Elbow = new Vector3(0.34f, -0.6f, -0.05f);
        // The farthest points of what may be held.
        private static readonly Vector3[] Corners = { new Vector3(-0.38f, -0.45f, 0.95f), new Vector3(0f, -0.3f, 1.05f), new Vector3(0.36f, -0.25f, 0.95f), new Vector3(0.5f, -0.35f, 0.8f) };
        private const float UpSeconds = 0.2f, MoveSeconds = 0.07f, Below = 0.45f, Smallest = 0.28f, Forearm = 0.21f, Sleeve = 0.23f, WristToFingers = 0.115f, DipSeconds = 0.45f;

        private readonly Transform[] _upper = new Transform[2], _fore = new Transform[2], _hand = new Transform[2];
        private readonly Vector3[] _rest = new Vector3[6];
        private Puppet _puppet;
        private int _character = -1, _count;
        private float _up, _atBag, _atTray, _dipAt = float.NegativeInfinity;
        private Vector3 _feet, _speed;
        private PuppetState _last;

        /// <summary>For the checks: whether they show, and where a hand is.</summary>
        public static MyHands Current { get; private set; }
        public bool Shown => _up > 0f;
        public Vector3 Wrist(int side) => _hand[side].position;

        private void Awake() => Current = this;

        private static Transform NewHolder()
        {
            var holder = new GameObject("Mine").transform;
            holder.SetParent(Camera.main.transform, false);
            return holder;
        }

        private void Make(int character)
        {
            if (_puppet != null) Destroy(_puppet.gameObject);
            _character = character;
            _puppet = Puppet.Create(Puppet.HandsOf(Puppet.Passengers[character]), Holder);
            var lights = FindAnyObjectByType<Lights>();
            foreach (var part in _puppet.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                lights.Follow(part);
                // The arms leave the place where the clips have them.
                (part.shadowCastingMode, part.updateWhenOffscreen) = (ShadowCastingMode.Off, true);
            }
            for (var i = 0; i < 2; i++)
            {
                var side = i == 0 ? ".L" : ".R";
                (_upper[i], _fore[i], _hand[i]) = (_puppet.Bone("UpperArm" + side), _puppet.Bone("Forearm" + side), _puppet.Bone("Hand" + side));
                (_rest[i * 3], _rest[i * 3 + 1], _rest[i * 3 + 2]) = (_upper[i].localPosition, _fore[i].localPosition, _hand[i].localPosition);
            }
        }

        // After the camera, the body and the bags have moved.
        private void LateUpdate()
        {
            var me = Walker.Mine;
            var body = me == null || Walker.Watching.HasValue ? null : Body.Of(me);
            if (body == null)
            {
                _up = 0f;
                if (_puppet != null) _puppet.Shown = false;
                return;
            }
            if (_puppet == null || _character != Body.CharacterOf(me.Seat)) Make(Body.CharacterOf(me.Seat));
            var view = PlayerLink.View;
            // The same that the others see, so that whoever plays learns how they look.
            var state = body.State;
            var tray = view.MyTray != Rules.Tray.None && state.Hands == PuppetHands.None && !state.HasLarge && !state.HasSmall;
            var busy = state.AtBag || state.HasLarge || state.HasSmall || tray || state.IsServing || state.Gives || state.Hands != PuppetHands.None;
            _up = Mathf.MoveTowards(_up, busy ? 1f : 0f, Time.deltaTime / UpSeconds);
            _puppet.Shown = _up > 0f;
            if (_up == 0f) return;
            // On the way down they keep the last pose.
            if (busy) _last = state; else (state, tray) = (_last, _atTray > 0f);
            state.Stains = body.State.Stains;
            var holds = state.HasLarge || state.HasSmall;
            Pose(state, tray, holds, view);
        }

        private void Pose(PuppetState state, bool tray, bool holds, PlayerView view)
        {
            var seconds = Time.deltaTime;
            var feet = state.Hands switch { PuppetHands.ShowHands => Palms, PuppetHands.Point => Point, PuppetHands.Shrug => Shrug, _ => state.IsServing ? Serve : state.Gives ? Give : state.HasSmall ? Show : tray ? Tray : Carry };
            _feet = _up < 0.2f ? feet : Vector3.SmoothDamp(_feet, feet, ref _speed, MoveSeconds);
            _atBag = Mathf.MoveTowards(_atBag, state.AtBag ? 1f : 0f, seconds / UpSeconds);
            _atTray = Mathf.MoveTowards(_atTray, tray ? 1f : 0f, seconds / UpSeconds);
            Holder.localScale = Vector3.one * (state.AtBag ? 1f : Room());

            for (var i = 0; i < 2; i++)
            {
                (_upper[i].localPosition, _fore[i].localPosition, _hand[i].localPosition) = (_rest[i * 3], _rest[i * 3 + 1], _rest[i * 3 + 2]);
                _upper[i].localScale = _fore[i].localScale = Vector3.one;
            }
            _puppet.transform.localPosition = _feet;
            var bag = Bags.Current.HandsAt(state.AtBag ? view.MyBagInUse : PlayerView.None);
            var free = !holds && !tray;
            // Two hands on the sides of a tray look the same as on the sides of something large.
            var pose = new PuppetState { AtBag = state.AtBag && free, HasLarge = holds && !state.HasSmall || tray && !state.IsServing, HasSmall = state.HasSmall, IsServing = state.IsServing, Gives = state.Gives, Hands = state.Hands, Stains = state.Stains,
                Yaw = bag.HasValue && free ? bag.Value.Yaw : (float?)null };
            _puppet.Show(pose, seconds);
            if (!pose.Yaw.HasValue) _puppet.transform.localRotation = Quaternion.identity;

            if (_count != view.Contents.Count) (_count, _dipAt) = (view.Contents.Count, view.IsBagOpen && _count >= 0 ? Time.time : _dipAt);
            if (!view.IsBagOpen) _count = -1;
            var dip = Mathf.Sin(Mathf.Clamp01((Time.time - _dipAt) / DipSeconds) * Mathf.PI);
            var size = Holder.lossyScale.x;
            var down = Holder.up * (-Below * size * (1f - Mathf.SmoothStep(0f, 1f, _up)));
            for (var i = 0; i < 2; i++)
            {
                var side = i == 0 ? -1f : 1f;
                var (at, turn) = (_hand[i].position, _hand[i].rotation);
                // While it serves, the right hand leaves the tray to the left one.
                if (_atTray > 0f && (i == 0 || !state.IsServing)) at = Vector3.Lerp(at, Holder.TransformPoint(ServiceView.TrayInMyView + new Vector3(Handle.x * side, Handle.y, Handle.z)), Mathf.SmoothStep(0f, 1f, _atTray));
                // Whoever comes to a bag with something large opens it with the left hand, and with a tray, with the right one.
                if (bag is { } grip && (free || i == (holds ? 0 : 1)))
                {
                    var on = Vector3.Lerp(i == 0 ? grip.Left : grip.Right, grip.Inside, dip * 0.8f) + turn * Vector3.up * WristToFingers;
                    at = Vector3.Lerp(at, on, Mathf.SmoothStep(0f, 1f, _atBag));
                }
                Reach(i, at + down, turn, Holder.TransformPoint(new Vector3(Elbow.x * side, Elbow.y, Elbow.z)), size);
            }
        }

        /// <summary>Puts a hand there, and draws a straight sleeve from it to the elbow. The bones of a puppet rest without any turn, with the elbow above the wrist.</summary>
        private void Reach(int i, Vector3 wrist, Quaternion turn, Vector3 elbow, float size)
        {
            var way = (elbow - wrist).normalized;
            var arm = Quaternion.FromToRotation(turn * Vector3.up, way) * turn;
            var bend = wrist + way * (Forearm * size);
            var stretch = Mathf.Max(0.1f, Vector3.Distance(bend, elbow) / (Sleeve * size));
            _upper[i].SetPositionAndRotation(bend + way * (Sleeve * size * stretch), arm);
            _upper[i].localScale = new Vector3(1f, stretch, 1f);
            // Turned the same way as the sleeve, so that this takes the stretch out again.
            _fore[i].localScale = new Vector3(1f, 1f / stretch, 1f);
            _fore[i].SetPositionAndRotation(bend, arm);
            _hand[i].SetPositionAndRotation(wrist, turn);
        }

        /// <summary>
        /// With a wall in front, everything that is held comes closer to the eye and gets smaller by the same: the picture stays as it was,
        /// and nothing goes through the wall.
        /// </summary>
        private float Room()
        {
            var eye = Camera.main.transform;
            var room = 1f;
            foreach (var corner in Corners)
            {
                var way = eye.TransformDirection(corner);
                if (Physics.Raycast(eye.position, way, out var hit, corner.magnitude)) room = Mathf.Min(room, hit.distance / corner.magnitude);
                // Nobody bumps into a window, but the glass is there.
                var glass = way.z > 0f ? TrainPlan.Width - eye.position.z : -eye.position.z;
                if (glass / way.z is var part && part > 0f) room = Mathf.Min(room, part);
            }
            return Mathf.Max(Smallest, room * 0.95f);
        }
    }
}
