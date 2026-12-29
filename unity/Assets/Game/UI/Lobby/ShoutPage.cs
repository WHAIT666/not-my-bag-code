using System;
using System.Collections;
using System.Linq;
using NotMyBag.Client;
using NotMyBag.Text;
using NotMyBag.Voice;
using UnityEngine;
using UnityEngine.UIElements;

namespace NotMyBag.UI
{
    /// <summary>
    /// Finds the loudness from which the game takes a voice for a shout: two seconds of its own noise, three loud phrases and three shouts, in 26 seconds, once for each microphone.
    /// The sound is only measured, and the others do not hear it. MicTest is the long proof of the same thing.
    /// </summary>
    public sealed class ShoutPage : Page
    {
        private const float QuietSeconds = 1.8f, ReadySeconds = 1.2f, SpeakSeconds = 2.5f, UnheardSeconds = 2.2f, HeardAboveQuietDb = 8f, NoiseSeconds = 2f, NoiseVolume = 0.25f;
        private const int Each = 3;

        private readonly Front _front;
        private readonly Words _what, _phrase, _count;
        private readonly Box _light;
        private readonly Press _go;
        private readonly Meter _meter = new Meter(1032f, 60f);
        private ShoutDetector _detector;
        private Coroutine _running;
        private float _heard;
        // From the options nobody else has the microphone open.
        private readonly bool _opens;

        /// <param name="front">Null for a picture.</param>
        /// <param name="step">Only for a picture: 0 before, 1 loud speech, 2 a shout, 3 when it did not work.</param>
        public ShoutPage(Front front, int step = 0)
        {
            _front = front;
            Title(Say.Of("sala.shout_title"));
            _what = new Words("", Letter.L);
            _phrase = new Words("", Letter.XL);
            _count = new Words("");
            _light = new Box(Look.Dusk).At(420f, 228f, 1080f, 348f).Column(_what, _phrase, _count);
            Add(_light);
            var level = new Box(Look.Dusk).At(420f, 588f, 1080f, 84f);
            level.Add(_meter);
            Add(level);
            _go = Button(Say.Of("sala.shout_go"), 420f, 696f, 534f, 96f, Begin, Look.Green);
            Button(Say.Of("menu.back_one"), 966f, 696f, 534f, 96f, () => _front.Back());
            Add(Help.Box(true));
            if (step == 1) Ask(false, 2);
            else if (step == 2) Ask(true, 1);
            else Explain(step == 3 ? "" : null);
            _opens = front != null && !Application.isBatchMode && LocalVoice.Current.Active == null;
            if (_opens) LocalVoice.Current.Open();
        }

        private void Explain(string problem = null)
        {
            _light.Colour = Look.Dusk;
            _light.MarkDirtyRepaint();
            _what.text = Say.Of(problem == null ? "sala.shout_how" : "sala.shout_failed");
            _phrase.text = "";
            _count.text = problem == null ? Say.Of("sala.shout_explain") : problem != "" ? problem : Say.Of("sala.shout_same");
            Shown(_phrase, false);
            Shown(_count, true);
            Shown(_go, true);
        }

        private void Ask(bool shout, int which)
        {
            // The whole box changes, so that nobody has to read to follow.
            _light.Colour = shout ? Look.Bordeaux : Look.Green;
            _light.MarkDirtyRepaint();
            _what.text = Say.Of(shout ? "sala.shout_now" : "sala.speak_now");
            _phrase.text = shout ? Say.Of(which == 0 ? "sala.shout_1" : which == 1 ? "sala.shout_2" : "sala.shout_3") : Say.Of(which == 0 ? "sala.phrase_1" : which == 1 ? "sala.phrase_2" : "sala.phrase_3");
            _count.text = Say.Of("sala.shout_count", ("number", which + 1 + (shout ? Each : 0)), ("all", 2 * Each));
            Shown(_phrase, true);
            Shown(_count, true);
            Shown(_go, false);
        }

        private void Begin()
        {
            LocalVoice.Current.FrameReady += Hear;
            _front.Rooms.Silent = true;
            _running = _front.StartCoroutine(Measure());
        }

