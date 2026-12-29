using System.Collections.Generic;
using System.Linq;
using NotMyBag.Client;
using NotMyBag.Rules;
using UnityEngine;
using UnityEngine.Rendering;

namespace NotMyBag.Match
{
    /// <summary>The models of art/objetos1.py, objetos2.py, malas.py and servico.py, and how each item lies where there is no hand to hold it.</summary>
    public static class ItemModels
    {
        // From the right hand to the middle between both, in the clip carry_large. ItemPhotos.cs has the same.
        private static readonly Vector3 BetweenHands = new Vector3(-0.12f, 0.03f, 0.04f);
        // From the right hand to where a small thing stands on both palms, in the clip carry_small.
        private static readonly Vector3 OnPalms = new Vector3(-0.084f, -0.021f, 0.016f);
        private static readonly Vector3 InMyView = new Vector3(0.27f, -0.33f, 0.8f), SmallInMyView = new Vector3(0.12f, -0.3f, 0.55f);

        private const float LeanDegrees = 24f;
        private const short ShadowLod = 2;

        // Those that do not stand: on their back, or on their side.
        private static readonly Dictionary<string, Quaternion> Lies = new Dictionary<string, Quaternion>
        {
            ["bottle"] = Quaternion.Euler(0f, 0f, 90f), ["bucket"] = Quaternion.Euler(0f, 0f, 90f), ["clock"] = Quaternion.Euler(-90f, 0f, 0f),
            ["coal"] = Quaternion.Euler(-90f, 0f, 0f), ["ham"] = Quaternion.Euler(-90f, 0f, 0f), ["bust"] = Quaternion.Euler(-90f, 0f, 0f)
        };

        private static readonly Dictionary<string, GameObject> Loaded = new Dictionary<string, GameObject>();

        /// <summary>Reads everything while the game starts, so that the picture does not stop the first time that somebody opens a bag.</summary>
        public static void Preload()
        {
            foreach (var folder in new[] { "Items", "Service", "Bags" })
                foreach (var model in Resources.LoadAll<GameObject>("Art/" + folder)) Loaded[$"{folder}/{model.name}"] = model;
            Puppet.Preload();
        }

        /// <summary>A copy of a model under Resources/Art, or null when there is none. Whoever asks gives it its light.</summary>
        public static GameObject Make(string path, bool hasShadow = true)
        {
            if (!Loaded.TryGetValue(path, out var model)) Loaded[path] = model = Resources.Load<GameObject>("Art/" + path);
            if (model == null) return null;
            var made = Object.Instantiate(model);
            foreach (var part in made.GetComponentsInChildren<MeshRenderer>(true))
                if (!hasShadow) part.shadowCastingMode = ShadowCastingMode.Off;
                else if (part.shadowCastingMode != ShadowCastingMode.Off) ShadeSimply(part);
            return made;
        }

        /// <summary>Each lamp draws again whatever has a shadow, and with six people in the corridor that was most of the triangles. A simpler shape does for it.</summary>
        private static void ShadeSimply(MeshRenderer part)
        {
            var mesh = part.GetComponent<MeshFilter>().sharedMesh;
            if (mesh.lodCount <= ShadowLod) return;
            var shade = new GameObject("shade");
            shade.transform.SetParent(part.transform, false);
            shade.AddComponent<MeshFilter>().sharedMesh = mesh;
            var caster = shade.AddComponent<MeshRenderer>();
            (caster.sharedMaterials, caster.shadowCastingMode, caster.forceMeshLod) = (part.sharedMaterials, ShadowCastingMode.ShadowsOnly, ShadowLod);
            part.shadowCastingMode = ShadowCastingMode.Off;
        }

        /// <summary>The same, for something that moves or hangs from the camera.</summary>
        public static GameObject Make(string path, Lights lights)
        {
            var made = Make(path);
            if (made != null) foreach (var part in made.GetComponentsInChildren<Renderer>(true)) lights.Follow(part);
            return made;
        }

        /// <summary>A bone of whoever is drawn in a seat, a person or a stand-in. Null when nobody is.</summary>
        public static Transform BoneOf(int seat, string name)
        {
            var walker = Walker.All.Find(w => w.Seat == seat);
            return walker == null ? PassengerView.Bone(seat, name) : Body.Of(walker) is { } body ? body.Bone(name) : null;
        }

        public static GameObject Item(int kind, Train train)
        {
            var item = Make("Items/" + ItemKinds.All[kind].Id, train.Lights);
            if (item != null) item.AddComponent<ItemMotion>().Kind = kind;
            else (item = train.Shape("Item", PrimitiveType.Cube, Color.HSVToRGB(kind / (float)ItemKinds.All.Count, 0.6f, 0.85f))).transform.localScale = Vector3.one * (ItemKinds.All[kind].Size == ItemSize.Large ? 0.3f : 0.12f);
            return item;
        }

        /// <summary>Puts an item in somebody's hands, or in front of the eyes of the player of this window.</summary>
        /// <param name="from">The bone Prop.R, or MyHands.Holder.</param>
        public static void Hold(GameObject item, int kind, Transform from, bool mine)
        {
            var small = ItemKinds.All[kind].Size == ItemSize.Small;
            var box = BoundsOf(item);
            box.center -= item.transform.position;
            item.transform.SetParent(from, false);
            var turn = mine ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity;
            // A large one is held by its sides, at its origin. A small one stands on the palms.
            var at = small ? (mine ? SmallInMyView : OnPalms) - turn * new Vector3(box.center.x, box.min.y, box.center.z) : mine ? InMyView : BetweenHands;
            item.transform.SetLocalPositionAndRotation(at, turn);
        }

