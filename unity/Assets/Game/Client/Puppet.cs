using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace NotMyBag.Client
{
    public enum PuppetHands : byte { None, Point, ShowHands, Shrug }

    /// <summary>What a puppet shows. Whoever fills it may only use what everybody has been told.</summary>
    public struct PuppetState
    {
        /// <summary>Metres each second along the floor, in the world.</summary>
        public Vector3 Velocity;
        /// <summary>From 0, standing, to 1, crouching.</summary>
        public float Crouch;
        public bool AtBag, HasLarge, HasSmall, HasTray, IsServing, Gives, Sits, IsConvicted, HasLantern;
        public PuppetHands Hands;
        /// <summary>Degrees, more is lower, for a hand that points.</summary>
        public float Pitch;
        /// <summary>Bits: ink on the fingertips, paint on the hand, coal on the cuff.</summary>
        public int Stains;
        /// <summary>Where the puppet turns to, whatever its owner looks at.</summary>
        public Vector3? Facing;
        /// <summary>For somebody who sits still: which way they face in the world, in degrees, and how far their head turns from there.</summary>
        public float? Yaw;
        public float Look;
    }

    /// <summary>
    /// One of the characters of art/bonecos.py or the inspector, moved by code: there is no animator controller. Legs follow the real
    /// speed, so that the feet hold the floor, and arms are layers on top of them.
    /// </summary>
    public sealed class Puppet : MonoBehaviour
    {
        /// <summary>In the order of the voices in Boot: every four seats, the four characters.</summary>
        public static readonly string[] Passengers = { "puppet_widow", "puppet_salesman", "puppet_conductor", "puppet_nurse" };
        public const string Inspector = "inspector";
        public const float InspectorScale = 1.235f;

        // Metres that each clip was made to go in one round. They come from art/anima1.py.
        private const float WalkStride = 1.75f, RunStride = 5.5f * 13f / 30f, CrouchStride = 1.08f, WalkSpeed = 3.5f, RunSpeed = 5.5f;
        private const float BlendSeconds = 0.15f, TurnSeconds = 0.12f, JawDegrees = 15f, LidDegrees = 65f, BlinkSeconds = 0.16f;
        // ArtImport divides every colour with a texture by the brightness of the texture, and so must this.
        private const float TextureMean = 0.6f, TooClose = 0.45f, LookSeconds = 0.15f;
        // What hangs from these is part of the picture of a person.
        private static readonly string[] Holders = { "Prop.R", "Prop.L", "Tray", "Coat" };

        // The clips that take the whole body, and those that go as far as the body goes.
        private static readonly string[] Whole = { "convicted", "sit", "open_bag" }, Steps = { "crouch", "run", "walk" };
        private static readonly Dictionary<int, Material> PlayerCloth = new Dictionary<int, Material>();
        private static Dictionary<string, AnimationClip> _clips;
        private static readonly Dictionary<string, GameObject> Loaded = new Dictionary<string, GameObject>();

        private enum Layer { Body, Torso, Arms, RightArm, LeftArm }

        private sealed class Track
        {
            public AnimationClipPlayable Clip;
            public int Input;
            public float Seconds, Time, Weight, Wanted;
        }

        private readonly Dictionary<string, Track>[] _tracks = new Dictionary<string, Track>[5];
        private readonly AnimationMixerPlayable[] _mixers = new AnimationMixerPlayable[5];
        private readonly Dictionary<string, Transform> _bones = new Dictionary<string, Transform>();
        private readonly GameObject[] _stains = new GameObject[3];
        private readonly System.Random _random = new System.Random();
        private readonly List<AvatarMask> _masks = new List<AvatarMask>();
        private AnimationLayerMixerPlayable _layers;
        private PlayableGraph _graph;
        private Renderer[] _renderers;
        private float _phase, _legs, _yaw, _yawSpeed, _voice, _jaw, _blinkAt, _moving, _running, _look, _lookSpeed;
        private bool _hadLarge, _gave, _shown = true;

        /// <summary>With what they hold.</summary>
        public bool Shown
        {
            get => _shown;
            set
            {
                if (_shown == value) return;
                _shown = value;
                foreach (var part in _renderers) part.forceRenderingOff = !value;
                foreach (var bone in Holders) _bones[bone].gameObject.SetActive(value);
            }
        }

        /// <summary>People have no weight, so the camera can end up inside somebody, and would see them from the inside.</summary>
        public static bool IsInTheWay(Vector3 place)
        {
            var eye = Camera.main.transform.position - place;
            return new Vector2(eye.x, eye.z).magnitude < TooClose;
        }

        /// <summary>A bone, for what is held: Prop.R, Prop.L, Tray or Coat.</summary>
        public Transform Bone(string name) => _bones[name];

        /// <summary>The same character, but only the hands and sleeves that they see of themselves.</summary>
        public static string HandsOf(string character) => character.Replace("puppet_", "hands_");
        private static GameObject Load(string character) => Resources.Load<GameObject>((character.StartsWith("hands_") ? "Art/Hands/" : "Art/People/") + character);

        /// <summary>Reads everybody while the game starts, so that the picture does not stop when the first one comes in, or the inspector.</summary>
        public static void Preload()
        {
            foreach (var character in Passengers.Concat(Passengers.Select(HandsOf)).Append(Inspector)) Loaded[character] = Load(character);
            _clips ??= Resources.LoadAll<AnimationClip>("Art/Clips/puppet").ToDictionary(c => c.name);
        }

        public static Puppet Create(string character, Transform parent, int seat = 0, float scale = 1f)
        {
            var puppet = Instantiate(Loaded.TryGetValue(character, out var model) ? model : Load(character), parent, false).AddComponent<Puppet>();
            puppet.transform.localScale = Vector3.one * scale;
            puppet.Build(seat);
            return puppet;
        }

        private void Build(int seat)
        {
            _clips ??= Resources.LoadAll<AnimationClip>("Art/Clips/puppet").ToDictionary(c => c.name);
            foreach (var bone in transform.Find("Puppet").GetComponentsInChildren<Transform>()) _bones[bone.name] = bone;
            _renderers = GetComponentsInChildren<Renderer>(true);
            foreach (var part in _renderers)
            {
                if (part.name.StartsWith("badge_")) part.gameObject.SetActive(part.name == "badge_" + Walker.ColourOf(seat));
                part.sharedMaterials = part.sharedMaterials.Select(m => m.name == "player" ? ClothOf(seat, m) : m).ToArray();
            }
            var marks = new[] { "stain_ink", "stain_paint", "stain_coal" };
            for (var i = 0; i < marks.Length; i++) _stains[i] = transform.Find(marks[i])?.gameObject;
            _blinkAt = Time.time + 1f + (float)_random.NextDouble() * 4f;

            var animator = TryGetComponent<Animator>(out var there) ? there : gameObject.AddComponent<Animator>();
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            _graph = PlayableGraph.Create(name);
            _graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            _layers = AnimationLayerMixerPlayable.Create(_graph, _tracks.Length);
            Add(Layer.Body, null, "idle", "walk", "run", "crouch", "open_bag", "sit", "convicted");
            Add(Layer.Torso, "Spine", "serve");
            Add(Layer.Arms, "Shoulder.", "carry_large", "carry_tray", "carry_small", "bag_put_take", "hand_over", "show_hands", "shrug");
            Add(Layer.RightArm, "Shoulder.R", "point");
            Add(Layer.LeftArm, "Shoulder.L", "lantern");
            AnimationPlayableOutput.Create(_graph, "body", animator).SetSourcePlayable(_layers);
            _graph.Play();
            On(Layer.Body, "idle").Weight = 1f;
        }

        private static Material ClothOf(int seat, Material plain)
        {
            var colour = Walker.ColourOf(seat);
            if (!PlayerCloth.TryGetValue(colour, out var cloth) || cloth == null) PlayerCloth[colour] = cloth = new Material(plain) { name = "player", color = (Walker.SeatColour(seat).linear / TextureMean).gamma };
            return cloth;
        }

        /// <param name="from">The layer moves the bones whose way passes by this name, or all of them.</param>
        private void Add(Layer layer, string from, params string[] clips)
        {
            var i = (int)layer;
            _mixers[i] = AnimationMixerPlayable.Create(_graph, clips.Length);
            _tracks[i] = new Dictionary<string, Track>();
            for (var k = 0; k < clips.Length; k++)
            {
                var clip = _clips[clips[k]];
                var track = _tracks[i][clips[k]] = new Track { Clip = AnimationClipPlayable.Create(_graph, clip), Input = k, Seconds = clip.length };
                _graph.Connect(track.Clip, 0, _mixers[i], k);
            }
            _graph.Connect(_mixers[i], 0, _layers, i);
            if (from == null) return;
            var mask = new AvatarMask { transformCount = _bones.Count };
            var n = 0;
            foreach (var bone in _bones.Values)
            {
                var path = bone.name;
                for (var up = bone.parent; up != transform; up = up.parent) path = up.name + "/" + path;
                mask.SetTransformPath(n, path);
                mask.SetTransformActive(n++, path.Contains("/" + from));
            }
            _layers.SetLayerMaskFromAvatarMask((uint)i, mask);
            _masks.Add(mask);
        }

        private Track On(Layer layer, string clip) => _tracks[(int)layer][clip];

        /// <summary>How loud the voice of this person is now, from 0 to 1. It opens the mouth.</summary>
        public void Speak(float volume) => _voice = Mathf.Clamp01(volume);

        /// <summary>Call it once in each frame, after the body has moved. A whole second takes any pose at once.</summary>
        public void Show(in PuppetState state, float seconds)
        {
            for (var i = 0; i < _stains.Length; i++)
            {
                var on = (state.Stains >> i & 1) != 0;
                if (_stains[i] != null && _stains[i].activeSelf != on) _stains[i].SetActive(on);
            }
            Turn(state, seconds);
            var direction = Legs(state, seconds);
            Arms(state);
            for (var i = 0; i < _tracks.Length; i++) Blend(i, seconds);
            _graph.Evaluate(0f);

            // The hips look where the feet go, and everything above them where the person looks.
            _legs = Mathf.MoveTowards(_legs, direction, 540f * seconds);
            var (hips, spine) = (_bones["Hips"], _bones["Spine"]);
            var above = spine.rotation;
            hips.rotation = Quaternion.AngleAxis(_legs, Vector3.up) * hips.rotation;
            spine.rotation = above;
            if (On(Layer.RightArm, "point").Weight is var aim && aim > 0f) Aim(state.Pitch, aim);
            _look = Mathf.SmoothDamp(_look, state.Look, ref _lookSpeed, LookSeconds, Mathf.Infinity, seconds);
            if (_look != 0f) _bones["Head"].rotation = Quaternion.AngleAxis(_look, Vector3.up) * _bones["Head"].rotation;
            Face(seconds);
        }

        private void Turn(in PuppetState state, float seconds)
        {
            if (state.Yaw is { } still)
            {
                transform.rotation = Quaternion.Euler(0f, still, 0f);
                (_yaw, _yawSpeed) = (transform.localEulerAngles.y, 0f);
                return;
            }
            var wanted = 0f;
            if (state.Facing is { } point)
            {
                var way = transform.parent.InverseTransformPoint(point) - transform.localPosition;
                if (new Vector2(way.x, way.z).sqrMagnitude > 0.01f) wanted = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg;
            }
            _yaw = Mathf.SmoothDampAngle(_yaw, wanted, ref _yawSpeed, TurnSeconds, Mathf.Infinity, seconds);
            transform.localRotation = Quaternion.Euler(0f, _yaw, 0f);
        }

        /// <summary>Moves the legs as far as the body went, and gives the side to which they step.</summary>
        private float Legs(in PuppetState state, float seconds)
        {
            var way = Quaternion.Inverse(transform.rotation) * new Vector3(state.Velocity.x, 0f, state.Velocity.z) / transform.lossyScale.x;
            var speed = way.magnitude;
            var side = speed > 0.2f ? Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg : 0f;
            // Straight to the side counts as forward, or a small change would turn the hips around.
            var back = Mathf.Abs(side) > 100f;
            if (back) side -= Mathf.Sign(side) * 180f;

            _moving = Mathf.MoveTowards(_moving, Mathf.InverseLerp(0.1f, 1.2f, speed), seconds / BlendSeconds);
            _running = Mathf.MoveTowards(_running, Mathf.InverseLerp(WalkSpeed, RunSpeed, speed), seconds / BlendSeconds);
            var crouch = Mathf.Clamp01(state.Crouch);
            var stride = Mathf.Lerp(Mathf.Lerp(WalkStride, RunStride, _running), CrouchStride, crouch);
            if (speed > 0.1f) _phase = Mathf.Repeat(_phase + (back ? -speed : speed) * seconds / stride, 1f);
            // Somebody who stops low rests on both feet, which are down together at 0 and at one half.
            else if (crouch > 0.5f) _phase = Mathf.Repeat(Mathf.MoveTowards(_phase, Mathf.Round(_phase * 2f) / 2f, seconds), 1f);

            var whole = state.IsConvicted ? "convicted" : state.Sits ? "sit" : state.AtBag ? "open_bag" : null;
            foreach (var clip in Whole) Want(Layer.Body, clip, clip == whole);
            var legs = whole == null ? 1f : 0f;
            On(Layer.Body, "crouch").Wanted = legs * crouch;
            On(Layer.Body, "run").Wanted = legs * (1f - crouch) * _moving * _running;
            On(Layer.Body, "walk").Wanted = legs * (1f - crouch) * _moving * (1f - _running);
            On(Layer.Body, "idle").Wanted = legs * (1f - crouch) * (1f - _moving);
            foreach (var clip in Steps) On(Layer.Body, clip).Time = _phase * On(Layer.Body, clip).Seconds;
            return whole == null ? side : 0f;
        }

        private void Arms(in PuppetState state)
        {
            // Everybody sees a large item appear, so they may see the hands that took it. A small one must leave no trace.
            var gripped = state.AtBag && state.HasLarge != _hadLarge;
            var gives = state.Gives && !_gave;
            (_hadLarge, _gave) = (state.HasLarge, state.Gives);
            var busy = state.AtBag || state.Sits || state.IsConvicted;
            var once = Once("bag_put_take", gripped) | Once("hand_over", gives);
            var free = !once && !busy;
            Want(Layer.Arms, "show_hands", free && state.Hands == PuppetHands.ShowHands);
            Want(Layer.Arms, "shrug", free && state.Hands == PuppetHands.Shrug && !Over(Layer.Arms, "shrug"));
            Want(Layer.RightArm, "point", !state.AtBag && !state.IsConvicted && state.Hands == PuppetHands.Point);
            var gesture = state.Hands is PuppetHands.ShowHands or PuppetHands.Shrug;
            Want(Layer.Torso, "serve", free && state.IsServing);
            Want(Layer.Arms, "carry_tray", free && !gesture && state.HasTray && !state.IsServing);
            Want(Layer.Arms, "carry_small", free && !gesture && state.HasSmall);
            Want(Layer.Arms, "carry_large", free && !gesture && state.HasLarge && !state.HasTray);
            Want(Layer.LeftArm, "lantern", state.HasLantern && !busy);
        }

        /// <summary>Plays a clip to its end, however short the reason was.</summary>
        private bool Once(string clip, bool starts)
        {
            var track = On(Layer.Arms, clip);
            if (starts) (track.Time, track.Wanted) = (0f, 1f);
            else if (track.Time >= track.Seconds - BlendSeconds) track.Wanted = 0f;
            return track.Wanted > 0f;
        }

        private bool Over(Layer layer, string clip) => On(layer, clip) is var t && t.Wanted > 0f && t.Time >= t.Seconds - BlendSeconds;

        private void Want(Layer layer, string clip, bool on)
        {
            var track = On(layer, clip);
            if (on && track.Wanted == 0f && track.Weight == 0f) track.Time = 0f;
            track.Wanted = on ? 1f : 0f;
        }

        private static bool Loops(string clip) => clip is "idle" or "serve" or "sit" or "carry_large" or "carry_small" or "carry_tray" or "lantern";

        private void Blend(int layer, float seconds)
        {
            var (sum, most) = (0f, 0f);
            foreach (var pair in _tracks[layer])
            {
                var track = pair.Value;
                track.Weight = Mathf.MoveTowards(track.Weight, track.Wanted, seconds / BlendSeconds);
                sum += track.Weight;
                most = Mathf.Max(most, track.Weight);
                if (track.Weight <= 0f) continue;
                if (pair.Key is not ("walk" or "run" or "crouch")) track.Time = Loops(pair.Key) ? Mathf.Repeat(track.Time + seconds, track.Seconds) : Mathf.Min(track.Time + seconds, track.Seconds);
                track.Clip.SetTime(track.Time);
            }
            // A mixer fills what is missing up to 1 with the pose at rest, so its clips always make 1 together.
            foreach (var track in _tracks[layer].Values) _mixers[layer].SetInputWeight(track.Input, sum > 0f ? track.Weight / sum : 0f);
            _layers.SetInputWeight(layer, layer == 0 ? 1f : Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, Mathf.Max(most, sum))));
        }

        /// <summary>Turns the shoulder until the finger points where the person looks.</summary>
        private void Aim(float pitch, float weight)
        {
            var arm = _bones["UpperArm.R"];
            var along = _bones["Index.R"].position - arm.position;
            var wanted = transform.parent.rotation * Quaternion.Euler(pitch, 0f, 0f) * Vector3.forward;
            // Only once the arm is up: on the way there it keeps its own path.
            var up = Mathf.Clamp01((On(Layer.RightArm, "point").Time - 0.12f) / 0.2f) * weight;
            arm.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(along, wanted), up) * arm.rotation;
        }

        private void Face(float seconds)
        {
            // Opens at once and closes slowly, as a jaw on a string does.
            _jaw = Mathf.MoveTowards(_jaw, _voice, seconds / (_voice > _jaw ? 0.04f : 0.12f));
            _bones["Jaw"].localRotation = Quaternion.Euler(JawDegrees * _jaw, 0f, 0f);
            var since = Time.time - _blinkAt;
            if (since > BlinkSeconds) _blinkAt = Time.time + 1.5f + (float)_random.NextDouble() * 4.5f;
            var shut = since > 0f && since < BlinkSeconds ? Mathf.Sin(since / BlinkSeconds * Mathf.PI) : 0f;
            _bones["Lids"].localRotation = Quaternion.Euler(LidDegrees * shut, 0f, 0f);
        }

        private void OnDestroy()
        {
            if (_graph.IsValid()) _graph.Destroy();
            // They do not go away with the puppet.
            foreach (var mask in _masks) Destroy(mask);
        }
    }
}
