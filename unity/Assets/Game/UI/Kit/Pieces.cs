using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace NotMyBag.UI
{
    /// <summary>The news of the inspector, larger than anything else over the game.</summary>
    public sealed class Band : Box
    {
        private readonly Words _what, _who, _seconds;
        private readonly SeatMark _mark = new SeatMark(84f);

        public string What { set => _what.text = value; }
        /// <summary>May hold the name of a person, and end in dots.</summary>
        public string Who { set => _who.text = value; }
        /// <summary>The seat of that person.</summary>
        public int Whose { set => _mark.Show(value); }
        public string Seconds { set => _seconds.text = value; }

        public static Band Inspector(string what, string who, string seconds, Action<Painter2D, Rect> icon) => new Band(what, who, seconds, icon) { Rim = Look.Alarm };

        private Band(string what, string who, string seconds, Action<Painter2D, Rect> icon) : base(Look.Bordeaux)
        {
            (_what, _who, _seconds) = (new Words(what), new Words(who, Letter.M, true), new Words(seconds, Letter.XL));
            With(new Drawing(96f, 96f, icon)).With(_mark);
            Column(_what, _who);
            Add(_seconds);
        }
    }

    /// <summary>A paper ticket: a stub with a drawing, a line to tear, and words in ink. The only piece with dark words, because it is an object of paper.</summary>
    public sealed class Card : Box
    {
        public Card(VisualElement picture, float pictureSize, string above, string title, string below) : base(Look.Cream)
        {
            Tear = 24f + pictureSize + 21f;
            Line = Look.Bordeaux;
            With(picture, 42f);
            Column(new Words(above, Letter.S, false, "ink"), new Words(title, Letter.L, false, "ink"), new Words(below, Letter.S, false, "ink"));
        }

        protected override void Paint(Painter2D pen)
        {
            base.Paint(pen);
            for (var y = 30f; y < layout.height - 24f; y += 15f) Draw.Disc(pen, Look.Night, new Vector2(Tear, y), 3f);
        }
    }

    /// <summary>A list that follows what is chosen. The bar on the right says how much there is.</summary>
    public sealed class Rows : VisualElement
    {
        private const float Gap = 12f, Bar = 18f, PerNotch = 40f;

        private readonly VisualElement _all = new VisualElement();
        private float _top;

        public Rows(float x, float y, float width, float height)
        {
            style.position = Position.Absolute;
            (style.left, style.top, style.width, style.height) = (x, y, width, height);
            style.overflow = Overflow.Hidden;
            _all.style.position = Position.Absolute;
            (_all.style.left, _all.style.right, _all.style.top) = (0f, Bar, 0f);
            Add(_all);
            RegisterCallback<FocusInEvent>(e => Follow((VisualElement)e.target));
            RegisterCallback<WheelEvent>(e => Move(_top + e.delta.y * PerNotch));
            _all.RegisterCallback<GeometryChangedEvent>(_ => Move(_top));
            generateVisualContent += c => Paint(c.painter2D);
        }

        /// <param name="height">0 for as high as its words.</param>
        public Rows Row(Box row, float height = 0f)
        {
            if (height > 0f) row.style.height = height;
            row.style.marginBottom = Gap;
            _all.Add(row);
            return this;
        }

        private float Length => Mathf.Max(1f, _all.layout.height - Gap);

        private void Follow(VisualElement row)
        {
            while (row != null && row.parent != _all) row = row.parent;
            if (row == null) return;
            if (row.layout.y < _top) Move(row.layout.y);
            else if (row.layout.yMax > _top + layout.height) Move(row.layout.yMax - layout.height);
        }

        private void Move(float top)
        {
            _top = Mathf.Clamp(top, 0f, Mathf.Max(0f, Length - layout.height));
            _all.style.top = -_top;
            MarkDirtyRepaint();
        }

        private void Paint(Painter2D pen)
        {
            var share = layout.height / Length;
            if (share >= 1f) return;
            var x = layout.width - 3f;
            Draw.Line(pen, Look.Brass, 2f, new Vector2(x, 0f), new Vector2(x, layout.height));
            Draw.Line(pen, Look.Cream, 6f, new Vector2(x, _top * share), new Vector2(x, (_top + layout.height) * share));
        }
    }
}
