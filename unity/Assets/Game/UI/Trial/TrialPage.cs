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
    public sealed class TrialState
    {
        public PlayerView View = new PlayerView();
        public Func<int, string> NameOf;
        public int Me, Left;
        public float InStage, SinceVerdict = float.PositiveInfinity;
        public int InspectionMs = 5000;
        /// <summary>From one person to the next at the table, on the 1920 of the screen.</summary>
        public float Apart = 335f;
        public bool CanSkip, ShowsCaptions = true;
        /// <summary>One line about a rule, or empty.</summary>
        public string Hint = "";
        /// <summary>Somebody left, or empty.</summary>
        public string News = "";
        /// <summary>Why this person has no part in the trial, or empty.</summary>
        public string Watches = "";
        public List<Said> Phrases = new List<Said>();
        public List<PlayerView.Line> Lines = new List<PlayerView.Line>();
        public WheelState Wheel = new WheelState();
    }

    /// <summary>
    /// The inspection, the discussion and the vote. The words stay above the hats and below the edge of the table: faces, hands and the item
    /// are evidence, and nothing covers them.
    /// </summary>
    public sealed class TrialPage : Page
    {
        private const float VerdictSeconds = 4f, Narrowest = 300f, PersonWidth = 294f, BrakeSeconds = 1f;

        private readonly Func<TrialState> _state;
        private readonly bool _votes;
        private readonly Box _item, _phase, _caption, _question, _mine;
        private readonly ItemPicture _picture = new ItemPicture(PlayerView.None, 120f);
        private readonly Words _what = new Words("", Letter.M, true), _where = new Words("", Letter.S, true), _phaseText = new Words(""), _seconds = new Words("", Letter.XL), _captionText = new Words(""),
            _questionText = new Words("", Letter.M), _watches = new Words(""), _mineText = new Words("", Letter.M, true);
        private readonly Box[] _people = new Box[Limits.MaxSeats];
        private readonly Box[] _phrases = new Box[3];
        private readonly Words[] _phraseText = new Words[3];
        private readonly KeyCap[] _phraseKeys = new KeyCap[3];
        private readonly VisualElement _skip, _name;
        private readonly KeyCap _before = new KeyCap(), _next = new KeyCap();
        private readonly Wheel _wheel;

        /// <param name="votes">The people can be chosen, in the vote and in the secret guess of the test evenings.</param>
        /// <param name="vote">For the seat of a person.</param>
        public TrialPage(Func<TrialState> state, bool votes, Action<int> vote = null, Action<int> wheel = null)
        {
            _state = state;
            _votes = votes;
            pickingMode = PickingMode.Ignore;
            _item = new Box(Look.Dusk).At(60f, 48f, 1476f, 144f).With(_picture).Column(_what, _where);
            Add(_item);
            _phase = new Box(votes ? Look.Bordeaux : Look.Green).At(1548f, 48f, 312f, 144f);
            _phase.style.justifyContent = Justify.SpaceBetween;
            _phase.Add(_phaseText);
            _phase.Add(_seconds);
            Add(_phase);
            _caption = new Box(Look.Dusk).At(348f, 204f, 1188f, 120f).Column(_captionText);
            _captionText.style.unityTextAlign = TextAnchor.MiddleCenter;
            Add(_caption);
            var skipKey = new KeyCap { Act = Act.Ticket };
            _skip = new Box(Look.Dusk).At(1548f, 204f, 312f, 84f).With(skipKey).Column(new Words(Say.Of("julgamento.skip")));
            _skip.AddToClassList("person");
            Add(_skip);

            for (var seat = 0; seat < _people.Length; seat++)
            {
                var who = seat;
                var box = votes ? new Press(Look.Dusk, () => vote?.Invoke(who)) { HasArrow = false } : new Box(Look.Dusk);
                box.AddToClassList("person");
                if (votes) box.With(new Words((seat + 1).ToString(), Letter.L), 9f);
                box.With(new Mark(seat, 54f), 9f).Column(new Words("", Letter.S, true));
                Add(_people[seat] = box.At(0f, 804f, PersonWidth, 84f, true));
            }
            for (var i = 0; i < _phrases.Length; i++)
            {
                (_phraseKeys[i], _phraseText[i]) = (new KeyCap(), new Words(""));
                Add(_phrases[i] = new Box(Look.Dusk).At(60f + i * 510f, 900f, 498f, 132f, true).With(_phraseKeys[i], 12f).Column(_phraseText[i]));
            }
            // At the end of the phrases that it changes.
            var keys = new VisualElement();
            (keys.style.flexDirection, keys.style.justifyContent) = (FlexDirection.Row, Justify.Center);
            _before.style.marginRight = 9f;
            keys.Add(_before);
            keys.Add(_next);
            var other = new Words(Say.Of("julgamento.name"));
            other.style.unityTextAlign = TextAnchor.MiddleCenter;
            _name = new Box(Look.Dusk).At(1590f, 900f, 270f, 132f, true).Column(keys, other);
            _name.AddToClassList("person");
            Add(_name);
            Add(_question = new Box(Look.Dusk).At(60f, 900f, 894f, 132f, true).Column(_questionText, _watches));
            Add(_mine = new Box(Look.Green).At(966f, 900f, 894f, 132f, true).Column(_mineText));
            Add(_wheel = new Wheel(state().Wheel, wheel));
            Refresh();
        }

        /// <summary>The keys of the three phrases: Q, E and R, or X, Y and B.</summary>
        public static (Act Keys, Act Pad) KeyOf(int phrase) => phrase == 0 ? (Act.Put, Act.Put) : phrase == 1 ? (Act.Use, Act.Cover) : (Act.Whistle, Act.Crouch);

        public override void Refresh()
        {
            var s = _state();
            var view = s.View;
            var opening = view.Stage == Match.Stage.Opening || view.TrialKind < 0;
            Shown(_phase, !opening);
            Shown(_skip, s.CanSkip);
            if (opening) ShowFinds(s); else ShowTrial(s);
            ShowPeople(s, opening);

            var plays = s.Watches == "";
            var talks = !_votes && !opening && plays;
            for (var i = 0; i < _phrases.Length; i++)
            {
                Shown(_phrases[i], talks && i < s.Phrases.Count);
                if (i >= s.Phrases.Count) continue;
                _phraseKeys[i].Keys = KeyOf(i);
                _phraseText[i].text = Phrases.Of(s.Phrases[i].Phrase, s.Phrases[i].About, s.Phrases[i].Room, seat => Brief(s.NameOf(seat)));
            }
            Shown(_name, talks && s.Phrases.Any(p => Saying.NeedsPerson(p.Phrase)));
            (_before.Keys, _next.Keys) = ((Act.Left, Act.Before), (Act.Right, Act.Next));
            Shown(_question, _votes || !plays);
            Shown(_mine, _votes && plays);
            Shown(_questionText, plays);
            Shown(_watches, !plays);
            _watches.text = s.Watches;
            if (_votes && plays)
            {
                var guess = view.Stage == Match.Stage.Guessing;
                _questionText.text = Say.Of(guess ? "julgamento.ask_guess" : "julgamento.ask_vote");
                _mineText.text = view.MyVote < 0 ? Say.Of(Controls.UsesPad ? "julgamento.how_pad" : "julgamento.how_keys")
                    : guess ? Say.Of("julgamento.my_guess", ("person", s.NameOf(view.MyVote))) : Say.Of("julgamento.my_vote", ("person", s.NameOf(view.MyVote)));
            }
            ShowCaption(s);
            _wheel.Show(s.Wheel, s.NameOf);
        }

        // One bag after the other, and then whoever had something on them.
        private void ShowFinds(TrialState s)
        {
            var finds = s.View.Finds.GroupBy(f => (f.Bag, f.Person)).ToList();
            _picture.Kind = PlayerView.None;
            // Everybody has to read why they cannot move, also when something was found.
            if (finds.Count == 0 || s.InStage < BrakeSeconds)
            {
                (_what.text, _where.text) = (Say.Of("julgamento.braked"), "");
                Shown(_picture, false);
                return;
            }
            var now = finds[Mathf.Clamp((int)((s.InStage - BrakeSeconds) / Mathf.Max(1f, s.InspectionMs / 1000f - BrakeSeconds) * finds.Count), 0, finds.Count - 1)];
            var (bag, person) = now.Key;
            _what.text = bag >= 0 ? bag == s.Me ? Say.Of("viagem.my_bag") : Say.Of("viagem.whose_bag", ("person", s.NameOf(bag)))
                : person == s.Me ? Say.Of("julgamento.caught_mine") : Say.Of("julgamento.caught", ("person", s.NameOf(person)));
            var kinds = now.Where(f => f.Kind >= 0).Select(f => f.Kind).ToList();
            _where.text = kinds.Count == 0 ? Say.Of("julgamento.empty") : string.Join(", ", kinds.Select(k => Say.Of(ItemKinds.All[k].Title)));
            Shown(_picture, kinds.Count > 0);
            if (kinds.Count > 0) _picture.Kind = kinds[0];
        }

        private void ShowTrial(TrialState s)
        {
            var view = s.View;
            _picture.Kind = view.TrialKind;
            Shown(_picture, true);
            var held = view.Finds.Any(f => f.Person == view.Accused && f.Kind == view.TrialKind);
            _what.text = Say.Of("julgamento.title", ("trial", view.Trial + 1), ("trials", view.Trials), ("item", Say.Of(ItemKinds.All[view.TrialKind].Title)));
            _where.text = view.Accused == s.Me ? Say.Of(held ? "julgamento.in_hands_mine" : "julgamento.in_bag_mine")
                : held ? Say.Of("julgamento.in_hands_of", ("person", s.NameOf(view.Accused))) : Say.Of("julgamento.in_bag_of", ("person", s.NameOf(view.Accused)));
            _phaseText.text = Say.Of(view.Stage == Match.Stage.Voting ? "julgamento.vote" : view.Stage == Match.Stage.Guessing ? "julgamento.guess" : "julgamento.discuss");
            _seconds.text = s.Left.ToString();
        }

        private void ShowPeople(TrialState s, bool opening)
        {
            var view = s.View;
            var seats = Enumerable.Range(0, view.Bags.Count).Where(p => view.Bags[p].Room >= 0).ToList();
            var apart = Mathf.Max(Narrowest, s.Apart);
            for (var seat = 0; seat < _people.Length; seat++)
            {
                var at = seats.IndexOf(seat);
                var box = _people[seat];
                Shown(box, at >= 0);
                if (at < 0) continue;
                box.style.left = Stage.Width / 2f + (at - (seats.Count - 1) / 2f) * apart - PersonWidth / 2f;
                box.Query<Words>().Last().text = seat == s.Me ? Say.Of("geral.you") : First(s.NameOf(seat));
                // Nobody votes for themselves, and whoever watches does not vote.
                if (_votes) box.SetEnabled(seat != s.Me && s.Watches == "");
                box.Line = !opening && seat == view.Accused ? Look.Cream : Look.Brass;
                box.Rim = _votes && seat == view.MyVote ? Look.Brass : (Color?)null;
                box.MarkDirtyRepaint();
            }
        }

        private void ShowCaption(TrialState s)
        {
            var view = s.View;
            var verdict = s.SinceVerdict < VerdictSeconds && view.Verdicts.Count > 0;
            var line = s.News == "" && s.ShowsCaptions && s.Lines.Count > 0;
            Shown(_caption, verdict || line || s.Hint != "" || s.News != "");
            _caption.Colour = verdict ? Look.Bordeaux : Look.Dusk;
            _caption.Rim = verdict ? Look.Cream : line ? (Color?)null : Look.Brass;
            _caption.MarkDirtyRepaint();
            if (verdict)
            {
                var last = view.Verdicts[view.Verdicts.Count - 1];
                // The same words for a tie and for too few votes: a difference would say that the owner voted.
                _captionText.text = last.Convicted < 0 ? Say.Of("julgamento.nobody") : last.Convicted == s.Me ? Say.Of("julgamento.convicted_mine") : Say.Of("julgamento.convicted", ("person", Short(s.NameOf(last.Convicted))));
            }
            else _captionText.text = line ? Phrases.Caption(s.Lines[s.Lines.Count - 1], s.Me, s.NameOf) : s.News != "" ? s.News : s.Hint;
        }
    }
}
