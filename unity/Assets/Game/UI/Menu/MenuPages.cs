using System;
using System.Linq;
using NotMyBag.Client;
using NotMyBag.Net;
using NotMyBag.Steam;
using NotMyBag.Text;
using NotMyBag.Voice;
using UnityEngine;
using UnityEngine.UIElements;

namespace NotMyBag.UI
{
    /// <summary>What the game asks once, before the first menu.</summary>
    public sealed class FirstTimePage : Page
    {
        private readonly Meter _meter = new Meter(480f, 48f);
        // A check runs while somebody else may be speaking near this PC.
        private readonly bool _opens;
        private readonly Words _note;

        /// <param name="front">Null for a picture.</param>
        /// <param name="isBlocked">Only for a picture.</param>
        public FirstTimePage(Front front, bool isBlocked = false)
        {
            void GoOn()
            {
                Settings.Change(_ => { });
                front.Back();
            }
            Title(Say.Of("menu.welcome"));
            Add(Choices.Language(60f, 180f, 1080f));
            if (!SteamSession.HasRooms)
            {
                // Nobody else is there to hear anything, so nothing is asked about a microphone and none is opened.
                Add(Choices.Size(60f, 276f, 1080f));
                _note = Note(60f, 396f, 1080f, 192f, Say.Of("menu.solo_note"));
                Button(Say.Of("menu.go_on"), 60f, 828f, 660f, 96f, GoOn, Look.Green, true);
                return;
            }
            Add(Choices.Microphone(60f, 276f, 1080f));
            var heard = new Box(Look.Dusk).At(60f, 372f, 1080f, 84f);
            (heard.style.justifyContent, heard.style.paddingLeft) = (Justify.SpaceBetween, 42f);
            heard.Add(new Words(Say.Of("menu.say_something")));
            heard.Add(_meter);
            Add(heard);
            Add(Choices.Size(60f, 468f, 1080f));
            _note = Note(60f, 588f, 1080f, 192f, Say.Of(isBlocked ? "menu.no_open" : "menu.voice_note"));
            Button(Say.Of("menu.go_on"), 60f, 828f, 660f, 96f, GoOn, Look.Green, true);
            _opens = front != null && !Application.isBatchMode;
            if (_opens) LocalVoice.Current.Open();
        }

        public override void Closed()
        {
            if (_opens) LocalVoice.Current.Close();
        }

        public override void Refresh()
        {
            if (!SteamSession.HasRooms) return;
            _meter.Value = Settings.Now.UsesMicrophone && LocalVoice.Current != null ? Meter.OfDb(LocalVoice.Current.Level) : 0f;
            _note.text = Say.Of(Settings.Now.UsesMicrophone && LocalVoice.Current.IsBlocked ? "menu.no_open" : "menu.voice_note");
        }

        // The first page cannot be left without an answer.
        public override bool Back() => true;
    }

    public sealed class MenuPage : Page
    {
        public override bool HasClearPicture => true;

        private readonly Front _front;
        private readonly Press _invitation;
        private readonly Words _friend;

        /// <param name="front">Null for a picture.</param>
        /// <param name="invitedBy">Only for a picture.</param>
        public MenuPage(Front front, string invitedBy = null)
        {
            _front = front;
            var title = new Box(Color.clear) { Line = Color.clear }.At(60f, 24f, 1080f, 162f);
            title.style.paddingLeft = 0f;
            title.Add(new Words("NOT MY BAG", Letter.XL, false, "title"));
            Add(title);
            var rule = new Drawing(660f, 12f, (pen, r) =>
            {
                Draw.Line(pen, Look.Brass, 6f, new Vector2(0f, 3f), new Vector2(r.width, 3f));
                Draw.Line(pen, Look.Brass, 2f, new Vector2(0f, 11f), new Vector2(r.width, 11f));
            });
            rule.style.position = Position.Absolute;
            (rule.style.left, rule.style.top) = (60f, 186f);
            Add(rule);

            // The first that can be chosen, so that a friend's invitation takes one press.
            _friend = new Words(invitedBy == null ? "" : Say.Of("menu.invited", ("person", invitedBy)), Letter.S, true);
            _invitation = new Press(Look.Green, () => _front.Rooms.Room.Accept());
            _invitation.Column(_friend, new Words(Say.Of("menu.enter_room"), Letter.M));
            Add(_invitation.At(1140f, 60f, 720f, 168f));
            Shown(_invitation, invitedBy != null);

            var top = 276f;
            void Next(string text, Action pressed)
            {
                Button(text, 60f, top, 660f, 96f, pressed);
                top += 108f;
            }
            if (SteamSession.HasRooms) Next(Say.Of("menu.friends"), () => _front.Go(() => new JoinPage(_front)));
            Next(Say.Of("menu.train"), () => _front.Train());
            Next(Say.Of("opcoes.title"), () => _front.Go(() => new OptionsPage(_front)));
            Next(Say.Of("creditos.title"), () => _front.Go(() => new CreditsPage(_front)));
            Next(Say.Of("menu.quit"), Application.Quit);
            Add(Help.Box(false));
            var version = new Box(Look.Dusk).At(1380f, 960f, 480f, 72f, true);
            version.style.justifyContent = Justify.FlexEnd;
            version.Add(new Words(Application.version));
            Add(version);
        }

        public override void Refresh()
        {
            if (_front == null) return;
            var by = _front.Rooms.Room.InvitedBy;
            if (by is { } friend) _friend.text = Say.Of("menu.invited", ("person", PersonName.Clean(friend.Name)));
            Shown(_invitation, by != null);
        }
    }

    /// <summary>Settings that more than one page asks for.</summary>
    public static class Choices
    {
        private const float Control = 600f;

        private static readonly string[] LanguageNames = { "English", "Português (Portugal)", "Português (Brasil)" };

        public static Box Language(float x, float y, float width) => new Choice(Say.Of("menu.language"), LanguageNames, Say.Languages.ToList().IndexOf(Say.Language),
            i => Settings.Change(s => s.Language = Say.Languages[i]), Control).At(x, y, width, 84f);

        public static Box Size(float x, float y, float width) => new Choice(Say.Of("menu.text_size"), new[] { Say.Of("menu.text_normal"), Say.Of("menu.text_large"), Say.Of("menu.text_huge") }, (int)Settings.Now.TextSize,
            i => Settings.Change(s => s.TextSize = (TextSize)i), Control).At(x, y, width, 84f);

        public static Box Microphone(float x, float y, float width)
        {
            var found = UnityEngine.Microphone.devices;
            var index = !Settings.Now.UsesMicrophone || found.Length == 0 ? found.Length : Math.Max(0, Array.IndexOf(found, Settings.Now.Microphone));
            return new Choice(Say.Of("menu.my_microphone"), found.Append(Say.Of("menu.no_microphone")).ToArray(), index, i => Settings.Change(s =>
            {
                s.UsesMicrophone = i < found.Length;
                if (i < found.Length) s.Microphone = found[i];
            }), Control, true).At(x, y, width, 84f);
        }
    }

    /// <summary>The line at the bottom that says how to choose and go back, for the device in use.</summary>
    public static class Help
    {
        public static Box Box(bool canGoBack)
        {
            var words = new Words("");
            var box = new Box(Look.Dusk).At(60f, 960f, 660f, 72f, true);
            box.Add(words);
            void Write() => words.text = Controls.UsesPad ? Say.Of(canGoBack ? "menu.help_pad" : "menu.help_pad_first") : Say.Of(canGoBack ? "menu.help_keys" : "menu.help_keys_first");
            Write();
            box.schedule.Execute(Write).Every(250);
            return box;
        }
    }
}
