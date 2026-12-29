using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Scripting;

namespace NotMyBag.Client
{
    /// <summary>
    /// The night outside the windows: where the train is along the line, the weather, and the tunnel, which hides it all and turns off the
    /// lamps. Nothing here may change what is inside, so the weather only sets numbers that Outside.shader reads.
    /// </summary>
    [StartsWithGame, Preserve]
    public sealed class Outside : MonoBehaviour
    {
        public const float MetresPerSecond = 16f;
        // From the brake until it stands. The station has to come from beyond what the first window can see.
        public const float StopMetres = 75f, Speeding = 2f;
        private const float SnowSeconds = 50f, NoiseRepeats = 4096f;
        // In a tunnel. docs/DESENHO.md, section 9: the same at every quality.
        private const float ClearMetres = 2f, BlackMetres = 7f, TunnelSeconds = 0.3f;

        // The light with no lamp and no moon is almost nothing, or no room would ever be dark.
        private static readonly Color Night = new Color32(0x0E, 0x16, 0x26, 255), Inside = new Color(0.1f, 0.11f, 0.15f), InTunnel = new Color(0.11f, 0.11f, 0.13f);
        // Low over the fields, on the side of the rooms and a little ahead, so that whatever passes is a shape in front of it.
        private static readonly Vector3 Moon = new Vector3(0.40f, 0.185f, 1f).normalized;

        /// <summary>Colours as the graphics card counts them, the moon and the clouds from 0 to 1, and the part of the view that is lost in each metre.</summary>
        private readonly struct Sky
        {
            public Sky(Color zenith, Color horizon, float moon, float clouds, float haze) { Zenith = zenith; Horizon = horizon; MoonPart = moon; Clouds = clouds; Haze = haze; }
            public readonly Color Zenith, Horizon;
            public readonly float MoonPart, Clouds, Haze;
        }

        private static readonly Dictionary<Weather, Sky> Skies = new Dictionary<Weather, Sky>
        {
            [Weather.Clear] = new Sky(new Color(0.0040f, 0.0085f, 0.023f), new Color(0.022f, 0.041f, 0.078f), 1f, 0.30f, 0.0016f),
            [Weather.Rain] = new Sky(new Color(0.0060f, 0.0088f, 0.0145f), new Color(0.0205f, 0.0295f, 0.0420f), 0.22f, 0.92f, 0.0060f),
            [Weather.Fog] = new Sky(new Color(0.0170f, 0.0220f, 0.0290f), new Color(0.0400f, 0.0495f, 0.0610f), 0.4f, 1f, 0.028f),
            [Weather.Snow] = new Sky(new Color(0.0070f, 0.0100f, 0.0172f), new Color(0.0165f, 0.0225f, 0.0330f), 0.40f, 0.85f, 0.0080f),
            [Weather.Storm] = new Sky(new Color(0.0044f, 0.0058f, 0.0118f), new Color(0.0175f, 0.0225f, 0.0360f), 0.1f, 1f, 0.0050f)
        };

        private Scenery _scenery;
        private Landscape _land = new Landscape(0, 0);
        private GameObject _black;
        private Train _train;
        private Camera _eye;
        private Material _sheet;
        private bool _dark, _still, _stale = true, _posed;
        // How much of the tunnel the lamps and the picture show, from 0 to 1.
        private float _depth;
        private int _night, _station, _name;
        private Weather _weather;
        // Along the line, in metres. The station may be nowhere.
        private double _at, _origin = double.NaN;
        private float? _stop;
        private float _speed = MetresPerSecond, _left, _slowing, _since, _flash;

        /// <summary>In a tunnel people see little more than outlines.</summary>
        public bool Dark { get => _dark; set => _dark = value; }

        /// <summary>The train brakes, and the next station comes. Or it leaves.</summary>
        public bool Still
        {
            set
            {
                if (_still == value) return;
                _still = value;
                if (!value) return;
                // Nobody may learn before the brake that it is near, so the station is put there only now.
                (_left, _slowing, _name) = (StopMetres, Mathf.Max(_speed, 4f) * Mathf.Max(_speed, 4f) / (2f * StopMetres), Landscape.NameOf(_night, _station));
                (_stop, _stale) = ((float)_at + StopMetres + TrainPlan.Length / 2f, true);
            }
        }

