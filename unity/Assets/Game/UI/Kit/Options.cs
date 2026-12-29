using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace NotMyBag.UI
{
    /// <summary>A line of the options: its name on the left, and on the right something that left and right change.</summary>
    public abstract class Setting : Press
    {
        protected readonly VisualElement Control;
        protected readonly Words Shown;

        protected Setting(string name, string shown, float width, float from, float to, bool isName = false) : base(Look.Dusk)
        {
            AddToClassList("setting");
            Add(new Words(name));
            Control = new Drawing(width, 60f, PaintControl);
            Shown = new Words(shown, Letter.S, isName, "value");
            (Shown.style.left, Shown.style.right) = (from, width - to);
            Control.Add(Shown);
            Add(Control);
            RegisterCallback<NavigationMoveEvent>(e =>
            {
                if (e.direction != NavigationMoveEvent.Direction.Left && e.direction != NavigationMoveEvent.Direction.Right) return;
                // Otherwise the choice would also jump to the box beside this one. Before the turn, which may make the whole page again.
                focusController.IgnoreEvent(e);
                e.StopPropagation();
                Turn(e.direction == NavigationMoveEvent.Direction.Right ? 1 : -1);
            });
        }

        /// <summary>The name above, for names and choices that do not fit side by side.</summary>
        public Setting Stacked()
        {
            AddToClassList("stacked");
            return this;
        }

        protected void Say(string shown)
        {
            Shown.text = shown;
            Control.MarkDirtyRepaint();
        }

        protected override void Submit() => Turn(1);
        protected abstract void Turn(int way);
        protected abstract void PaintControl(Painter2D pen, Rect r);
    }

    /// <summary>A lever on a brass scale.</summary>
    public sealed class Slide : Setting
    {
        private const float Room = 150f, Start = 12f;

        private readonly int _steps;
        private readonly Func<int, string> _say;
        private readonly Action<int> _changed;

        public int Value { get; private set; }

        /// <param name="say">The words for a value, such as "70%".</param>
        public Slide(string name, int steps, int value, Func<int, string> say, Action<int> changed = null, float width = 480f) : base(name, say(value), width, width - Room, width)
        {
            (_steps, Value, _say, _changed) = (steps, value, say, changed);
            Control.RegisterCallback<PointerDownEvent>(e => { Control.CapturePointer(e.pointerId); Drag(e.localPosition.x); });
            Control.RegisterCallback<PointerMoveEvent>(e => { if (Control.HasPointerCapture(e.pointerId)) Drag(e.localPosition.x); });
            Control.RegisterCallback<PointerUpEvent>(e => Control.ReleasePointer(e.pointerId));
        }

        private float End => Control.layout.width - Room - Start;

        protected override void Submit() { }
        protected override void Turn(int way) => Set(Value + way);
        private void Drag(float x) => Set(Mathf.RoundToInt((x - Start) / (End - Start) * _steps));

        private void Set(int value)
        {
            value = Mathf.Clamp(value, 0, _steps);
            if (value == Value) return;
            Value = value;
            Say(_say(value));
            _changed?.Invoke(value);
        }

        protected override void PaintControl(Painter2D pen, Rect r)
        {
            var y = r.height / 2f;
            Draw.Line(pen, Look.Brass, 2f, new Vector2(Start, y), new Vector2(End, y));
            for (var i = 0; i <= _steps; i++)
            {
                var tick = Mathf.Lerp(Start, End, i / (float)_steps);
                var half = i == 0 || i == _steps || i * 2 == _steps ? 15f : 6f;
                Draw.Line(pen, Look.Brass, 2f, new Vector2(tick, y - half), new Vector2(tick, y + half));
            }
            var at = Mathf.Lerp(Start, End, Value / (float)_steps);
            Draw.Line(pen, Look.Cream, 6f, new Vector2(Start, y), new Vector2(at, y));
            Draw.Line(pen, Look.Cream, 12f, new Vector2(at, y - 24f), new Vector2(at, y + 24f));
        }
    }

    /// <summary>One of a few choices, between two arrows.</summary>
    public sealed class Choice : Setting
    {
        private readonly bool _marks;
        private readonly string[] _choices;
        private readonly Action<int> _changed;

        public int Index { get; private set; }

        /// <param name="isName">The choices come from outside the game, and may end in dots.</param>
        public Choice(string name, string[] choices, int index, Action<int> changed = null, float width = 480f, bool isName = false, bool marks = true) : base(name, choices[index], width, 30f, width - 30f, isName)
        {
            (_choices, Index, _changed, _marks) = (choices, index, changed, marks && choices.Length < 9);
            // Above the marks that say which one it is.
            Shown.style.bottom = 6f;
            Control.RegisterCallback<ClickEvent>(e =>
            {
                Turn(e.localPosition.x < Control.layout.width / 2f ? -1 : 1);
                e.StopPropagation();
            });
        }

        /// <summary>Somebody else chose.</summary>
        public void Show(int index)
        {
            if (index == Index) return;
            Index = index;
            Say(_choices[Index]);
        }

        protected override void Turn(int way)
        {
            Show((Index + way + _choices.Length) % _choices.Length);
            _changed?.Invoke(Index);
        }

        protected override void PaintControl(Painter2D pen, Rect r)
        {
            var y = r.height / 2f;
            Draw.Fill(pen, Look.Brass, new Vector2(0f, y), new Vector2(18f, y - 15f), new Vector2(18f, y + 15f));
            Draw.Fill(pen, Look.Brass, new Vector2(r.width, y), new Vector2(r.width - 18f, y - 15f), new Vector2(r.width - 18f, y + 15f));
            for (var i = 0; _marks && i < _choices.Length; i++)
            {
                var x = r.width / 2f + (i - (_choices.Length - 1) / 2f) * 30f;
                Draw.Line(pen, i == Index ? Look.Cream : Look.Brass, i == Index ? 6f : 2f, new Vector2(x - 12f, r.height - 3f), new Vector2(x + 12f, r.height - 3f));
            }
        }
    }

    /// <summary>On or off, as a railway signal: the arm is level for no and raised for yes, and the word says it too.</summary>
    public sealed class Switch : Setting
    {
        private readonly string _yes, _no;
        private readonly Action<bool> _changed;

        public bool On { get; private set; }

        public Switch(string name, bool on, string yes, string no, Action<bool> changed = null, float width = 240f) : base(name, on ? yes : no, width, 90f, width) =>
            (On, _yes, _no, _changed) = (on, yes, no, changed);

        /// <summary>Somebody else chose.</summary>
        public void Show(bool on)
        {
            if (on == On) return;
            On = on;
            Say(On ? _yes : _no);
        }

        protected override void Turn(int way)
        {
            Show(!On);
            _changed?.Invoke(On);
        }

        protected override void PaintControl(Painter2D pen, Rect r)
        {
            var pivot = new Vector2(18f, On ? 36f : 24f);
            var way = On ? new Vector2(0.8f, -0.6f) : Vector2.right;
            Draw.Line(pen, Look.Brass, 6f, new Vector2(18f, 3f), new Vector2(18f, r.height));
            Draw.Line(pen, On ? Look.Cream : Look.Brass, 15f, pivot, pivot + way * 57f);
            Draw.Disc(pen, Look.Night, pivot, 5f);
        }
    }
}
