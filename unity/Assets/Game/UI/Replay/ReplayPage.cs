using System;
using System.Collections.Generic;
using System.Linq;
using NotMyBag.Client;
using NotMyBag.Match;
using NotMyBag.Rules;
using NotMyBag.Text;
using UnityEngine;
using UnityEngine.UIElements;

namespace NotMyBag.UI
{
    public sealed class ReplayState
    {
        public PlayerView View = new PlayerView();
        public RulesConfig Rules = new RulesConfig();
        public Func<int, string> NameOf;
        public int Me;
        public float InStage;
        public bool CanSkip;
    }

    /// <summary>
    /// The truth: whose each item was, the last hands it went through, and who voted for whom. The items that were on trial pass one by one
    /// and share the time. No coins: they come while boarding the next station.
    /// </summary>
    public sealed class ReplayPage : Page
    {
        private const int Items = 6, Steps = 3;

        private readonly Func<ReplayState> _state;
        private readonly Box[] _items = new Box[Items], _votes = new Box[Items];
        private readonly Step[] _steps = new Step[Steps];
        private readonly Words _which = new Words("", Letter.M), _result = new Words("", Letter.M), _next = new Words("");
        private readonly Box _resultBox;
        private readonly VisualElement _skip;
        private readonly SeatMark _whose = new SeatMark(108f);
        private readonly Words _stamp = new Words("", Letter.L);
        // Where the train stands, as its plates say outside the windows.
        private readonly Words _place = new Words("", Letter.M, true);
        private int _shown = -1;

        public ReplayPage(Func<ReplayState> state)
        {
            _state = state;
            pickingMode = PickingMode.Ignore;
            Add(new Box(Look.Dusk).At(60f, 48f, 720f, 96f).Column(new Words(Say.Of("repeticao.title"), Letter.XL)).With(_place, 0f));
            _skip = new Box(Look.Dusk).At(1548f, 48f, 312f, 96f).With(new KeyCap { Act = Act.Ticket }).Column(new Words(Say.Of("julgamento.skip")));
            _skip.AddToClassList("person");
            Add(_skip);
            for (var i = 0; i < Items; i++)
            {
                // Whose it was, and how it ended, share the second line.
                var line = new VisualElement();
                (line.style.flexDirection, line.style.alignItems) = (FlexDirection.Row, Align.Center);
                var mark = new SeatMark(48f);
                mark.style.marginRight = 12f;
                line.Add(mark);
                var owner = new Words("", Letter.S, true);
                owner.style.flexGrow = 1f;
                line.Add(owner);
                var end = new Words("");
                end.style.marginLeft = 18f;
                line.Add(end);
                _items[i] = new Box(Look.Dusk).At(60f, 156f + i * 144f, 720f, 138f).With(new ItemPicture(PlayerView.None, 108f)).Column(new Words(""), line);
                Add(_items[i]);
            }
            Add(new Box(Look.Dusk).At(804f, 156f, 1056f, 96f).Column(_which));
            for (var i = 0; i < Steps; i++) Add(_steps[i] = (Step)new Step().At(804f, 264f + i * 84f, 1056f, 78f));
            for (var i = 0; i < Items; i++) Add(_votes[i] = new Box(Look.Dusk).At(804f + i % 3 * 354f, 528f + i / 3 * 96f, 348f, 84f));
            foreach (var vote in _votes) vote.AddToClassList("person");
            Add(_resultBox = new Box(Look.Bordeaux).At(804f, 732f, 1056f, 204f, true).With(_whose, 24f).Column(_result, _stamp));
            Add(new Box(Look.Dusk).At(804f, 948f, 1056f, 84f, true).Column(_next));
            Refresh();
        }

        /// <summary>The items that get their own moment: those of the trials, or the first ones when nothing was found.</summary>
        private static List<int> Told(PlayerView view) => view.Verdicts.Count > 0 ? view.Verdicts.Select(v => v.Kind).ToList() : view.Truths.Select(t => t.Kind).Take(1).ToList();

        public override void Refresh()
        {
            var s = _state();
            var view = s.View;
            Shown(_skip, s.CanSkip);
            if (view.Truths.Count == 0) return;
            _place.text = Landscape.StationNames[Landscape.NameOf(view.Night, view.Station)];
            for (var i = 0; i < Items; i++)
            {
                Shown(_items[i], i < view.Truths.Count);
                if (i >= view.Truths.Count) continue;
                var truth = view.Truths[i];
                _items[i].Q<ItemPicture>().Kind = truth.Kind;
                _items[i].Q<SeatMark>().Show(truth.Owner);
                var words = _items[i].Query<Words>().ToList();
                words[0].text = Say.Of(ItemKinds.All[truth.Kind].Title);
                words[1].text = truth.Owner == s.Me ? Say.Of("repeticao.of_mine") : Say.Of("repeticao.of", ("person", s.NameOf(truth.Owner)));
                words[2].text = End(view, truth);
            }
            var told = Told(view);
            var now = Mathf.Clamp((int)(s.InStage * 1000f / s.Rules.ReplayMs * told.Count), 0, told.Count - 1);
            if (now == _shown) return;
            _shown = now;
            Tell(s, told, now);
        }

        private static string End(PlayerView view, PlayerView.Truth truth)
        {
            foreach (var verdict in view.Verdicts.Where(v => v.Kind == truth.Kind))
                return Say.Of(verdict.Convicted < 0 ? "repeticao.not_convicted" : verdict.Convicted == truth.Owner ? "repeticao.caught" : "repeticao.innocent");
            return Say.Of(view.Finds.Any(f => f.Kind == truth.Kind) ? "repeticao.taken" : "repeticao.escaped");
        }

