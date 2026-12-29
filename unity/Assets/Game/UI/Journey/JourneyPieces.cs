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
    /// <summary>The key or button of an action, as it is printed on the device in use. Without an action it is not there.</summary>
    public sealed class KeyCap : VisualElement
    {
        private readonly Words _name = new Words("");

        public KeyCap()
        {
            AddToClassList("keycap");
            Add(_name);
            style.display = DisplayStyle.None;
        }

        public Act? Act { set => Show(value, value); }
        /// <summary>For what a keyboard and a controller do with keys of different actions.</summary>
        public (Act Keys, Act Pad) Keys { set => Show(value.Keys, value.Pad); }

        private void Show(Act? keys, Act? pad)
        {
            var act = Controls.UsesPad ? pad : keys;
            style.display = act.HasValue ? DisplayStyle.Flex : DisplayStyle.None;
            if (act.HasValue) _name.text = Controls.NameOf(act.Value);
        }
    }

    /// <summary>A bell that rings, or the passenger who complained because nobody went.</summary>
    public sealed class BellBand : Box
    {
        private readonly Words _room = new Words("");
        private readonly VisualElement _icon;
        private BellKind _kind;
        private bool _torn;

        public BellBand() : base(Look.Green)
        {
            With(_icon = new Drawing(54f, 54f, (pen, r) =>
            {
                if (_kind == BellKind.Soup) Icons.Soup(pen, r); else if (_kind == BellKind.Window) Icons.Window(pen, r); else Icons.Hands(pen, r);
            }));
            Column(_room);
        }

        public void Show(PlayerView.Ring ring, RulesConfig rules)
        {
            _torn = ring.Now == BellNow.Complained;
            if (_kind != ring.Kind) _icon.MarkDirtyRepaint();
            _kind = ring.Kind;
            _icon.style.display = _torn ? DisplayStyle.None : DisplayStyle.Flex;
            var room = Say.Of(TrainPlan.Rooms[ring.Room].Name);
            _room.text = _torn ? Say.Of("viagem.ring_complained", ("room", room)) : room;
            Left = _torn ? 0f : ring.Left * 1000f / rules.BellPatienceMs;
            MarkDirtyRepaint();
        }

        protected override void Paint(Painter2D pen)
        {
            base.Paint(pen);
            if (!_torn) return;
            // The paper tears.
            var x = layout.width - 27f;
            Draw.Fill(pen, Look.Night, new Vector2(x, 0f), new Vector2(x + 15f, 0f), new Vector2(x + 6f, 27f), new Vector2(x + 21f, 48f), new Vector2(x + 9f, 84f), new Vector2(x - 3f, 84f), new Vector2(x + 9f, 48f), new Vector2(x - 6f, 27f));
        }
    }

    /// <summary>The six rooms in the order of the train, with whose bags are in each. Empty rooms stay dark.</summary>
    public sealed class RoomStrip : VisualElement
    {
        private readonly List<Box> _boxes = new List<Box>();
        private readonly List<VisualElement> _marks = new List<VisualElement>();
        private string _shown;

        public const float High = 204f;

        public RoomStrip(float x, float y)
        {
            style.position = Position.Absolute;
            (style.left, style.top, style.width, style.height) = (x, y, 1800f, High);
            for (var i = 0; i < TrainPlan.BagRooms.Count; i++)
            {
                var marks = new VisualElement();
                marks.style.height = 120f;
                var box = new Box(Look.Dusk).At(i * 300f, 0f, 294f, High).Column(new Words(Say.Of(TrainPlan.Rooms[TrainPlan.BagRooms[i]].Name)), marks);
                Add(box);
                _boxes.Add(box);
                _marks.Add(marks);
            }
        }

        /// <param name="nameOf">A short one, by seat.</param>
        public void Show(List<PlayerView.Bag> bags, System.Func<int, string> nameOf)
        {
            var now = string.Join(",", bags.Select((b, seat) => b.Room < 0 ? "" : $"{b.Room} {Walker.ColourOf(seat)} {nameOf(seat)}"));
            if (now == _shown) return;
            _shown = now;
            for (var i = 0; i < _boxes.Count; i++)
            {
                _marks[i].Clear();
                for (var seat = 0; seat < bags.Count; seat++)
                {
                    if (bags[seat].Room != TrainPlan.BagRooms[i]) continue;
                    var line = new VisualElement();
                    (line.style.flexDirection, line.style.alignItems, line.style.height) = (FlexDirection.Row, Align.Center, 60f);
                    var mark = new Mark(seat, 54f);
                    mark.style.marginRight = 12f;
                    line.Add(mark);
                    line.Add(new Words(nameOf(seat), Letter.S, true));
                    _marks[i].Add(line);
                }
                _boxes[i].SetEnabled(_marks[i].childCount > 0);
                _boxes[i].EnableInClassList("faint", _marks[i].childCount == 0);
                _boxes[i].MarkDirtyRepaint();
            }
        }
    }

    /// <summary>Where the coins of a player came from in the last station, in one line. Only they are told.</summary>
    public static class CoinParts
    {
        /// <param name="coins">In the order of CoinsFor, or empty.</param>
        /// <returns>Empty when nothing came or went.</returns>
        public static string Of(List<int> coins) => string.Join(" · ", coins.Select((c, i) => (Coins: c, What: (CoinsFor)i)).Where(p => p.Coins != 0).Select(p => Name(p.What, JourneyPage.Signed(p.Coins))));

        private static string Name(CoinsFor what, string coins)
        {
            switch (what)
            {
                case CoinsFor.Hidden: return Say.Of("geral.coins_hidden", ("coins", coins));
                case CoinsFor.HiddenAtHome: return Say.Of("geral.coins_home", ("coins", coins));
                case CoinsFor.Votes: return Say.Of("geral.coins_votes", ("coins", coins));
                case CoinsFor.Framed: return Say.Of("geral.coins_framed", ("coins", coins));
                case CoinsFor.Fines: return Say.Of("geral.coins_fines", ("coins", coins));
                default: return Say.Of("geral.coins_tips", ("coins", coins));
            }
        }
    }

    /// <summary>One of the three places of an open bag.</summary>
    public sealed class Slot : Box
    {
        private readonly KeyCap _key = new KeyCap();
        private readonly ItemPicture _picture = new ItemPicture(PlayerView.None, 90f);
        private readonly Words _name = new Words("");

        public Slot() : base(Look.Dusk)
        {
            AddToClassList("slot");
            With(_key, 12f).With(_picture, 12f).Column(_name);
        }

        /// <param name="chosen">With the cross of a controller.</param>
        public void Show(int kind, int place, bool canTake, bool chosen)
        {
            _picture.Kind = kind;
            _name.text = kind == PlayerView.None ? Say.Of("viagem.slot_empty") : Say.Of(ItemKinds.All[kind].Title);
            _key.Act = !canTake ? (Act?)null : Controls.UsesPad ? chosen ? Act.Put : (Act?)null : (Act)((int)Act.First + place);
            Rim = chosen && canTake ? Look.Cream : (Color?)null;
            MarkDirtyRepaint();
        }
    }

    /// <summary>The points of noise that this player still has, and what the microphone does.</summary>
    public sealed class NoiseDots : Drawing
    {
        private readonly int[] _now;

        public NoiseDots() : this(new int[3]) { }

        private NoiseDots(int[] now) : base(216f, 60f, (pen, r) =>
        {
            for (var i = 0; i < now[1]; i++)
            {
                var at = new Vector2(15f + i * 36f, r.center.y);
                Draw.Disc(pen, i < now[0] ? Look.Cream : Look.Brass, at, 15f);
                if (i >= now[0]) Draw.Disc(pen, Look.Night, at, 12f);
            }
            // Three pictures that nobody mixes up: crossed out, hollow, and lit.
            var microphone = (MicrophoneNow)now[2];
            var (x, y) = (184f, r.center.y - 3f);
            var sends = microphone == MicrophoneNow.Sending;
            if (sends) Draw.Disc(pen, Look.Cream, new Vector2(x, r.center.y), 30f);
            var ink = sends ? Look.Night : microphone == MicrophoneNow.On ? Look.Cream : Look.Brass;
            void Capsule(Color colour, float half)
            {
                Draw.Line(pen, colour, 2f * half, new Vector2(x, y - 13f), new Vector2(x, y + 3f));
                foreach (var end in new[] { -13f, 3f }) Draw.Disc(pen, colour, new Vector2(x, y + end), half);
            }
            Capsule(ink, 9f);
            if (!sends) Capsule(Look.Night, 6f);
            pen.BeginPath();
            pen.Arc(new Vector2(x, y + 2f), 15f, 0f, 180f);
            (pen.strokeColor, pen.lineWidth) = (ink, 3f);
            pen.Stroke();
            Draw.Line(pen, ink, 3f, new Vector2(x, y + 17f), new Vector2(x, y + 25f));
            Draw.Line(pen, ink, 3f, new Vector2(x - 9f, y + 25f), new Vector2(x + 9f, y + 25f));
            if (microphone == MicrophoneNow.None) Draw.Line(pen, Look.Cream, 6f, new Vector2(x - 24f, y + 27f), new Vector2(x + 24f, y - 24f));
        }) => _now = now;

        public void Show(int left, int all, MicrophoneNow microphone)
        {
            if (_now[0] == left && _now[1] == all && _now[2] == (int)microphone) return;
            (_now[0], _now[1], _now[2]) = (left, all, (int)microphone);
            MarkDirtyRepaint();
        }
    }

    /// <summary>A noise, written where it came from. It moves over the picture, so it has no box of its own.</summary>
    public sealed class NoiseTag : VisualElement
    {
        private readonly Words _words = new Words("");

        public NoiseTag()
        {
            AddToClassList("noise");
            _words.style.whiteSpace = WhiteSpace.NoWrap;
            Add(_words);
        }

        /// <param name="at">In the middle of the words, on the screen of 1920 x 1080.</param>
        public void Show(NoiseKind kind, Vector2 at)
        {
            _words.text = Say.Of(kind == NoiseKind.Shout || kind == NoiseKind.Cry ? "viagem.noise_shout" : kind == NoiseKind.Whistle ? "viagem.noise_whistle" : kind == NoiseKind.Knock ? "viagem.noise_knock"
                : kind == NoiseKind.NotSoup ? "viagem.noise_not_soup" : kind == NoiseKind.Alarm ? "viagem.noise_alarm" : "viagem.noise_cuckoo");
            (style.left, style.top) = (at.x, at.y);
        }
    }
}
