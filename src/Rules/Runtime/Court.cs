using System;
using System.Collections.Generic;

namespace NotMyBag.Rules
{
    /// <summary>Counts votes and coins. Results stay on the host until the replay, because coins reveal the owners.</summary>
    public static class Court
    {
        public const int NoVote = -1;

        /// <param name="votes">Per trial, in the inspection's order: one entry per player, or NoVote.</param>
        public static StationResult Judge(RoundSetup setup, RulesConfig config, Round round, Inspection inspection,
            IReadOnlyList<IReadOnlyList<int>> votes)
        {
            if (votes.Count != inspection.Trials.Count) throw new ArgumentException("One ballot per trial.", nameof(votes));
            var n = setup.PlayerCount;
            var parts = new int[n, StationResult.Kinds];
            void Pay(int player, CoinsFor what, int amount) => parts[player, (int)what] += amount;
            var convicted = new int[inspection.Trials.Count];

            for (var item = 0; item < n; item++)
                if (!Contains(inspection.Trials, item) && !Contains(inspection.Untried, item))
                {
                    // Players and their bags have the same numbers.
                    if (config.HiddenOwnBag >= 0 && round.BagOf(item) == item) Pay(item, CoinsFor.HiddenAtHome, config.HiddenOwnBag);
                    else Pay(item, CoinsFor.Hidden, setup.Items[item].Size == ItemSize.Large ? config.HiddenLarge : config.HiddenSmall);
                }

            for (var t = 0; t < convicted.Length; t++)
            {
                var owner = inspection.Trials[t];
                var counted = new int[n];
                for (var p = 0; p < n; p++)
                {
                    var vote = votes[t][p];
                    var ignored = p == owner && n >= config.OwnerVoteIgnoredFrom;
                    counted[p] = round.HasLeft(p) || ignored || vote == p || vote < 0 || vote >= n ? NoVote : vote;
                }

                var guilty = Verdict(counted, config);
                convicted[t] = guilty;
                for (var p = 0; p < n; p++)
                {
                    if (counted[p] == owner) Pay(p, CoinsFor.Votes, config.CorrectVote);
                    else if (counted[p] == guilty && guilty != NoVote && p != owner) Pay(p, CoinsFor.Votes, -config.WrongConvictionVote);
                }

                if (guilty == owner)
                    Pay(owner, CoinsFor.Fines, setup.Items[owner].Size == ItemSize.Large ? -config.FineLarge : -config.FineSmall);
                else if (guilty != NoVote)
                {
                    Pay(guilty, CoinsFor.Fines, -config.InnocentFine);
                    Pay(owner, CoinsFor.Framed, config.Framed);
                }
            }

            for (var p = 0; p < n; p++)
            {
                var times = round.HasLeft(p) ? 0 : setup.IsLastStation ? config.LastStationMultiplier : 1;
                for (var k = 0; k < StationResult.Kinds; k++) parts[p, k] *= times;
            }
            return new StationResult(convicted, parts);
        }

        private static int Verdict(int[] counted, RulesConfig config)
        {
            var tally = new int[counted.Length];
            var valid = 0;
            foreach (var vote in counted)
            {
                if (vote == NoVote) continue;
                tally[vote]++;
                valid++;
            }
            if (valid < config.MinValidVotes) return NoVote;
            var best = NoVote;
            var tied = false;
            for (var p = 0; p < tally.Length; p++)
            {
                if (tally[p] == 0) continue;
                if (best == NoVote || tally[p] > tally[best]) { best = p; tied = false; }
                else if (tally[p] == tally[best]) tied = true;
            }
            return tied ? NoVote : best;
        }

        private static bool Contains(IReadOnlyList<int> list, int value)
        {
            foreach (var x in list) if (x == value) return true;
            return false;
        }
    }

    /// <summary>What a coin was won or lost for.</summary>
    public enum CoinsFor : byte { Hidden, HiddenAtHome, Votes, Framed, Fines, Tips }

    public sealed class StationResult
    {
        public const int Kinds = 6;
        private readonly int[,] _parts;

        public StationResult(IReadOnlyList<int> convicted, int[,] parts)
        {
            (Convicted, _parts) = (convicted, parts);
            var coins = new int[parts.GetLength(0)];
            for (var p = 0; p < coins.Length; p++)
                for (var k = 0; k < Kinds; k++) coins[p] += parts[p, k];
            Coins = coins;
        }

        public int Of(int player, CoinsFor what) => _parts[player, (int)what];

        /// <summary>Per trial: the convicted player, or Court.NoVote when nobody pays.</summary>
        public IReadOnlyList<int> Convicted { get; }
        public IReadOnlyList<int> Coins { get; }
    }
}
