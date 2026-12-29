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
    public enum MicrophoneNow { None, On, Sending }

    /// <summary>Everything that the screen of a journey shows. Of the match, only what PlayerView says.</summary>
    public sealed class JourneyState
    {
        public PlayerView View = new PlayerView();
        public RulesConfig Rules = new RulesConfig();
        public Func<int, string> NameOf;
        public int Me, Room = -1;
        public (Hands.Target Target, int Index, BellKind Ring) Aimed;
        public int Near = PlayerView.None, Chosen;
        public int BoardingLeft, NoticeLeft;
        /// <summary>From 0 to 1: a bag that opens, a service, an offer that ends.</summary>
        public float Opened, Served, Offered;
        public int WaitingFor = PlayerView.None;
        public bool WasRefused, WasDenied, ShowsRoom, ShowsTicket;
        public MicrophoneNow Microphone;
        public bool ShowsCaptions = true;
        /// <summary>One line about a rule, or empty.</summary>
        public string Hint = "";
        /// <summary>Somebody left, or empty. It comes before what people say.</summary>
        public string News = "";
        public List<PlayerView.Line> Lines = new List<PlayerView.Line>();
        public WheelState Wheel = new WheelState();
        public List<(NoiseKind Kind, Vector2 At)> Noises = new List<(NoiseKind, Vector2)>();
    }

    /// <summary>What a person sees over the picture while they board and travel: docs/ECRAS.md, screens 3, 4 and 9. Every box has its place, so nothing jumps.</summary>
    public sealed class JourneyPage : Page
    {
        private const int Bells = 3, Slots = 3;
        private const float ComplaintSeconds = 4f;

        private readonly Func<JourneyState> _state;
        private readonly BellBand[] _bells = new BellBand[Bells];
        private readonly int[] _ringOf = { -1, -1, -1 };
        private readonly Dictionary<int, float> _complained = new Dictionary<int, float>();
        private readonly Band _notice;
        private readonly Box _station, _depart, _special, _goal, _parts, _roomName, _me, _carry, _action, _offer, _lid, _stain, _bagName, _put, _close;
        private readonly Words _stationText, _departText, _specialName, _specialRule, _goalText, _partsText, _roomText, _carryName, _carryState, _actionText, _offerText, _lidText, _bagText, _putText;
        private readonly KeyCap _actionKey, _offerKey, _lidKey, _putKey, _closeKey;
        private readonly ItemPicture _carryPicture;
        private readonly RoomStrip _rooms;
        private readonly Slot[] _slots = new Slot[Slots];
        private readonly VisualElement _aim, _noises, _heads, _below;
        private readonly NoiseDots _dots;
        private Card _card;
        private int _cardKind = PlayerView.None, _deal = -1;
        private readonly Box _caption, _bagCaption;
        private readonly Words _captionText = new Words(""), _bagCaptionText;
        private readonly Wheel _wheel;
        private readonly Box[] _coins = new Box[Limits.MaxSeats];
        private float _progress;

        public JourneyPage(Func<JourneyState> state, Action<int> wheel = null)
        {
            _state = state;
            pickingMode = PickingMode.Ignore;
            // Behind every box.
            Add(_heads = new VisualElement { pickingMode = PickingMode.Ignore });
            _heads.style.position = Position.Absolute;
            _heads.style.width = _heads.style.height = Length.Percent(100f);
            for (var i = 0; i < Bells; i++) Add(_bells[i] = (BellBand)new BellBand().At(354f + i * 408f, 48f, 396f, 84f));
            _notice = Band.Inspector("", "", "", Icons.Gong);
            Add(_notice.At(354f, 144f, 1212f, 144f));
            (_station, _stationText) = Line(60f, 48f, 1476f, 96f, Letter.L);
            (_depart, _departText) = Line(1548f, 48f, 312f, 96f, Letter.XL);
            _depart.Colour = Look.Green;
            _depart.Q<Words>().style.unityTextAlign = TextAnchor.MiddleRight;
            Add(_rooms = new RoomStrip(60f, 156f));
            Add(_special = new Box(Look.Dusk).At(60f, 372f, 1476f, 156f).Column(_specialName = new Words("", Letter.M), _specialRule = new Words("")));
            _special.Rim = Look.Brass;
            Add(_goal = new Box(Look.Dusk) { Rim = Look.Brass }.At(348f, 852f, 1224f, 132f, true).Column(_goalText = new Words("")));
            _goalText.style.unityTextAlign = TextAnchor.MiddleCenter;
            // Below the coins of everybody, where mine came from.
            Add(_parts = new Box(Look.Green).At(60f, 960f, 1794f, 72f, true).Column(_partsText = new Words("")));
            _partsText.style.unityTextAlign = TextAnchor.MiddleCenter;
            (_roomName, _roomText) = Line(60f, 300f, 480f, 84f, Letter.M);

            _aim = new Drawing(96f, 96f, (pen, r) =>
            {
                Draw.Disc(pen, Look.Night, r.center, 5f);
                Draw.Disc(pen, Look.Cream, r.center, 3f);
                if (_progress <= 0f) return;
                pen.BeginPath();
                pen.Arc(r.center, 28f, -90f, -90f + 360f * _progress);
                (pen.strokeColor, pen.lineWidth) = (Look.Cream, 9f);
                pen.Stroke();
            });
            _aim.name = Fit.Aim;
            _aim.style.position = Position.Absolute;
            (_aim.style.left, _aim.style.top) = (Stage.Width / 2f - 48f, Length.Percent(50f));
            _aim.style.marginTop = -48f;
            Add(_aim);

            // Only as wide as their words: whoever comes from ahead is right behind them.
            Add(_below = new VisualElement { pickingMode = PickingMode.Ignore });
            (_below.style.position, _below.style.alignItems) = (Position.Absolute, Align.Center);
            (_below.style.left, _below.style.width, _below.style.top, _below.style.marginTop) = (552f, 816f, Length.Percent(50f), 54f);
            (_action, _actionKey, _actionText) = Fitted(Look.Dusk);
            (_offer, _offerKey, _offerText) = Fitted(Look.Green);
            (_lid, _lidKey, _lidText) = Keyed(1380f, 576f, 480f, 132f, Look.Dusk);
            Add(_stain = new Box(Look.Dusk).At(1380f, 720f, 480f, 72f, true).Column(new Words(Say.Of("viagem.dirty_hands"))));
            _dots = new NoiseDots();
            _me = new Box(Look.Dusk).At(60f, 948f, 264f, 84f, true);
            _me.Add(_dots);
            Add(_me);

            _carry = new Box(Look.Dusk).At(1380f, 804f, 480f, 228f, true);
            _carry.With(_carryPicture = new ItemPicture(PlayerView.None, 132f)).Column(_carryName = new Words(""), _carryState = new Words(""));
            Add(_carry);

            // Beside the bag. In the middle are the bag itself and the hands in it.
            (_bagName, _bagText) = Line(60f, 444f, 510f, 84f, Letter.S, true);
            for (var i = 0; i < Slots; i++) Add(_slots[i] = (Slot)new Slot().At(60f, 540f + i * 132f, 510f, 126f, true));
            (_put, _putKey, _putText) = Keyed(1380f, 528f, 480f, 84f, Look.Dusk);
            Words closeText;
            (_close, _closeKey, closeText) = Keyed(1380f, 624f, 480f, 84f, Look.Dusk);
            closeText.text = Say.Of("viagem.bag_close");
            for (var seat = 0; seat < _coins.Length; seat++)
            {
                _coins[seat] = new Box(Look.Dusk).At(60f + seat * 300f, 816f, 294f, 132f, true).With(new Mark(seat, 60f)).Column(new Words("", Letter.S, true), new Words("", Letter.M));
                Add(_coins[seat]);
            }
            Add(_noises = new VisualElement { pickingMode = PickingMode.Ignore });
            _noises.style.position = Position.Absolute;
            _noises.style.width = _noises.style.height = Length.Percent(100f);
            _captionText.style.unityTextAlign = TextAnchor.MiddleCenter;
            Add(_caption = new Box(Look.Dusk).At(348f, 852f, 1020f, 180f, true).Column(_captionText));
            Add(_bagCaption = new Box(Look.Dusk).At(348f, 300f, 1014f, 132f).Column(_bagCaptionText = new Words("")));
            _bagCaptionText.style.unityTextAlign = TextAnchor.MiddleCenter;
            Add(_wheel = new Wheel(state().Wheel, wheel));
            Refresh();
        }

        private (Box, Words) Line(float x, float y, float width, float height, Letter letter, bool low = false)
        {
            var words = new Words("", letter, true);
            var box = new Box(Look.Dusk).At(x, y, width, height, low).Column(words);
            Add(box);
            return (box, words);
        }

        private (Box, KeyCap, Words) Keyed(float x, float y, float width, float height, Color colour)
        {
            var (key, words) = (new KeyCap(), new Words(""));
            var box = new Box(colour).At(x, y, width, height, y > 640f).With(key).Column(words);
            Add(box);
            return (box, key, words);
        }

        private (Box, KeyCap, Words) Fitted(Color colour)
        {
            var (key, words) = (new KeyCap(), new Words(""));
            var box = new Box(colour).With(key, 12f);
            words.style.flexShrink = 1f;
            box.Add(words);
            (box.style.maxWidth, box.style.minHeight, box.style.marginBottom) = (816f, 72f, 12f);
            _below.Add(box);
            return (box, key, words);
        }

        public override void Refresh()
        {
            var s = _state();
            var view = s.View;
            var boarding = view.Phase == Phase.Boarding;
            var moving = view.Phase == Phase.Journey || view.Phase == Phase.Free;
            // Whoever only watches has no hands.
            var plays = s.Me >= 0 && s.Me < Limits.MaxSeats && view.MyItem != PlayerView.None;
            var bag = moving && plays && view.IsBagOpen;
            if (_deal != view.Deal)
            {
                _deal = view.Deal;
                _complained.Clear();
                for (var i = 0; i < Bells; i++) _ringOf[i] = -1;
            }

            Shown(_station, boarding);
            Shown(_depart, boarding);
            if (boarding)
            {
                // The one outside the windows, where the last station ended.
                var place = Landscape.StationNames[Landscape.NameOf(view.Night, view.Station - 1)];
                _stationText.text = Say.Of(view.Station == view.Stations ? "viagem.station_last" : "viagem.station", ("station", view.Station), ("stations", view.Stations), ("place", place));
                _departText.text = s.BoardingLeft.ToString();
            }
            var (special, rule) = boarding ? About(view.Special, s.Rules) : (null, null);
            Shown(_special, special != null);
            if (special != null) (_specialName.text, _specialRule.text) = (special, rule);
            Shown(_rooms, boarding || (moving && s.ShowsTicket && !bag));
            _rooms.style.top = boarding ? 156f : 300f;
            _rooms.Show(view.Bags, seat => Called(s, seat));
            BoardingCard(s, boarding && plays);
            var goal = boarding && s.Hint != "";
            Shown(_goal, goal);
            if (goal) _goalText.text = s.Hint;
            var parts = boarding && !goal ? CoinParts.Of(view.MyCoins) : "";
            Shown(_parts, parts != "");
            _partsText.text = parts;
            for (var seat = 0; seat < _coins.Length; seat++)
            {
                // Whoever still has to learn what coins are for reads that first.
                var paid = boarding && !goal && seat < view.Coins.Count && view.Bags[seat].Room >= 0;
                Shown(_coins[seat], paid);
                if (!paid) continue;
                var words = _coins[seat].Query<Words>().ToList();
                (words[0].text, words[1].text) = (Called(s, seat), Signed(view.Coins[seat]));
            }

            ShowBells(view, moving, s.Rules);
            ShowNotice(s, moving);
            Shown(_roomName, moving && s.ShowsRoom && !s.ShowsTicket);
            _roomText.text = Say.Of(s.Room < 0 ? "geral.room_outside" : TrainPlan.Rooms[s.Room].Name);

            Shown(_me, moving && plays);
            _dots.Show(s.Rules.NoisePointsPerPlayer - view.MyNoise, s.Rules.NoisePointsPerPlayer, s.Microphone);
            ShowCarried(s, moving && plays);
            ShowOffer(s, moving && plays && !bag);
            ShowAction(s, moving && plays && !bag);
            ShowBag(s, bag);

            _progress = !moving || !plays ? 0f : view.MyBagInUse != PlayerView.None && !view.IsBagOpen ? s.Opened : view.MyRing != PlayerView.None && !view.IsWaiting ? s.Served : 0f;
            Shown(_aim, moving && !bag);
            _aim.MarkDirtyRepaint();
            ShowNoises(s, moving && s.ShowsCaptions);
            var lines = moving && s.ShowsCaptions && s.News == "" ? s.Lines : new List<PlayerView.Line>();
            // Somebody who speaks matters more than a hint, and both have the same place.
            Shown(_caption, moving && !bag && (lines.Count > 0 || s.Hint != "" || s.News != ""));
            _caption.Rim = lines.Count == 0 ? Look.Brass : (Color?)null;
            _caption.MarkDirtyRepaint();
            if (lines.Count == 0) _captionText.text = s.News != "" ? s.News : s.Hint;
            Shown(_bagCaption, lines.Count > 0 && bag);
            // The newest below, and only the newest over an open bag.
            if (lines.Count > 0)
            {
                var last = lines.Skip(lines.Count - 2).Select(l => Phrases.Caption(l, s.Me, s.NameOf)).ToList();
                // Three lines fit, whatever the size of the letters.
                var across = Settings.Now.TextSize == TextSize.Normal ? 62 : Settings.Now.TextSize == TextSize.Large ? 50 : 41;
                if (last.Sum(l => (l.Length + across - 1) / across) > 3) last.RemoveAt(0);
                _captionText.text = string.Join("\n", last);
            }
            if (lines.Count > 0) _bagCaptionText.text = Phrases.Caption(lines[lines.Count - 1], s.Me, s.NameOf);
            _wheel.Show(s.Wheel, s.NameOf);
        }

        /// <summary>The rule of this station and what it changes, or nothing.</summary>
        private static (string Name, string Rule) About(Special special, RulesConfig rules)
        {
            switch (special)
            {
                case Special.Suspicious: return (Say.Of("viagem.special_suspicious"), Say.Of("viagem.special_suspicious_rule"));
                case Special.Dog: return (Say.Of("viagem.special_dog"), Say.Of("viagem.special_dog_rule"));
                case Special.Blackout: return (Say.Of("viagem.special_blackout"), Say.Of("viagem.special_blackout_rule", ("seconds", rules.BlackoutMs / 1000)));
                default: return (null, null);
            }
        }

        private static string Called(JourneyState s, int seat) => seat == s.Me ? Say.Of("geral.you") : First(s.NameOf(seat));

        /// <summary>Names over the people in sight.</summary>
        public void ShowHeads(IReadOnlyList<(int Seat, Vector2 At)> seen, Func<int, string> nameOf)
        {
            while (_heads.childCount < seen.Count) _heads.Add(new HeadTag());
            for (var i = 0; i < _heads.childCount; i++)
            {
                Shown(_heads[i], i < seen.Count);
                if (i < seen.Count) ((HeadTag)_heads[i]).Show(seen[i].Seat, Short(nameOf(seen[i].Seat)), seen[i].At);
            }
        }

        private void BoardingCard(JourneyState s, bool shown)
        {
            if (_card != null) Shown(_card, shown);
            if (!shown || _cardKind == s.View.MyItem) return;
            _card?.RemoveFromHierarchy();
            _cardKind = s.View.MyItem;
            var kind = ItemKinds.All[_cardKind];
            var about = Say.Of(kind.Size == ItemSize.Small ? "viagem.about_small" : "viagem.about_large") + " " + Say.Of(kind.Trait == ItemTrait.Dirty ? "viagem.about_dirty"
                : kind.Trait == ItemTrait.Noisy ? "viagem.about_noisy" : kind.Trait == ItemTrait.Smelly ? "viagem.about_smelly" : kind.Trait == ItemTrait.Alive ? "viagem.about_alive" : "viagem.about_normal");
            _card = new Card(new ItemPicture(_cardKind, 204f, true), 204f, Say.Of("viagem.is_yours"), Say.Of(kind.Title), about);
            Insert(1, _card.At(480f, 540f, 960f, 264f, true));
        }

        // A bell keeps its place until it ends, and then the next one may take it.
        private void ShowBells(PlayerView view, bool moving, RulesConfig rules)
        {
            for (var i = 0; i < view.Rings.Count; i++)
                if (view.Rings[i].Now == BellNow.Complained && !_complained.ContainsKey(i)) _complained[i] = Time.time;
            bool Lives(int ring) => ring >= 0 && ring < view.Rings.Count && (view.Rings[ring].Now == BellNow.Ringing || (view.Rings[ring].Now == BellNow.Complained && Time.time - _complained[ring] < ComplaintSeconds));
            for (var i = 0; i < Bells; i++) if (!Lives(_ringOf[i])) _ringOf[i] = -1;
            for (var ring = 0; ring < view.Rings.Count; ring++)
            {
                var free = Array.IndexOf(_ringOf, -1);
                if (free >= 0 && Lives(ring) && Array.IndexOf(_ringOf, ring) < 0) _ringOf[free] = ring;
            }
            for (var i = 0; i < Bells; i++)
            {
                Shown(_bells[i], moving && _ringOf[i] >= 0);
                if (_ringOf[i] >= 0) _bells[i].Show(view.Rings[_ringOf[i]], rules);
            }
        }

        private void ShowNotice(JourneyState s, bool moving)
        {
            var view = s.View;
            var on = moving && view.NoticeBag >= 0;
            Shown(_notice, on);
            if (!on) return;
            var mine = view.NoticeBag == s.Me;
            var room = Say.Of(TrainPlan.Rooms[view.Bags[view.NoticeBag].Room].Name);
            _notice.What = Say.Of(view.IsSealed ? mine ? "viagem.sealed_mine" : "viagem.sealed_of" : mine ? "viagem.notice_mine" : "viagem.notice_of");
            _notice.Who = mine ? room : $"{s.NameOf(view.NoticeBag)} · {room}";
            _notice.Whose = view.NoticeBag;
            _notice.Seconds = view.IsSealed ? "" : s.NoticeLeft.ToString();
        }

        private void ShowCarried(JourneyState s, bool shown)
        {
            var view = s.View;
            var stained = s.Me < view.People.Count && view.People[s.Me].Stained;
            // Always, whatever they carry: everybody else sees it too.
            Shown(_stain, shown && stained);
            Shown(_carry, shown && (view.Carried != PlayerView.None || view.MyTray != Tray.None));
            _carryPicture.Kind = view.Carried;
            Shown(_carryPicture, view.Carried != PlayerView.None);
            var small = view.Carried != PlayerView.None && ItemKinds.All[view.Carried].Size == ItemSize.Small;
            if (view.Carried != PlayerView.None)
            {
                _carryName.text = Say.Of(ItemKinds.All[view.Carried].Title);
                _carryState.text = Say.Of(view.IsShown ? "viagem.everybody_sees" : view.MyTray == Tray.Item ? "viagem.under_lid" : small ? "viagem.in_coat" : "viagem.in_hand");
            }
            else
            {
                _carryName.text = Say.Of(view.MyTray == Tray.Soup ? "viagem.tray_soup" : "viagem.tray_empty");
                _carryState.text = "";
            }
            Shown(_carryState, _carryState.text != "");
            // Only a small item moves between the coat and the tray.
            Shown(_lid, shown && small && view.MyTray != Tray.None && !view.IsShown && !view.IsBagOpen);
            _lidKey.Act = Act.Cover;
            _lidText.text = Say.Of(view.MyTray == Tray.Item ? "viagem.uncover" : "viagem.cover");
        }

        private void ShowAction(JourneyState s, bool shown)
        {
            var (text, act) = Action(s);
            Shown(_action, shown && text != null);
            if (text == null) return;
            _actionText.text = text;
            _actionKey.Act = act;
            // An open door is where people come from, and hardly anybody wants to close it: one word, lower down.
            var quiet = s.Aimed.Target == Hands.Target.Door && act == Act.Use && text == Say.Of("viagem.bag_close");
            if (quiet) _action.BringToFront(); else _offer.BringToFront();
            _action.style.marginTop = quiet && _offer.style.display == DisplayStyle.None ? 96f : 0f;
            _action.Line = quiet ? Color.clear : Look.Brass;
            _action.MarkDirtyRepaint();
        }

        /// <summary>The one thing to say beside the aim, and the key that does it, if there is one.</summary>
        private static (string Text, Act? Act) Action(JourneyState s)
        {
            var view = s.View;
            if (view.IsWaiting) return (Say.Of("viagem.one_missing"), null);
            if (view.MyRing >= 0 && view.MyRing < view.Rings.Count)
            {
                var kind = view.Rings[view.MyRing].Kind;
                return (Say.Of(kind == BellKind.Soup ? "viagem.serving_soup" : kind == BellKind.Window ? "viagem.serving_window" : "viagem.serving_together"), null);
            }
            string Bag(int seat) => seat == s.Me ? Say.Of("geral.bag_mine") : Say.Of("geral.bag_of", ("person", Short(s.NameOf(seat))));
            if (view.MyBagInUse != PlayerView.None) return (Say.Of("viagem.bag_opening", ("bag", Bag(view.MyBagInUse))), null);
            if (s.WasDenied) return (Say.Of("viagem.denied"), null);
            if (view.IsShown) return (Say.Of("viagem.not_soup"), null);
            switch (s.Aimed.Target)
            {
                case Hands.Target.Door: return (Say.Of((view.ClosedDoors >> s.Aimed.Index & 1) != 0 ? "viagem.door_open" : "viagem.bag_close"), Act.Use);
                case Hands.Target.Bag:
                    if (view.IsSealed && s.Aimed.Index == view.NoticeBag) return (Say.Of("viagem.bag_sealed", ("bag", Bag(s.Aimed.Index))), null);
                    return (Say.Of("viagem.bag_open", ("bag", Bag(s.Aimed.Index))), Act.Use);
                case Hands.Target.Counter:
                    if (view.MyTray == Tray.None && view.TraysLeft <= 0) return (Say.Of("viagem.trays_gone"), null);
                    return (Say.Of(view.MyTray == Tray.Soup ? "viagem.tray_return" : view.MyTray == Tray.Empty ? "viagem.tray_fill" : "viagem.tray_take"), Act.Use);
                case Hands.Target.Serve:
                    if (s.Aimed.Ring == BellKind.Soup && view.MyTray != Tray.Soup && view.MyTray != Tray.Item) return (Say.Of("viagem.wants_soup"), null);
                    return (Say.Of(s.Aimed.Ring == BellKind.Together ? "viagem.serve_together" : s.Aimed.Ring == BellKind.Window ? "viagem.serve_window" : "viagem.serve_soup"), Act.Use);
                case Hands.Target.Lid: return (Say.Of("viagem.lift_lid", ("person", Short(s.NameOf(s.Aimed.Index)))), Act.Use);
                default: return (null, null);
            }
        }

        private void ShowOffer(JourneyState s, bool shown)
        {
            var view = s.View;
            string text = null;
            Act? act = null;
            _offer.Colour = Look.Green;
            // In the tunnel nobody knows who that is, and the heads have no names either.
            string Who(int seat, bool first = false) => !view.IsDark ? Short(s.NameOf(seat)) : first ? Say.Of("viagem.somebody_first") : Say.Of("viagem.somebody");
            if (view.OfferFrom >= 0)
            {
                text = Say.Of(view.Carried == PlayerView.None ? "viagem.offer" : "viagem.offer_full", ("person", Who(view.OfferFrom, true)));
                if (view.Carried == PlayerView.None) act = Act.Give;
            }
            else if (s.WaitingFor >= 0) text = Say.Of("viagem.offer_waiting", ("person", Who(s.WaitingFor)));
            else if (s.WasRefused) text = Say.Of("viagem.offer_refused");
            else if (s.Near >= 0 && view.Carried != PlayerView.None)
            {
                text = Say.Of("viagem.give", ("item", Say.Of(ItemKinds.All[view.Carried].Key)), ("person", Who(s.Near)));
                act = Act.Give;
                _offer.Colour = Look.Dusk;
            }
            Shown(_offer, shown && text != null);
            if (text == null) return;
            _offerText.text = text;
            _offerKey.Act = act;
            _offer.Left = view.OfferFrom >= 0 ? 1f - s.Offered : 0f;
            _offer.MarkDirtyRepaint();
        }

        private void ShowBag(JourneyState s, bool open)
        {
            var view = s.View;
            Shown(_bagName, open);
            Shown(_put, open && s.View.Carried != PlayerView.None);
            Shown(_close, open);
            foreach (var slot in _slots) Shown(slot, open);
            if (!open) return;
            _bagText.text = view.MyBagInUse == s.Me ? Say.Of("viagem.my_bag") : Say.Of("viagem.whose_bag", ("person", s.NameOf(view.MyBagInUse)));
            var free = view.Carried == PlayerView.None;
            for (var i = 0; i < Slots; i++) _slots[i].Show(i < view.Contents.Count ? view.Contents[i] : PlayerView.None, i, free && i < view.Contents.Count, Controls.UsesPad && i == s.Chosen);
            var full = view.Contents.Count >= s.Rules.BagCapacity;
            _putText.text = full ? Say.Of("viagem.bag_full", ("count", view.Contents.Count), ("all", s.Rules.BagCapacity)) : Say.Of("viagem.bag_put");
            _putKey.Act = full ? (Act?)null : Act.Put;
            _closeKey.Act = Act.Use;
        }

        private void ShowNoises(JourneyState s, bool moving)
        {
            Shown(_noises, moving);
            while (_noises.childCount < s.Noises.Count) _noises.Add(new NoiseTag());
            for (var i = 0; i < _noises.childCount; i++)
            {
                Shown(_noises[i], i < s.Noises.Count);
                if (i < s.Noises.Count) ((NoiseTag)_noises[i]).Show(s.Noises[i].Kind, s.Noises[i].At);
            }
        }

        /// <summary>Coins that came or went.</summary>
        public static string Signed(int coins) => coins > 0 ? "+" + coins : coins < 0 ? "−" + -coins : "0";
    }
}
