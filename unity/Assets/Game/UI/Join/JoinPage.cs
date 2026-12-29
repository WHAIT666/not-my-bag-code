using System.Collections.Generic;
using System.Linq;
using NotMyBag.Text;
using UnityEngine;
using UnityEngine.UIElements;

namespace NotMyBag.UI
{
    /// <summary>Makes a room, or enters the one of a friend with its code. The 32 letters are on the screen for whoever has a controller, and a keyboard just types.</summary>
    public sealed class JoinPage : Page
    {
        // The letters that a code can have: see RoomCode.
        private const string Letters = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";
        private const int Length = 8, PerLine = 8;

        private readonly Front _front;
        private readonly Words _shown, _message;
        private readonly Press _enter;
        private string _code = "";

        /// <param name="front">Null for a picture.</param>
        public JoinPage(Front front, string code = "", string message = "")
        {
            _front = front;
            Title(Say.Of("menu.friends"));
            Button(Say.Of("sala.create"), 60f, 180f, 852f, 96f, () => _front.Rooms.Create(), Look.Green);
            Note(60f, 300f, 852f, 132f, Say.Of("sala.type_code"));
            _shown = new Words("", Letter.XL, false, "code");
            Add(new Box(Look.Dusk).At(60f, 444f, 852f, 108f).Column(_shown));
            _message = Note(60f, 684f, 852f, 180f, message);
            Shown(_message.GetFirstAncestorOfType<Box>(), message != "");

            for (var i = 0; i < Letters.Length; i++)
            {
                var letter = Letters[i];
                var key = Button(letter.ToString(), 1008f + i % PerLine * 108f, 180f + i / PerLine * 108f, 96f, 96f, () => Type(letter));
                key.AddToClassList("key");
            }
            Button(Say.Of("sala.erase"), 1008f, 636f, 420f, 96f, Erase);
            _enter = Button(Say.Of("sala.enter"), 60f, 564f, 852f, 96f, () => _front.Rooms.Enter(_code), Look.Green);
            Button(Say.Of("menu.back_one"), 1440f, 636f, 420f, 96f, () => _front.Back());
            Add(Help.Box(true));

            _code = code;
            Write();
            RegisterCallback<KeyDownEvent>(OnKey, TrickleDown.TrickleDown);
        }

        /// <summary>What was typed so far.</summary>
        public string Code => _code;

        public override void Refresh()
        {
            if (_front == null) return;
            var rooms = _front.Rooms;
            _message.text = rooms.Room.IsBusy || rooms.Room.IsIn ? Say.Of("sala.busy") : rooms.Message;
            Shown(_message.GetFirstAncestorOfType<Box>(), _message.text != "");
        }

        private void Type(char letter)
        {
            if (_code.Length < Length) _code += letter;
            Write();
        }

        private void Erase()
        {
            if (_code.Length > 0) _code = _code.Substring(0, _code.Length - 1);
            Write();
        }

        private void Write()
        {
            var padded = _code.PadRight(Length, '_');
            _shown.text = padded.Substring(0, Length / 2) + " " + padded.Substring(Length / 2);
            _enter.SetEnabled(_code.Length == Length);
        }

        private void OnKey(KeyDownEvent e)
        {
            if (e.keyCode == KeyCode.Backspace) Erase();
            else if (e.keyCode == KeyCode.V && e.actionKey)
            {
                _code = "";
                foreach (var letter in Read(GUIUtility.systemCopyBuffer).Take(Length)) Type(letter);
            }
            else if (!e.actionKey && Read(e.character.ToString()).Any()) Type(Read(e.character.ToString()).First());
            else return;
            // Some letters also move the choice, and Enter must not type the letter that is chosen.
            schedule.Execute(() => { if (_enter.enabledInHierarchy) _enter.Focus(); });
        }

        // People confuse these with digits.
        private static IEnumerable<char> Read(string typed) => typed.ToUpperInvariant().Select(c => c == 'O' ? '0' : c == 'I' || c == 'L' ? '1' : c).Where(c => Letters.IndexOf(c) >= 0);
    }
}