        private void Tell(ReplayState s, List<int> told, int now)
        {
            var view = s.View;
            var kind = told[now];
            var owner = view.Truths.First(t => t.Kind == kind).Owner;
            _which.text = Say.Of(ItemKinds.All[kind].Title);
            // With three to tell there is only time to read the last step of each.
            var way = Way.Of(view, kind);
            var steps = way.Skip(Math.Max(0, way.Count - (told.Count >= 3 ? 1 : Steps))).ToList();
            for (var i = 0; i < Steps; i++)
            {
                Shown(_steps[i], i < steps.Count || (i == 0 && steps.Count == 0));
                if (i < steps.Count) _steps[i].Show(steps[i], view); else if (i == 0) _steps[i].Show(null, view);
            }

            var votes = view.Votes.Where(v => v.Kind == kind).ToList();
            var ownerCounts = view.Bags.Count(b => b.Room >= 0) < s.Rules.OwnerVoteIgnoredFrom;
            for (var i = 0; i < Items; i++)
            {
                Shown(_votes[i], i < votes.Count);
                _votes[i].Clear();
                if (i >= votes.Count) continue;
                _votes[i].With(new Mark(votes[i].Who, 54f), 6f).With(new Arrow(), 6f).With(new Mark(votes[i].For, 54f), 6f);
                // The vote of the owner is there to see, and does not count.
                if (votes[i].Who == owner && !ownerCounts) _votes[i].Add(new Words(Say.Of("repeticao.not_counted")));
            }

            var verdict = view.Verdicts.Where(v => v.Kind == kind).Select(v => (PlayerView.Verdict?)v).FirstOrDefault();
            var innocent = verdict is { } guilty && guilty.Convicted >= 0 && guilty.Convicted != owner;
            _result.text = verdict is { } known ? known.Convicted < 0 ? Say.Of("julgamento.nobody") : known.Convicted == s.Me ? Say.Of("julgamento.convicted_mine") : Say.Of("julgamento.convicted", ("person", Short(s.NameOf(known.Convicted))))
                : Say.Of(view.Finds.Any(f => f.Kind == kind) ? "repeticao.end_taken" : "repeticao.end_escaped");
            // Beside the name of the one it is about, and not of the owner.
            _whose.Show(verdict?.Convicted ?? PlayerView.None);
            _stamp.text = innocent ? Say.Of("repeticao.stamp") : "";
            Shown(_stamp, innocent);
            _resultBox.Rim = innocent ? Look.Cream : (Color?)null;
            _resultBox.MarkDirtyRepaint();
            _next.text = now + 1 < told.Count ? Say.Of("repeticao.next", ("item", Say.Of(ItemKinds.All[told[now + 1]].Title)))
                : view.Station < view.Stations ? Say.Of("repeticao.next_station") : Say.Of("repeticao.next_end");
        }
    }

    /// <summary>From one bag, or pair of hands, to another.</summary>
    public readonly struct WayStep
    {
        public WayStep(int who, int from, int to, int given) => (Who, From, To, Given) = (who, from, to, given);
        public int Who { get; }
        /// <summary>Bags by seat, or None when it was in somebody's hands already, or stayed there.</summary>
        public int From { get; }
        public int To { get; }
        /// <summary>The seat it was handed to, or None.</summary>
        public int Given { get; }
    }

    public static class Way
    {
        /// <summary>The hands that an item went through, in order.</summary>
        public static List<WayStep> Of(PlayerView view, int kind)
        {
            var way = new List<WayStep>();
            PlayerView.Move? taken = null;
            foreach (var move in view.Moves.Where(m => m.Kind == kind))
            {
                if (move.Out)
                {
                    taken = move;
                    continue;
                }
                way.Add(new WayStep(move.Who, taken?.Bag ?? PlayerView.None, move.To >= 0 ? PlayerView.None : move.Bag, move.To));
                taken = null;
            }
            if (taken is { } last) way.Add(new WayStep(last.Who, last.Bag, PlayerView.None, PlayerView.None));
            return way;
        }
    }

    /// <summary>Who moved the item, from which room to which, with the marks of the bags.</summary>
    public sealed class Step : Box
    {
        public Step() : base(Look.Dusk) { }

        /// <param name="step">Null when nobody touched it.</param>
        public void Show(WayStep? step, PlayerView view)
        {
            Clear();
            if (!(step is { } s))
            {
                Add(new Words(Say.Of("repeticao.untouched")));
                return;
            }
            With(new Mark(s.Who, 60f), 24f);
            if (s.From >= 0) Bag(s.From, view);
            With(new Arrow());
            if (s.To >= 0) Bag(s.To, view);
            else if (s.Given >= 0) With(new Words(Say.Of("repeticao.handed"))).With(new Mark(s.Given, 60f));
            else Add(new Words(Say.Of("repeticao.stayed")));
        }

        private void Bag(int bag, PlayerView view) => With(new Mark(bag, 45f), 9f).With(new Words(Say.Of(TrainPlan.Rooms[view.Bags[bag].Room].Name)));
    }

    public sealed class Arrow : Drawing
    {
        public Arrow() : base(54f, 30f, (pen, r) =>
        {
            Draw.Line(pen, Look.Brass, 4f, new Vector2(0f, 15f), new Vector2(42f, 15f));
            Draw.Fill(pen, Look.Brass, new Vector2(36f, 3f), new Vector2(54f, 15f), new Vector2(36f, 27f));
        }) { }
    }
}
