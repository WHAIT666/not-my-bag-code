using System.Collections.Generic;
using NotMyBag.Rules;

namespace NotMyBag.Bootstrap
{
    /// <summary>One fixed round, worked out by hand, that proves the rules behave the same inside a built game.</summary>
    public static class RulesCheck
    {
        /// <returns>Null when everything matches, otherwise what went wrong.</returns>
        public static string Run()
        {
            var items = new List<ItemSetup>
            {
                new ItemSetup("chicken", ItemSize.Large, ItemTrait.Alive, 0.1),
                new ItemSetup("inkwell", ItemSize.Small, ItemTrait.Dirty, 0.2),
                new ItemSetup("bottle", ItemSize.Small, ItemTrait.Normal, 0.3),
                new ItemSetup("cheese", ItemSize.Small, ItemTrait.Smelly, 0.4)
            };
            var setup = new RoundSetup(new[] { 0, 1, 2, 3 }, items, 30000, 55000, 75000, false, true, 0.0, new[] { 0.0, 0.0, 0.0 });
            var config = new RulesConfig();
            var round = new Round(setup, config);

            // Player 0 moves the chicken from bag 0 to bag 3.
            var played = round.Open(0, 0, 1000) && round.Take(0, 0, 3000) && round.Open(0, 3, 4000) && round.Put(0, 6000);
            if (!played) return "an allowed action was refused";
            if (round.Open(1, 0, 46000)) return "the sealed bag was opened";

            // Zero draws always pick the first bag left: 0, which is now empty, then 1 with the inkwell.
            var inspection = round.Inspect();
            if (string.Join(",", inspection.OpenedBags) != "0,1") return "opened " + string.Join(",", inspection.OpenedBags);
            if (string.Join(",", inspection.Trials) != "1") return "tried " + string.Join(",", inspection.Trials);

            // Players 0 and 2 vote for the owner, player 3 for player 0. The owner's own vote does not count.
            var votes = new IReadOnlyList<int>[] { new[] { 1, 0, 1, 0 } };
            var coins = string.Join(",", Court.Judge(setup, config, round, inspection, votes).Coins);
            // The bottle and the cheese never left home.
            return coins == "5,-2,2,1" ? null : "coins " + coins;
        }
    }
}