        private void End()
        {
            if (_running == null) return;
            _front.StopCoroutine(_running);
            _running = null;
            LocalVoice.Current.FrameReady -= Hear;
            _front.Rooms.Silent = false;
        }

        public override void Closed()
        {
            End();
            if (_opens && !_front.Rooms.Room.IsIn) LocalVoice.Current.Close();
        }

        public override void Refresh() => _meter.Value = LocalVoice.Current == null || _front == null ? 0f : Meter.OfDb(LocalVoice.Current.Level);

        private void Hear(int number, float[] frame)
        {
            _detector ??= new ShoutDetector(Mathf.RoundToInt(frame.Length / ShoutDetector.FrameSeconds));
            _detector.Process(frame);
            _heard = Mathf.Max(_heard, _detector.Score);
        }

        private static AudioSource PlayNoise()
        {
            var random = new System.Random(1);
            var samples = new float[(int)(AudioSettings.outputSampleRate * NoiseSeconds)];
            for (var i = 0; i < samples.Length; i++) samples[i] = (float)(random.NextDouble() * 2.0 - 1.0) * NoiseVolume;
            var clip = AudioClip.Create("Noise", samples.Length, 1, AudioSettings.outputSampleRate, false);
            clip.SetData(samples, 0);
            var source = new GameObject("Noise").AddComponent<AudioSource>();
            (source.clip, source.spatialBlend, source.volume) = (clip, 0f, Audio.Volumes.Of(Audio.Group.Bell, Settings.Now));
            source.Play();
            return source;
        }

        private IEnumerator Measure()
        {
            var device = LocalVoice.Current.Active;
            (_what.text, _phrase.text, _count.text) = (Say.Of("sala.shout_quiet"), "", "");
            Shown(_go, false);
            _heard = FrameLevels.Silence;
            yield return new WaitForSecondsRealtime(QuietSeconds);
            var quiet = _heard;
            // A noise that the game knows, to learn if its own sound comes back out of the loudspeakers.
            _what.text = Say.Of("sala.shout_noise");
            var output = FrameLevels.Silence;
            _heard = FrameLevels.Silence;
            var noise = PlayNoise();
            for (var end = Time.unscaledTime + NoiseSeconds; Time.unscaledTime < end; output = Mathf.Max(output, LocalVoice.Current.Output())) yield return null;
            UnityEngine.Object.Destroy(noise.gameObject);
            var echo = Echo.Coupling(quiet, _heard, output);
            var levels = new float[2 * Each];
            var unheard = false;
            for (var i = 0; i < levels.Length; i++)
            {
                Ask(i >= Each, i % Each);
                var phrase = _phrase.text;
                (_what.text, _light.Colour) = (Say.Of(unheard ? "sala.shout_unheard" : i >= Each ? "sala.shout_ready" : "sala.speak_ready"), Look.Dusk);
                _light.MarkDirtyRepaint();
                yield return new WaitForSecondsRealtime(unheard ? UnheardSeconds : ReadySeconds);
                Ask(i >= Each, i % Each);
                _detector?.Reset();
                _heard = FrameLevels.Silence;
                yield return new WaitForSecondsRealtime(SpeakSeconds);
                levels[i] = _heard;
                // Another microphone, or none, in the middle: the numbers would not belong together.
                if (LocalVoice.Current.Active != device || device == null)
                {
                    End();
                    Explain(Say.Of("sala.shout_unplugged"));
                    yield break;
                }
                unheard = _heard < quiet + HeardAboveQuietDb;
                if (unheard) i--;
            }
            End();
            if (Calibration.TryFindThreshold(levels.Take(Each).ToArray(), levels.Skip(Each).ToArray(), out var threshold, out _))
            {
                Settings.Change(s =>
                {
                    s.ShoutThresholds[device] = threshold;
                    if (echo.HasValue) s.Echoes[device] = echo.Value; else s.Echoes.Remove(device);
                });
                // With headphones there is nothing more to say.
                if (echo == null) _front.Back();
                else
                {
                    Explain(Say.Of("sala.shout_speakers"));
                    _what.text = Say.Of("sala.shout_done");
                }
            }
            else Explain("");
        }
    }
}
