using UnityEngine;

namespace NotMyBag.Voice
{
    /// <summary>Measures what the game sends to the loudspeakers, with the same ruler as the microphone. It goes on the object that has the AudioListener.</summary>
    public sealed class OutputMeter : MonoBehaviour
    {
        private readonly LoudestLately _lately = new LoudestLately();
        private ShoutDetector _detector;
        private float[] _frame;
        private int _filled;
        private volatile float _loudest = FrameLevels.Silence;

        /// <summary>The loudest Score of the last half second.</summary>
        public float Loudest => _loudest;

        private void Awake()
        {
            _frame = new float[Mathf.RoundToInt(AudioSettings.outputSampleRate * ShoutDetector.FrameSeconds)];
            _detector = new ShoutDetector(AudioSettings.outputSampleRate);
        }

        // On the thread of the sound. It only listens, and changes nothing.
        private void OnAudioFilterRead(float[] data, int channels)
        {
            if (_detector == null) return;
            for (var i = 0; i + channels <= data.Length; i += channels)
            {
                var sum = 0f;
                for (var c = 0; c < channels; c++) sum += data[i + c];
                _frame[_filled++] = sum / channels;
                if (_filled < _frame.Length) continue;
                _filled = 0;
                _detector.Process(_frame);
                _loudest = _lately.Add(_detector.Score);
            }
        }
    }
}
