using System;
using System.IO;
using NotMyBag.Audio;
using Unity.Collections;
using UnityEngine;

namespace NotMyBag.Bootstrap
{
    /// <summary>
    /// What a tour sounds like, in film.wav beside the game, with nothing on the loudspeakers. A white flash marks the place where the picture that
    /// tools/clip.ps1 takes from outside meets the sound.
    /// </summary>
    public sealed class FilmSound : MonoBehaviour
    {
        private const float FlashSeconds = 0.25f;

        private BinaryWriter _file;
        private int _rate, _channels;
        private long _samples;
        private float _flashAt = float.NegativeInfinity;

        public bool IsReady => SoundPlayer.Current != null && SoundPlayer.Current.IsReady;

        public void Begin()
        {
            (_rate, _channels) = (AudioSettings.outputSampleRate, AudioSettings.speakerMode == AudioSpeakerMode.Mono ? 1 : 2);
            if (!AudioRenderer.Start()) throw new InvalidOperationException("Unity does not record here");
            _file = new BinaryWriter(File.Create(Path.Combine(Path.GetDirectoryName(Application.dataPath), "film.wav")));
            Header();
        }

        public void Flash()
        {
            _flashAt = Time.unscaledTime;
            Debug.Log($"[film] flash at sample {_samples} of {_rate} a second");
        }

        private void OnGUI()
        {
            if (Time.unscaledTime - _flashAt < FlashSeconds) GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
        }

        // After SoundPlayer has placed every source for this picture. The sound of a picture is as long as the picture was, or the two would drift apart.
        private void LateUpdate()
        {
            if (_file == null) return;
            Time.captureDeltaTime = Mathf.Clamp(Time.unscaledDeltaTime, 0.001f, 0.1f);
            var count = AudioRenderer.GetSampleCountForCaptureFrame();
            using var samples = new NativeArray<float>(count * _channels, Allocator.Temp);
            if (!AudioRenderer.Render(samples)) return;
            _samples += count;
            foreach (var sample in samples) _file.Write(sample);
        }

        private void OnDestroy()
        {
            if (_file == null) return;
            AudioRenderer.Stop();
            Time.captureDeltaTime = 0f;
            _file.Seek(0, SeekOrigin.Begin);
            Header();
            _file.Dispose();
            _file = null;
        }

        // Rewritten at the end, when the length is known.
        private void Header()
        {
            var bytes = (uint)(_samples * _channels * 4);
            _file.Write("RIFF".ToCharArray());
            _file.Write(36u + bytes);
            _file.Write("WAVEfmt ".ToCharArray());
            _file.Write(16);
            _file.Write((short)3);
            _file.Write((short)_channels);
            _file.Write(_rate);
            _file.Write(_rate * _channels * 4);
            _file.Write((short)(_channels * 4));
            _file.Write((short)32);
            _file.Write("data".ToCharArray());
            _file.Write(bytes);
        }
    }
}
