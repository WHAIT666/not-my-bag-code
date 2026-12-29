using System;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Scripting;

namespace NotMyBag.Client
{
    /// <summary>Settings that change the picture: how good it is, the window, and how much it shakes. The rules look the same on every PC, so stains, clouds and lamps never go away.</summary>
    [StartsWithGame, Preserve]
    public sealed class Effects : MonoBehaviour
    {
        private const float ShakeSeconds = 0.9f, ShakeMetres = 0.06f, WavesPerSecond = 7f;

        // The picture is black for a moment while people change places, and nobody sees them on the way.
        private const float CutSeconds = 0.22f, OpenSeconds = 0.23f;

        private static float _brakedAt = float.NegativeInfinity, _cutAt = float.NegativeInfinity;

        private Lights _lights;
        private bool _fullScreen;
        private int _width, _height;

        /// <summary>The brake throws everybody forward.</summary>
        public static void Brake() => _brakedAt = Time.time;

        /// <summary>Black at once, and then the picture comes back. The words of the screens stay.</summary>
        public static void Cut() => _cutAt = Time.time;

        /// <summary>From 0, black, to 1.</summary>
        public static float Seen => Mathf.Clamp01((Time.time - _cutAt - CutSeconds) / OpenSeconds);

        /// <summary>How far the eyes are from their place now, in metres to the right, up and forward.</summary>
        public static Vector3 Shaking
        {
            get
            {
                var since = Time.time - _brakedAt;
                if (since < 0f || since > ShakeSeconds) return Vector3.zero;
                var size = ShakeMetres * Settings.Now.ScreenShake / 100f * (1f - since / ShakeSeconds);
                var wave = since * WavesPerSecond * 2f * Mathf.PI;
                return new Vector3(Mathf.Sin(wave * 0.7f) * 0.6f, Mathf.Sin(wave), Mathf.Cos(wave * 0.5f)) * size;
            }
        }

        public static int ShadowsFor(PictureQuality quality) => quality == PictureQuality.High ? LightZones.MaxShadows : quality == PictureQuality.Medium ? LightZones.MaxShadows / 2 : 0;
        public static float ScaleFor(PictureQuality quality) => quality == PictureQuality.Low ? 0.75f : 1f;
        /// <summary>For the edges of things. Four cost 0.3 ms at 1080p on the PC of the first tests. SMAA costs half, but it leaves thin lines broken and needs the whole chain of image effects.</summary>
        public static int SamplesFor(PictureQuality quality) => quality == PictureQuality.Low ? 2 : 4;

        private void Start()
        {
            _lights = FindAnyObjectByType<Lights>();
            // Unity remembers the window by itself: Alt+Enter, or a window that a tool opened, would last while the options say something else. The command line may ask for another.
            (_fullScreen, _width, _height) = (Settings.Now.FullScreen, Settings.Now.ScreenWidth, Settings.Now.ScreenHeight);
            Settings.Changed += Use;
            Use();
            if (!Application.isBatchMode && Screen.fullScreen != _fullScreen && !Environment.GetCommandLineArgs().Any(a => a.StartsWith("-screen-") || a == "-popupwindow")) SizeWindow();
        }

        private void OnDestroy() => Settings.Changed -= Use;

        private void Use()
        {
            var now = Settings.Now;
            if (_lights != null) _lights.ShadowLimit = ShadowsFor(now.Quality);
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset pipeline) (pipeline.renderScale, pipeline.msaaSampleCount) = (ScaleFor(now.Quality), SamplesFor(now.Quality));
            if ((_fullScreen, _width, _height) == (now.FullScreen, now.ScreenWidth, now.ScreenHeight)) return;
            (_fullScreen, _width, _height) = (now.FullScreen, now.ScreenWidth, now.ScreenHeight);
            if (!Application.isBatchMode) SizeWindow();
        }

        private void SizeWindow()
        {
            // Screen.currentResolution is that of the game while it fills the screen, and not that of the monitor.
            var (width, height) = (Display.main.systemWidth, Display.main.systemHeight);
            // A window as large as the monitor would hide its own title and the bottom of every page.
            if (!_fullScreen) (width, height) = (width * 3 / 4, height * 3 / 4);
            Screen.SetResolution(_width > 0 ? _width : width, _height > 0 ? _height : height, _fullScreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
        }
    }
}