        /// <summary>Lays an item down on a point of its parent, turned and made smaller if it does not fit in this much room.</summary>
        public static void Lay(GameObject item, int kind, Transform parent, Vector3 on, Vector3 room, float yaw = 0f)
        {
            // A hen that is put down sits.
            if (item.transform.Find("legs") is { } legs) legs.gameObject.SetActive(false);
            var rest = Lies.TryGetValue(ItemKinds.All[kind].Id, out var lies) ? lies : Quaternion.identity;
            var (best, turned) = (0f, rest);
            foreach (var quarter in new[] { 0f, 90f })
            {
                item.transform.rotation = Quaternion.Euler(0f, quarter, 0f) * rest;
                var size = BoundsOf(item).size;
                var fits = Mathf.Min(1f, room.x / size.x, room.y / size.y, room.z / size.z);
                if (fits > best + 0.01f) (best, turned) = (fits, item.transform.rotation);
            }
            item.transform.rotation = turned;
            var bounds = BoundsOf(item);
            var middle = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z) - item.transform.position;
            item.transform.SetParent(parent, false);
            var turn = Quaternion.Euler(0f, yaw, 0f);
            item.transform.SetLocalPositionAndRotation(on - turn * middle * best, turn * turned);
            item.transform.localScale *= best;
        }

        /// <summary>Turns up to somebody who looks from above, in front, what Lay has put down: what stands leans back, and what lies has its far end up.</summary>
        /// <param name="reach">From that point to the wall in front, which nothing may go through.</param>
        public static void Lean(GameObject item, int kind, Transform parent, Vector3 on, float reach)
        {
            item.transform.RotateAround(parent.TransformPoint(on), parent.right, Lies.ContainsKey(ItemKinds.All[kind].Id) ? LeanDegrees : -LeanDegrees);
            var bounds = BoundsOf(item);
            var (floor, front) = (parent.TransformPoint(on).y, parent.TransformPoint(on + Vector3.forward * reach));
            var over = Vector3.Dot(bounds.center - front, parent.forward) + bounds.extents.z;
            item.transform.position += Vector3.up * (floor - bounds.min.y) - parent.forward * Mathf.Max(0f, over);
        }

        /// <summary>In the world, of everything that shows.</summary>
        public static Bounds BoundsOf(GameObject thing)
        {
            var parts = thing.GetComponentsInChildren<Renderer>();
            var all = parts[0].bounds;
            foreach (var part in parts.Skip(1)) all.Encapsulate(part.bounds);
            return all;
        }
    }

    /// <summary>What moves in an item that somebody can see: the head of the chicken, the frog, the pendulum, and the cuckoo and the alarm when they are heard.</summary>
    public sealed class ItemMotion : MonoBehaviour
    {
        private const float RingSeconds = 1.4f;

        private static readonly List<ItemMotion> All = new List<ItemMotion>();

        private Transform _head, _frog, _pendulum, _door, _bird, _hammer, _bells;
        private Vector3 _frogAt, _birdAt;
        private Quaternion _look = Quaternion.identity;
        private float _nextLook, _rungAt = float.NegativeInfinity;

        public int Kind { get; set; }

        /// <summary>There are never two of a kind, so a noise names the one that made it.</summary>
        public static void Heard(string id)
        {
            foreach (var one in All.Where(o => ItemKinds.All[o.Kind].Id == id)) one._rungAt = Time.time;
        }

        private void Awake()
        {
            (_head, _frog, _pendulum, _door) = (transform.Find("head"), transform.Find("frog"), transform.Find("pendulum"), transform.Find("door"));
            (_bird, _hammer, _bells) = (transform.Find("bird"), transform.Find("hammer"), transform.Find("bells"));
            if (_frog != null) _frogAt = _frog.localPosition;
            if (_bird != null) _birdAt = _bird.localPosition;
        }

        private void OnEnable() => All.Add(this);
        private void OnDisable() => All.Remove(this);

        private void Update()
        {
            var now = Time.time;
            var rung = now - _rungAt;
            if (_head != null)
            {
                // A hen looks at one thing, and then all at once at another.
                if (now > _nextLook) (_look, _nextLook) = (Quaternion.Euler(0f, Random.Range(-38f, 38f), Random.Range(-10f, 8f)), now + Random.Range(0.5f, 2.2f));
                _head.localRotation = Quaternion.RotateTowards(_head.localRotation, _look, 320f * Time.deltaTime);
            }
            if (_frog != null)
            {
                var hop = Mathf.Max(0f, Mathf.Sin(Mathf.Repeat(now, 4.7f) * 9f)) * (Mathf.Repeat(now, 4.7f) < 0.35f ? 0.016f : 0f);
                _frog.localPosition = _frogAt + Vector3.up * hop;
                _frog.localScale = new Vector3(1f, 1f + 0.035f * Mathf.Sin(now * 5f), 1f);
            }
            if (_pendulum != null) _pendulum.localRotation = Quaternion.Euler(0f, 0f, 13f * Mathf.Sin(now * 5.2f));
            if (_door != null)
            {
                var open = Mathf.Clamp01(rung / 0.12f) * Mathf.Clamp01((RingSeconds - rung) / 0.2f);
                _door.localRotation = Quaternion.Euler(0f, -115f * open, 0f);
                _bird.localPosition = _birdAt + Vector3.forward * (0.062f * open * (0.8f + 0.2f * Mathf.Cos(rung * 9f)));
            }
            if (_hammer == null) return;
            var beat = rung < RingSeconds ? Mathf.Sin(now * 90f) : 0f;
            _hammer.localRotation = Quaternion.Euler(0f, 0f, beat * 12f);
            _bells.localRotation = Quaternion.Euler(0f, 0f, beat * 1.5f);
        }
    }
}
