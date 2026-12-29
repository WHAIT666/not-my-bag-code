using System.Collections.Generic;
using System.Linq;
using NotMyBag.Client;
using NotMyBag.Match;
using UnityEngine;
using UnityEngine.UIElements;
using Cursor = UnityEngine.Cursor;

namespace NotMyBag.UI
{
    /// <summary>What the wheel shows: the eight phrases, or the people that a phrase can be about.</summary>
    public sealed class WheelState
    {
        public const int Phrases = 8;

        public bool IsOpen;
        /// <summary>The phrase that waits for a name, or null.</summary>
        public Phrase? Waiting;
        /// <summary>Under the stick or the mouse, or None.</summary>
        public int Lit = PlayerView.None;
        /// <summary>Everybody else who plays, by seat.</summary>
        public List<int> People = new List<int>();

        /// <summary>In the place of each person is their seat, so that the number of somebody here is their number in the vote.</summary>
        public bool Has(int index) => Waiting == null ? index >= 0 && index < Phrases : People.Contains(index);

        /// <returns>What to say, once nothing is missing.</returns>
        public Said? Choose(int index)
        {
            if (!Has(index)) return null;
            if (Waiting is { } phrase)
            {
                IsOpen = false;
                return new Said(phrase, index);
            }
            if (Saying.NeedsPerson((Phrase)index))
            {
                (Waiting, Lit) = ((Phrase)index, PlayerView.None);
                return null;
            }
            IsOpen = false;
            return new Said((Phrase)index);
        }

        /// <summary>Two columns of four: the stick points at one of them.</summary>
        public static int At(Vector2 stick) => stick.magnitude < 0.5f ? PlayerView.None
            : Mathf.Clamp(Mathf.FloorToInt((0.95f - stick.y / stick.magnitude) / 1.9f * 4f), 0, 3) * 2 + (stick.x < 0f ? 0 : 1);
    }

    /// <summary>The keys of the wheel. While it is open it has the numbers, the mouse and the right stick, and people can still walk.</summary>
    public sealed class WheelInput
    {
        public WheelState State { get; } = new WheelState();

        /// <summary>Once in each frame.</summary>
        /// <param name="allowed">False in the menus and while people vote, which closes it.</param>
        public void Step(bool allowed, int me)
        {
            if (!allowed || me < 0 || me >= Limits.MaxSeats)
            {
                Close();
                return;
            }
            if (Controls.WheelTapped)
            {
                if (State.IsOpen) Close(); else Open(me);
                return;
            }
            if (!State.IsOpen) return;
            if (Controls.Pressed(Act.Crouch, Act.Crouch) && Controls.UsesPad)
            {
                Close();
                return;
            }
            if (Controls.UsesPad)
            {
                var at = WheelState.At(Controls.Pointing);
                if (State.Has(at)) State.Lit = at;
                if (Controls.Pressed(Act.Use)) Choose(State.Lit);
            }
            else if (Controls.Digit > 0) Choose(Controls.Digit - 1);
        }

        public void Choose(int index)
        {
            if (State.Choose(index) is { } said) PlayerLink.Mine.Request(Ask.Say, said.Packed);
            if (!State.IsOpen) Close();
        }

        private void Open(int me)
        {
            (State.IsOpen, State.Waiting, State.Lit) = (true, null, PlayerView.None);
            State.People = Enumerable.Range(0, PlayerLink.View.Bags.Count).Where(s => s != me && PlayerLink.View.Bags[s].Room >= 0).ToList();
            Controls.Taken = true;
            // The mouse chooses too.
            (Cursor.lockState, Cursor.visible) = (CursorLockMode.None, true);
        }

        private void Close()
        {
            State.IsOpen = false;
            if (!Controls.Taken) return;
            Controls.Taken = false;
            Walker.HasMouse = Walker.HasMouse;
        }
    }

    /// <summary>The boxes of the wheel, over whatever is open: docs/ECRAS.md, screen 10.</summary>
    public sealed class Wheel : VisualElement
    {
        private readonly Box[] _boxes = new Box[WheelState.Phrases];
        private readonly Words[] _words = new Words[WheelState.Phrases];
        private readonly SeatMark[] _marks = new SeatMark[WheelState.Phrases];

        /// <param name="chosen">Pressed with the mouse.</param>
        public Wheel(WheelState state, System.Action<int> chosen)
        {
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            (style.left, style.right, style.top, style.bottom) = (0f, 0f, 0f, 0f);
            for (var i = 0; i < _boxes.Length; i++)
            {
                var which = i;
                _boxes[i] = new Box(Look.Night).With(new KeyNumber(i + 1)).With(_marks[i] = new SeatMark(60f)).Column(_words[i] = new Words("", Letter.S, true));
                _boxes[i].RegisterCallback<PointerEnterEvent>(_ => state.Lit = which);
                _boxes[i].RegisterCallback<PointerDownEvent>(_ => chosen?.Invoke(which));
                Add(_boxes[i].At(i % 2 == 0 ? 354f : 972f, 396f + i / 2 * 96f, 594f, 84f));
            }
        }

        public void Show(WheelState state, System.Func<int, string> nameOf)
        {
            style.display = state.IsOpen ? DisplayStyle.Flex : DisplayStyle.None;
            if (!state.IsOpen) return;
            for (var i = 0; i < _boxes.Length; i++)
            {
                _boxes[i].style.display = state.Has(i) ? DisplayStyle.Flex : DisplayStyle.None;
                if (!state.Has(i)) continue;
                _marks[i].Show(state.Waiting == null ? PlayerView.None : i);
                _words[i].text = state.Waiting == null ? Phrases.Of((Phrase)i, PlayerView.None, PlayerView.None, nameOf) : nameOf(i);
                _boxes[i].Colour = i == state.Lit ? Look.Bordeaux : Look.Night;
                _boxes[i].Rim = i == state.Lit ? Look.Cream : (Color?)null;
                _boxes[i].MarkDirtyRepaint();
            }
        }
    }

    /// <summary>A number of the keyboard. It is not there with a controller, which points.</summary>
    public sealed class KeyNumber : VisualElement
    {
        public KeyNumber(int number)
        {
            AddToClassList("keycap");
            Add(new Words(number.ToString()));
            schedule.Execute(() => style.display = Controls.UsesPad ? DisplayStyle.None : DisplayStyle.Flex).Every(250);
        }
    }
}
