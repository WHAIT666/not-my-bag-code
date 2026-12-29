#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using NotMyBag.Match;
using NotMyBag.Rules;

namespace NotMyBag.Host
{
    /// <summary>
    /// What follows the brake: the inspector opens bags, each item found is discussed and voted on, and a replay tells
    /// the truth. Host only. Players here are numbered as in the round, not by seat.
    /// </summary>
    public sealed class Hearing
    {
        private readonly RoundSetup _setup;
        private readonly Round _round;
        private readonly RulesConfig _config;
        private readonly int[][] _votes, _guesses;
        private readonly List<int> _convicted = new List<int>();
        private readonly HashSet<int> _gone = new HashSet<int>();
        private int _endMs;

        public Hearing(RoundSetup setup, Round round, RulesConfig config, int brakeMs)
        {
            (_setup, _round, _config) = (setup, round, config);
            Inspection = round.Inspect();
            _votes = Inspection.Trials.Select(_ => Enumerable.Repeat(Court.NoVote, setup.PlayerCount).ToArray()).ToArray();
            _guesses = Inspection.Trials.Select(_ => Enumerable.Repeat(Court.NoVote, setup.PlayerCount).ToArray()).ToArray();
            _endMs = brakeMs + config.InspectionMs;
        }

        public Inspection Inspection { get; }
        public Stage Stage { get; private set; } = Stage.Opening;
        /// <summary>When this stage ends.</summary>
        public int EndMs => _endMs;
        /// <summary>Which of the trials is on, from 0. Only during discussion and voting.</summary>
        public int Trial { get; private set; }
        public int ItemOnTrial => Inspection.Trials[Trial];
        /// <summary>For each trial that has ended: who was convicted, or Court.NoVote.</summary>
        public IReadOnlyList<int> Convicted => _convicted;
        /// <summary>Secret until the replay, like the result.</summary>
        public IReadOnlyList<IReadOnlyList<int>> Votes => _votes;
        /// <summary>What each thought before anybody spoke. Secret like the votes, and it changes nothing.</summary>
        public IReadOnlyList<IReadOnlyList<int>> Guesses => _guesses;
        public StationResult? Result { get; private set; }

        /// <summary>From now on they cannot vote, and they win nothing. What they owe they still pay, or leaving and coming back would wipe a fine. The votes already cast and the verdicts stand.</summary>
        public void Leave(int player) => _gone.Add(player);

        /// <summary>By what they were for, with the tips. Only from the replay on.</summary>
        public int[] CoinsOf(int player, int tips)
        {
            var parts = new int[StationResult.Kinds];
            for (var k = 0; k < parts.Length; k++) parts[k] = Result!.Of(player, (CoinsFor)k);
            parts[(int)CoinsFor.Tips] = tips;
            if (!HasLeft(player)) return parts;
            // They win nothing, and the rest is one debt.
            var owed = Math.Min(0, Result!.Coins[player]);
            Array.Clear(parts, 0, parts.Length);
            parts[(int)CoinsFor.Fines] = owed;
            return parts;
        }

        public bool HasLeft(int player) => _gone.Contains(player) || _round.HasLeft(player);

        public void Advance(int nowMs)
        {
            while (Stage != Stage.Over && nowMs >= _endMs) Next();
        }

        /// <summary>Goes on to the next stage at once.</summary>
        public void Skip(int nowMs)
        {
            Advance(nowMs);
            _endMs = nowMs;
            Advance(nowMs);
        }

        /// <summary>A vote can change until the time is up.</summary>
        public bool Vote(int player, int candidate, int nowMs)
        {
            Advance(nowMs);
            if ((Stage != Stage.Voting && Stage != Stage.Guessing) || candidate == player || candidate < 0 || candidate >= _setup.PlayerCount) return false;
            if (player < 0 || player >= _setup.PlayerCount || HasLeft(player)) return false;
            (Stage == Stage.Voting ? _votes : _guesses)[Trial][player] = candidate;
            return true;
        }

        private void Next()
        {
            switch (Stage)
            {
                case Stage.Opening:
                    if (Inspection.Trials.Count > 0) Discuss(); else Tell();
                    break;
                case Stage.Guessing:
                    Begin(Stage.Discussion, _config.DiscussionMs);
                    break;
                case Stage.Discussion:
                    Begin(Stage.Voting, _config.VotingMs);
                    break;
                case Stage.Voting:
                    _convicted.Add(Court.Judge(_setup, _config, _round, Inspection, _votes).Convicted[Trial]);
                    if (++Trial < Inspection.Trials.Count) Discuss(); else Tell();
                    break;
                default:
                    Stage = Stage.Over;
                    break;
            }
        }

        private void Discuss()
        {
            if (_config.GuessMs > 0) Begin(Stage.Guessing, _config.GuessMs); else Begin(Stage.Discussion, _config.DiscussionMs);
        }

        private void Tell()
        {
            Result = Court.Judge(_setup, _config, _round, Inspection, _votes);
            Begin(Stage.Replay, _config.ReplayMs);
        }

        private void Begin(Stage stage, int ms) => (Stage, _endMs) = (stage, _endMs + ms);
    }
}
