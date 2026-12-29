using System;
using System.Collections;
using System.Linq;
using NotMyBag.Audio;
using NotMyBag.Client;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.Rendering;
using UnityEngine.Video;

namespace NotMyBag.UI
{
    /// <summary>The film of the studio, once, before the menu. Any key ends it, and the menu never waits for a film that does not start.</summary>
    public sealed class Opening : MonoBehaviour
    {
        private const float StartsWithin = 3f, LogoFrom = 5f, KeysAfter = 0.3f;

        private VideoPlayer _film;
        private Action _then;
        private float _since;

        public static bool IsWanted => SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null
            && !Environment.GetCommandLineArgs().Any(a => a == "-tour" || a == "-localHost" || a == "-localJoin");

        /// <param name="then">Always called, exactly once.</param>
        public static void Play(Action then)
        {
            var clip = Resources.Load<VideoClip>("Intro/outage");
            if (clip == null) { then(); return; }
            var opening = new GameObject("Opening").AddComponent<Opening>();
            opening._then = then;
            opening._since = Time.unscaledTime;
            var film = opening._film = opening.gameObject.AddComponent<VideoPlayer>();
            film.playOnAwake = false;
            film.clip = clip;
            film.renderMode = VideoRenderMode.APIOnly;
            film.audioOutputMode = VideoAudioOutputMode.Direct;
            film.SetDirectAudioVolume(0, Volumes.Of(Group.Rest, Settings.Now));
            film.SetDirectAudioMute(0, Environment.GetCommandLineArgs().Contains("-mute"));
            film.errorReceived += (_, problem) => { Debug.LogWarning("[opening] " + problem); opening.End(); };
            film.loopPointReached += _ => opening.End();
            // The rings of light flash. Whoever asked for fewer flashes sees only the name.
            if (Settings.Now.FewerFlashes) film.time = LogoFrom;
            film.Play();
        }

        // Over everything, also the menu, so that the train never shows before or after the film.
        private void OnGUI()
        {
            var all = new Rect(0f, 0f, Screen.width, Screen.height);
            GUI.DrawTexture(all, Texture2D.blackTexture, ScaleMode.StretchToFill, false);
            if (_then != null && _film.frame > 0 && _film.texture != null) GUI.DrawTexture(all, _film.texture, ScaleMode.ScaleAndCrop, false);
        }

        private void Update()
        {
            if (_then == null) return;
            var waited = Time.unscaledTime - _since;
            if ((waited > StartsWithin && _film.frame <= 0) || (waited > KeysAfter && AnyKey())) End();
        }

        private static bool AnyKey() => InputSystem.devices.Any(d => d.enabled && d.allControls.Any(c => c is ButtonControl { wasPressedThisFrame: true } && !c.synthetic));

        private void End()
        {
            var then = _then;
            _then = null;
            if (then == null) return;
            _film.Stop();
            StartCoroutine(Leave(then));
        }

        // Not in the same moment, or the key that ends the film would also choose something in the menu.
        private IEnumerator Leave(Action then)
        {
            yield return new WaitForSecondsRealtime(0.1f);
            then();
            // The menu takes a moment to cover the picture.
            yield return new WaitForSecondsRealtime(0.3f);
            Destroy(gameObject);
        }
    }
}
