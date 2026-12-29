using MetaVoiceChat.Input;

namespace NotMyBag.Voice
{
    /// <summary>Hands the frames of LocalVoice to the voice chat of the local player.</summary>
    public sealed class VoiceInput : VcAudioInput
    {
        private const float SlowMs = 20f;

        private LocalVoice _voice;

        /// <summary>Longest time that sending one frame has blocked the game, in milliseconds.</summary>
        public float SlowestFrameMs { get; private set; }
        public int FramesSent { get; private set; }
        /// <summary>Frames that blocked the game for more than 20 ms, one frame of voice.</summary>
        public int SlowFrames { get; private set; }

        public override void StartLocalPlayer()
        {
            _voice = LocalVoice.Current;
            _voice.FrameReady += Send;
        }

        private void Send(int index, float[] samples)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            // An empty frame tells the others that this player is silent.
            SendAndFilterFrame(index, _voice.Muted ? null : samples);
            var ms = (float)clock.Elapsed.TotalMilliseconds;
            SlowestFrameMs = UnityEngine.Mathf.Max(SlowestFrameMs, ms);
            FramesSent++;
            if (ms > SlowMs) SlowFrames++;
        }

        private void OnDestroy()
        {
            if (_voice != null) _voice.FrameReady -= Send;
        }
    }
}
