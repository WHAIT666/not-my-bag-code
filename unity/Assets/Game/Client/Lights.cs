using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace NotMyBag.Client
{
    /// <summary>
    /// The lamps of the train. Each is a wide spot that points down and a weak fill without shadows, and both light only their room.
    /// A spot with its shadow at full strength also lights the rooms behind open doors. See LightZones and ShadowPicker.
    /// </summary>
    public sealed class Lights : MonoBehaviour
    {
        private const float SpotIntensity = 6.5f, SpotRange = 7f, OuterAngle = 130f, InnerAngle = 75f, FillIntensity = 1.5f, FillRange = 6f, Glow = 1.4f;
        // What a lamp of 2700 K looks like to eyes that are used to it. In a picture the true number turns everything orange, and the blue player green.
        private const float Kelvin = 3700f;
        private const float WavesPerSecond = 2.5f, ShakePerPoint = 0.14f, DeepestShake = 0.7f, BelowCeiling = 0.12f, FullLampArea = 7f;
        public const float BlinkSeconds = 0.5f;
        private const float BlinkDepth = 0.85f, LowSeconds = 0.8f, LowDepth = 0.4f;

        private sealed class Lamp
        {
            public int Room;
            public float Share;
            public Light Spot, Fill;
            public UniversalAdditionalLightData SpotLayers;
            public Material Bulb;
        }

        private readonly List<Lamp> _lamps = new List<Lamp>();
        private readonly int[] _unrest = new int[TrainPlan.Rooms.Count];
        private readonly List<Renderer> _moving = new List<Renderer>(), _parts = new List<Renderer>();
        private ShadowPicker _picker;
        private bool _warned;
        private float _warnedAt = float.NegativeInfinity, _waves;

        /// <summary>From 0, off, to 1.</summary>
        public float Power { private get; set; } = 1f;
        /// <summary>The tunnel is near, or here. The lamps of the whole train blink when it begins.</summary>
        public bool Warned
        {
            set
            {
                if (value && !_warned) _warnedAt = Time.time;
                _warned = value;
            }
        }
        /// <summary>One bit per doorway. Light stops at these.</summary>
        public int ClosedDoors { get; set; }
        /// <summary>How many lamps may cast shadows at once. 0 for a slow PC: the light still stays in its room.</summary>
        public int ShadowLimit { get; set; } = LightZones.MaxShadows;
        /// <summary>How many lamps cast shadows now.</summary>
        public int ShadowCount => _picker.Count;

        /// <summary>The lamps of a room shake more with each point of noise in it.</summary>
        public void SetUnrest(int room, int points) => _unrest[room] = points;

        /// <summary>The part of their light that the lamps of a room keep. Slow waves: never more than three flashes in a second.</summary>
        public static float Shake(int room, int points, float seconds)
        {
            var depth = Mathf.Min(DeepestShake, points * ShakePerPoint);
            // Whoever cannot have flicker sees a lamp that stays lower with each point, and learns the same.
            return 1f - depth * (Settings.Now.FewerFlashes ? 0.5f : Mathf.PerlinNoise(seconds * WavesPerSecond, room * 7.3f));
        }

        /// <summary>The part of their light that all lamps keep, this long after the warning. Once down and up. Whoever cannot have flicker sees them go down slowly and stay there.</summary>
        public static float Blink(float since) => since < 0f ? 1f : Settings.Now.FewerFlashes ? 1f - LowDepth * Mathf.SmoothStep(0f, 1f, since / LowSeconds)
            : since < BlinkSeconds ? 1f - BlinkDepth * Mathf.Sin(since / BlinkSeconds * Mathf.PI) : 1f;

        /// <summary>Makes a light shine only on what is in a room, or outside with -1. A new light shines on nothing until this is called.</summary>
        public static void Only(Light light, int room) => light.GetUniversalAdditionalLightData().renderingLayers = LightZones.Of(room);

        /// <summary>Gives a thing and all its parts the light of a room, or of the outside with -1. For whatever is not made by Train.</summary>
        public static void Put(GameObject thing, int room)
        {
            foreach (var part in thing.GetComponentsInChildren<Renderer>(true)) part.renderingLayerMask = LightZones.Of(room);
        }

        /// <summary>Something that moves, or that will be put in its place later. It gets the light of wherever it is.</summary>
        public void Follow(Renderer part) => _moving.Add(part);

        /// <param name="bulbs">The material of the bulbs, with emission turned on.</param>
        public void Build(Material bulbs)
        {
            var places = new List<(int, float, float)>();
            for (var room = 0; room < TrainPlan.Rooms.Count; room++)
            {
                var r = TrainPlan.Rooms[room];
                // One lamp would leave the ends of a long corridor in the dark.
                var count = Mathf.Max(1, Mathf.RoundToInt((r.X1 - r.X0) / 4f));
                for (var i = 0; i < count; i++)
                {
                    var at = new Vector3(Mathf.Lerp(r.X0, r.X1, (i + 0.5f) / count), TrainPlan.CeilingHeight - BelowCeiling, r.CentreZ);
                    var lamp = NewLamp(room, at, new Material(bulbs));
                    // The passages are so small that a whole lamp would burn their walls white.
                    lamp.Share = Mathf.Clamp((r.X1 - r.X0) * (r.Z1 - r.Z0) / count / FullLampArea, 0.35f, 1f);
                    _lamps.Add(lamp);
                    places.Add((room, at.x, at.z));
                }
            }
            _picker = new ShadowPicker(places);
        }

        private Lamp NewLamp(int room, Vector3 at, Material bulb)
        {
            var holder = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            holder.name = "Lamp";
            Destroy(holder.GetComponent<Collider>());
            holder.transform.SetParent(transform);
            holder.transform.localPosition = at;
            holder.transform.localScale = Vector3.one * 0.16f;
            var glass = holder.GetComponent<Renderer>();
            (glass.sharedMaterial, glass.renderingLayerMask, glass.shadowCastingMode) = (bulb, LightZones.Of(room), ShadowCastingMode.Off);

            var lamp = new Lamp { Room = room, Bulb = bulb, Spot = NewLight(LightType.Spot, SpotRange), Fill = NewLight(LightType.Point, FillRange) };
            (lamp.Spot.spotAngle, lamp.Spot.innerSpotAngle) = (OuterAngle, InnerAngle);
            lamp.Spot.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            lamp.SpotLayers = lamp.Spot.GetUniversalAdditionalLightData();
            // Walls of every room stop the light, not only those that it shines on.
            (lamp.SpotLayers.customShadowLayers, lamp.SpotLayers.shadowRenderingLayers) = (true, uint.MaxValue);
            return lamp;

            Light NewLight(LightType type, float range)
            {
                var light = new GameObject(type.ToString()).AddComponent<Light>();
                light.transform.SetParent(holder.transform, false);
                (light.type, light.range, light.color, light.useColorTemperature, light.colorTemperature, light.shadows) = (type, range, Color.white, true, Kelvin, LightShadows.None);
                Only(light, room);
                return light;
            }
        }

        // After the camera and the people have moved.
        private void LateUpdate()
        {
            var eye = Camera.main.transform.position;
            _picker.Step(eye.x, eye.z, ClosedDoors, Power > 0f ? ShadowLimit : 0, Time.deltaTime);
            var since = _warned ? Time.time - _warnedAt : -1f;
            // The waves of a noisy room wait for the blink, or together they could be too many flashes.
            if (since < 0f || since >= BlinkSeconds) _waves += Time.deltaTime;
            var level = Power * Blink(since);
            for (var i = 0; i < _lamps.Count; i++)
            {
                var lamp = _lamps[i];
                var shake = level * Shake(lamp.Room, _unrest[lamp.Room], _waves);
                lamp.Spot.enabled = lamp.Fill.enabled = shake > 0f;
                (lamp.Spot.intensity, lamp.Fill.intensity) = (SpotIntensity * shake * lamp.Share, FillIntensity * shake * lamp.Share);
                lamp.Bulb.SetColor("_EmissionColor", Mathf.CorrelatedColorTemperatureToRGB(Kelvin) * (Glow * shake));
                var strength = _picker.Strength(i);
                lamp.Spot.shadows = strength > 0f ? LightShadows.Soft : LightShadows.None;
                lamp.Spot.shadowStrength = strength;
                // With a half shadow, the light would go through the wall.
                lamp.SpotLayers.renderingLayers = strength >= 1f ? LightZones.Reach(lamp.Room, ClosedDoors) : LightZones.Of(lamp.Room);
            }
            for (var i = _moving.Count - 1; i >= 0; i--)
            {
                if (_moving[i] == null) _moving.RemoveAt(i);
                // What somebody holds has the light of that person, even when it goes into a wall.
                else Put(_moving[i], _moving[i].transform.root.position);
            }
            foreach (var walker in Walker.All)
            {
                walker.GetComponentsInChildren(true, _parts);
                // Somebody on a bench is lit there, even while the network still has them on the way.
                var at = walker.TryGetComponent<Body>(out var body) && body.Seat is { } seat ? seat : walker.transform.position;
                foreach (var part in _parts) Put(part, at);
            }
        }

        private void Put(Renderer part, Vector3 at)
        {
            var layers = LightZones.At(at.x, at.y, at.z, ClosedDoors, true);
            if (part.renderingLayerMask != layers) part.renderingLayerMask = layers;
        }
    }
}