        /// <summary>The weather that everybody sees, for the sounds.</summary>
        public Weather Weather => _weather;
        /// <summary>From 0 to 1. The thunder comes after it.</summary>
        public float Flash => _flash;
        /// <summary>For the checks.</summary>
        public Scenery Scenery => _scenery;
        public bool Hidden { get; set; }

        /// <summary>Another station of the match, with its own land and its own weather. Call it as often as you like, after Still.</summary>
        /// <param name="night">The number that the host drew. 0 before a match.</param>
        public void Go(int night, int station)
        {
            if (night == _night && station == _station) return;
            (_night, _station, _land, _weather) = (night, station, new Landscape(night, station), WeatherDraw.For(night, station));
            (_at, _since, _left, _stale) = (0.0, 0f, 0f, true);
            // It leaves from the station where the one before ended.
            _speed = _still ? 0f : MetresPerSecond;
            (_stop, _name) = (_still ? TrainPlan.Length / 2f : (float?)null, Landscape.NameOf(night, station - 1));
        }

        /// <summary>For pictures: everything stays as it is told here, and lightning has this strength.</summary>
        public void Pose(Weather weather, float at, float speed, float flash = 0f, bool isStation = false, float seconds = 40f)
        {
            _posed = true;
            (_weather, _at, _speed, _flash, _since) = (weather, at, speed, flash, seconds);
            (_stop, _stale) = (isStation ? at + TrainPlan.Length / 2f : (float?)null, true);
        }

        private void Start()
        {
            _train = FindAnyObjectByType<Train>();
            _eye = Camera.main;
            // The scene has a moon that was a light. What is outside draws its own, and inside nobody ever felt it.
            foreach (var light in FindObjectsByType<Light>()) if (light.type == LightType.Directional) light.enabled = false;
            (RenderSettings.defaultReflectionMode, RenderSettings.customReflectionTexture) = (UnityEngine.Rendering.DefaultReflectionMode.Custom, Mirrored());
            _black = NewBlack();
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            _eye.clearFlags = CameraClearFlags.SolidColor;
            // The checks run without a graphics card.
            if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null) _scenery = new Scenery();
            Settings.Changed += Again;
            Paint();
        }

        private void OnDestroy()
        {
            Settings.Changed -= Again;
            _scenery?.Dispose();
        }

        private void Again() => _stale = true;

        private void Paint()
        {
            RenderSettings.reflectionIntensity = 1f - _depth;
            RenderSettings.ambientLight = Color.Lerp(Inside, InTunnel, _depth);
            _eye.backgroundColor = Color.Lerp(Night, Color.black, _depth);
            _train.LampPower = 1f - _depth;
            // What nobody lights and nobody covers, such as the draught of a window, must not shine in a tunnel.
            Shader.SetGlobalFloat("_RoomDark", _depth);
        }

        // Something shiny, such as brass, needs something to mirror, and the sky of Unity is by day. A warm ceiling, dark walls and a darker floor.
        private static Cubemap Mirrored()
        {
            const int size = 16;
            var room = new Cubemap(size, TextureFormat.RGBAHalf, true);
            Color top = new Color(0.9f, 0.6f, 0.34f), side = new Color(0.16f, 0.11f, 0.08f), bottom = new Color(0.04f, 0.03f, 0.025f);
            for (var face = CubemapFace.PositiveX; face <= CubemapFace.NegativeZ; face++)
                for (var x = 0; x < size; x++)
                    for (var y = 0; y < size; y++)
                        // The first row of a side is its top.
                        room.SetPixel(face, x, y, face == CubemapFace.PositiveY ? top : face == CubemapFace.NegativeY ? bottom : Color.Lerp(Color.Lerp(top, side, y / 5f), bottom, y / (size - 1f) - 0.4f));
            room.Apply(true);
            return room;
        }

        // Drawn last, over everything, whatever its material.
        private GameObject NewBlack()
        {
            var black = GameObject.CreatePrimitive(PrimitiveType.Quad);
            black.name = "Tunnel";
            Destroy(black.GetComponent<Collider>());
            // In front of the camera only so that it is never left out.
            black.transform.SetParent(Camera.main.transform, false);
            black.transform.localPosition = Vector3.forward;
            var sheet = black.GetComponent<Renderer>();
            sheet.sharedMaterial = _sheet = new Material(Resources.Load<Shader>("TunnelDark"));
            sheet.sharedMaterial.SetVector("_TunnelMetres", new Vector4(ClearMetres, BlackMetres));
            (sheet.shadowCastingMode, sheet.renderingLayerMask) = (UnityEngine.Rendering.ShadowCastingMode.Off, LightZones.Outside);
            return black;
        }

