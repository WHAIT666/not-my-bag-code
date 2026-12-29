using System;
using System.Linq;
using NotMyBag.Match;
using NotMyBag.Text;
using UnityEngine;
using UnityEngine.UIElements;

namespace NotMyBag.UI
{
    public sealed class EndState
    {
        public PlayerView View = new PlayerView();
        public Func<int, string> NameOf;
        public int Me;
        public bool IsHost, IsAlone;
        /// <summary>The name of whoever can start again.</summary>
        public string Host = "";
    }

    /// <summary>The end of a match: who won, three prizes, and one press to play again.</summary>
    public sealed class EndPage : Page
    {
        /// <param name="again">Only the host can.</param>
        public EndPage(EndState s, Action again = null, Action back = null)
        {
            var view = s.View;
            bool IsAway(int seat) => (view.Away >> seat & 1) != 0;
            // Only whoever stayed can win: those who left come last, with what they had.
            var seats = Enumerable.Range(0, view.Totals.Count).Where(p => view.Totals[p] != PlayerView.NotShown).OrderBy(IsAway).ThenByDescending(p => view.Totals[p]).ToList();
            var stayed = seats.Where(p => !IsAway(p)).ToList();
            var winners = stayed.Where(p => view.Totals[p] == view.Totals[stayed[0]]).ToList();

            // First, to be the one that is chosen.
            var play = new Press(Look.Green, again);
            play.Column(new Words(Say.Of("fim.again"), Letter.M));
            if (!s.IsHost) play.Column(new Words(Say.Of("fim.wait", ("person", Short(s.Host)))));
            play.SetEnabled(s.IsHost);
            Add(play.At(60f, 888f, 960f, 144f, true));
            Button(Say.Of(s.IsAlone ? "fim.back_menu" : s.IsHost ? "fim.back" : "sala.leave"), 1044f, 888f, 816f, 144f, back, null, true);

            string Who(int seat) => Short(s.NameOf(seat));
            string Tied() => winners.Count > 3 ? Say.Of("fim.tie_many", ("people", winners.Count)) : winners.Select(Who).Aggregate((a, b) => Say.Of("geral.and", ("first", a), ("second", b)));
            Add(new Box(Look.Bordeaux) { Rim = Look.Cream }.At(60f, 48f, 1800f, 96f).Column(new Words(winners.Count == 0 ? "" : winners.Count == 1 ? winners[0] == s.Me ? Say.Of("fim.victory_mine") : Say.Of("fim.victory", ("person", Who(winners[0])))
                : winners.Count > 3 ? Tied() : Say.Of("fim.tie", ("people", Tied())), Letter.L)));

            for (var i = 0; i < seats.Count; i++)
            {
                var seat = seats[i];
                // People with the same coins share the place.
                var place = IsAway(seat) ? "–" : (stayed.Count(p => view.Totals[p] > view.Totals[seat]) + 1).ToString();
                var line = new Box(seat == s.Me ? Look.Green : Look.Dusk).At(60f, 156f + i * 104f, 960f, 98f).With(new Words(place, Letter.L)).With(new Mark(seat, 72f)).Column(new Words(s.NameOf(seat), Letter.M, true));
                if (IsAway(seat))
                {
                    var left = new Words(Say.Of("fim.left"));
                    left.style.marginRight = 30f;
                    line.Add(left);
                }
                line.Add(new Words(JourneyPage.Signed(view.Totals[seat]).TrimStart('+'), Letter.XL));
                Add(line);
            }
            var parts = CoinParts.Of(view.MyCoins);
            if (parts != "") Note(60f, 789f, 1800f, 84f, Say.Of("fim.last_station", ("parts", parts)));
            Prize(0, Say.Of("fim.most_coins"), winners.Count == 1 ? winners[0] : PlayerView.None, s, winners.Count > 1 ? Tied() : null);
            Prize(1, Say.Of("fim.best_lie"), view.BestLiar, s);
            Prize(2, Say.Of("fim.victim"), view.Victim, s);
        }

        private void Prize(int row, string what, int seat, EndState s, string names = null)
        {
            var box = new Box(Look.Dusk).At(1044f, 156f + row * 208f, 816f, 202f);
            if (seat >= 0) box.With(new Mark(seat, 120f), 30f);
            box.Column(new Words(what), new Words(names ?? (seat < 0 ? Say.Of("fim.nobody") : s.NameOf(seat)), Letter.M, true));
            Add(box);
        }

        // Nothing is behind this page. Leaving is a button, and not a key that somebody presses by habit.
        public override bool Back() => true;
    }
}
