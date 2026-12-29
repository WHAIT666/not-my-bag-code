#nullable enable
using System;
using System.Collections.Generic;

namespace NotMyBag.MicTest
{
    [Serializable]
    public sealed class Trial
    {
        public int attempt;     // matches the first column of the levels file
        public bool shout;
        public string phrase = "";
        public float score;
        public bool fired;

        public bool Right => shout == fired;
    }

    /// <summary>Which phrase comes next, in random order, and which ones the person asked to repeat. Free of UnityEngine.</summary>
    public sealed class TrialPlan
    {
        private readonly List<Trial> _left = new List<Trial>();
        private readonly Random _random;
        private Trial? _repeat;

        public TrialPlan(string[] shouts, string[] phrases, int perKind, Random random)
        {
            _random = random;
            for (var i = 0; i < perKind; i++)
            {
                Insert(new Trial { shout = true, phrase = shouts[i % shouts.Length] });
                Insert(new Trial { shout = false, phrase = phrases[i % phrases.Length] });
            }
        }

        public List<Trial> Done { get; } = new List<Trial>();
        public List<Trial> Discarded { get; } = new List<Trial>();
        public Trial? Current => _left.Count > 0 ? _left[0] : null;
        /// <summary>The phrase that will come back, or null.</summary>
        public Trial? Repeat => _repeat;

        /// <summary>The person made a mistake: in the phrase being spoken now, or in the one before it.</summary>
        public void AskToRepeat(bool speakingNow)
        {
            var target = speakingNow ? Current : Done.Count > 0 ? Done[Done.Count - 1] : null;
            if (target != null) _repeat = target;
        }

        /// <summary>Finishes the current phrase and puts back the one to repeat, if any.</summary>
        public void Record(int attempt, float score, bool fired)
        {
            var trial = _left[0];
            _left.RemoveAt(0);
            trial.attempt = attempt;
            trial.score = score;
            trial.fired = fired;
            Done.Add(trial);
            PutBackRepeat();
        }

        public void PutBackRepeat()
        {
            if (_repeat == null || !Done.Remove(_repeat)) return;
            Discarded.Add(_repeat);
            Insert(new Trial { shout = _repeat.shout, phrase = _repeat.phrase });
            _repeat = null;
        }

        private void Insert(Trial trial) => _left.Insert(_random.Next(_left.Count + 1), trial);
    }
}