        // After the camera has moved.
        private void LateUpdate()
        {
            if (!_posed) Move(Time.deltaTime);
            if (_depth != (_dark ? 1f : 0f))
            {
                _depth = Mathf.MoveTowards(_depth, _dark ? 1f : 0f, Time.deltaTime / TunnelSeconds);
                Paint();
            }
            _sheet.SetVector("_TunnelParts", new Vector4(_depth, Effects.Seen));
            var covers = _depth > 0f || Effects.Seen < 1f;
            if (_black.activeSelf != covers) _black.SetActive(covers);
            if (_scenery == null) return;
            var isPoor = Settings.Now.Quality == PictureQuality.Low;
            // The lists hold the land around a round number of metres, and the shader moves them until the next one.
            var origin = System.Math.Floor(_at / Landscape.Stretch) * Landscape.Stretch;
            if (_stop is { } gone && gone < _at - 200.0) (_stop, _stale) = (null, true);
            if (_stale || origin != _origin) _scenery.Gather(_land, (float)origin, _stop, _name, isPoor);
            (_stale, _origin) = (false, origin);
            Tell();
            if (!Hidden) _scenery.Draw(_eye, (float)(_at - origin), _dark, _weather, isPoor);
        }

        private void Move(float seconds)
        {
            _since += seconds;
            if (_still)
            {
                _speed = _left > 0.005f ? Mathf.Sqrt(2f * _slowing * _left) : 0f;
                var step = Mathf.Min(_left, _speed * seconds);
                _left -= step;
                _at += step;
            }
            else
            {
                _speed = Mathf.Min(MetresPerSecond, _speed + Speeding * seconds);
                _at += _speed * seconds;
            }
            _flash = _weather == Weather.Storm ? WeatherDraw.Flash(_night, _since, Settings.Now.FewerFlashes) : 0f;
        }

        private void Tell()
        {
            var sky = Skies[_weather];
            var isWet = _weather == Weather.Rain || _weather == Weather.Storm;
            var strike = WeatherDraw.Strike(_since);
            Shader.SetGlobalVector("_OutsideZenith", new Vector4(sky.Zenith.r, sky.Zenith.g, sky.Zenith.b, _weather == Weather.Clear ? 1f : 0f));
            Shader.SetGlobalVector("_OutsideHorizon", new Vector4(sky.Horizon.r, sky.Horizon.g, sky.Horizon.b, sky.Clouds));
            Shader.SetGlobalVector("_OutsideMoon", new Vector4(Moon.x, Moon.y, Moon.z, sky.MoonPart));
            Shader.SetGlobalVector("_OutsideAir", new Vector4(sky.Haze, _weather == Weather.Snow ? Mathf.Clamp01(0.45f + _since / SnowSeconds) : 0f, isWet ? 1f : 0f, _weather == Weather.Fog ? 1f : 0.35f));
            Shader.SetGlobalVector("_OutsideMove", new Vector4((float)(_at % NoiseRepeats), _speed, _since, Settings.Now.Quality == PictureQuality.Low ? 0f : 1f));
            // The strike falls on either side, never straight along the line. Whoever wants fewer flashes sees none, only a glow.
            Shader.SetGlobalVector("_OutsideFlash", new Vector4(_flash, (WeatherDraw.Draw(_night, 72, strike) - 0.5f) * 1.7f, strike % 97, Settings.Now.FewerFlashes ? 0f : 1f));
            var slot = Mathf.FloorToInt((float)(_at + TrainPlan.Length / 2f) / Landscape.Slot);
            var river = slot >= 0 && _land.IsRiver(slot) ? (float)(_land.MiddleOf(slot) - _at) : 100000f;
            Shader.SetGlobalVector("_OutsidePlaces", new Vector4(river, _stop is { } stop ? (float)(stop - _at) : 100000f, 0f, 0f));
        }
    }
}
