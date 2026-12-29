using System;
using System.Linq;
using NotMyBag.Client;
using NotMyBag.Match;
using NotMyBag.Net;
using NotMyBag.Text;
using NotMyBag.Voice;
using UnityEngine;
using UnityEngine.UIElements;

namespace NotMyBag.UI
{
    /// <summary>What a room shows, for the page and for its pictures.</summary>
    public sealed class LobbyState
    {
        public RoomChoices Choices;
        public Func<int, string> NameOf;
        public int Me;
        public bool IsHost, CanInvite;
        /// <summary>Empty between windows of the same PC.</summary>
        public string Code = "";
        /// <summary>The keys of the voice and of the phrases.</summary>
        public string HowToTalk = "";
        /// <summary>The microphone gives no sound.</summary>
        public bool IsBlocked;
    }

    /// <summary>The room before a match: who is here and ready, the code, and how the match will be.</summary>
    public sealed class LobbyPage : Page
    {
        private sealed class Line
        {
            public Box Person;
            public Press Invite;
            public Words Name, State;
        }

        private readonly Front _front;
        private readonly Func<LobbyState> _state;
        private readonly Line[] _lines = new Line[RoomChoices.Seats];
        private readonly ColourChoice _colour;
        private readonly Choice _character, _stations;
        private readonly Switch _service;
        private readonly Press _ready, _start, _shout;
        private readonly Words _missing, _note;

        /// <param name="front">Null for a picture.</param>
        public LobbyPage(Front front, Func<LobbyState> state)
        {
            _front = front;
            _state = state;
            var now = state();
            var me = Mathf.Clamp(now.Me, 0, RoomChoices.Seats - 1);
            var host = Enumerable.Range(0, RoomChoices.Seats).FirstOrDefault(s => now.Choices.People[s].IsHere);
            // The first thing to press, whoever this is.
            _ready = Button("", 60f, 828f, 720f, 96f, () => RoomLink.Current.Choose(ready: !_state().Choices.People[me].IsReady), Look.Green, true);
            Title(Say.Of("sala.title", ("person", now.NameOf(host))));
            for (var seat = 0; seat < _lines.Length; seat++) _lines[seat] = AddLine(seat);

            if (now.Code != "")
            {
                Add(new Box(Look.Dusk).At(1164f, 48f, 696f, 108f).Column(new Words(now.Code.Replace('-', ' '), Letter.XL, false, "code")));
                Press copy = null;
                copy = Button(Say.Of("sala.copy"), 1164f, 168f, 342f, 84f, () =>
                {
                    GUIUtility.systemCopyBuffer = _state().Code;
                    copy.Q<Words>().text = Say.Of("sala.copied");
                    Audio.SoundPlayer.Current?.Play("ui_copied");
                }, null, false, Letter.S);
                Button(Say.Of("sala.invite_short"), 1518f, 168f, 342f, 84f, Invite, null, false, Letter.S).SetEnabled(now.CanInvite);
            }
            _character = new Choice(Say.Of("sala.character"), new[] { Say.Of("sala.widow"), Say.Of("sala.salesman"), Say.Of("sala.conductor"), Say.Of("sala.nurse") }, now.Choices.People[me].Character,
                i => RoomLink.Current.Choose(character: i), 624f);
            Add(_character.Stacked().At(1164f, 276f, 696f, 132f));
            _colour = new ColourChoice(Say.Of("sala.colour"), me, () => _state().Choices, c => RoomLink.Current.Choose(colour: c));
            Add(_colour.At(1164f, 420f, 696f, 108f));
            _stations = new Choice(Say.Of("sala.stations"), new[] { "3", "5" }, now.Choices.Rules.Stations <= 3 ? 0 : 1, _ => ChooseMatch(), 240f);
            Add(_stations.At(1164f, 540f, 696f, 84f));
            _service = new Switch(Say.Of("sala.service"), now.Choices.HasService, Say.Of("geral.yes"), Say.Of("geral.no"), _ => ChooseMatch(), 204f);
            Add(_service.At(1164f, 636f, 696f, 84f));
            _stations.SetEnabled(now.IsHost);
            _service.SetEnabled(now.IsHost);

            Button(Say.Of("sala.leave_short"), 792f, 828f, 348f, 96f, () => Back(), null, true);
            _missing = new Words("");
            _start = new Press(Look.Green, () => _front.Host.StartMatch());
            _start.Column(new Words(Say.Of("sala.start"), Letter.M), _missing);
            Add(_start.At(1164f, 828f, 696f, 204f, true));
            _note = Note(60f, 696f, 1080f, 120f);
            _shout = Button("", 60f, 936f, 1080f, 96f, () => _front.Go(() => new ShoutPage(_front)), null, true, Letter.S);
            Refresh();
        }

        private Line AddLine(int seat)
        {
            var line = new Line { Person = new Box(Look.Dusk), Invite = new Press(Look.Dusk, Invite), Name = new Words("", Letter.M, true), State = new Words("") };
            line.Person.With(new Mark(seat, 72f)).Column(line.Name).Add(line.State);
            line.Invite.Add(new Words(Say.Of("sala.invite_short"), Letter.M));
            Add(line.Person.At(60f, 144f + seat * 92f, 1080f, 84f));
            Add(line.Invite.At(60f, 144f + seat * 92f, 1080f, 84f));
            return line;
        }

        public override void Refresh()
        {
            var now = _state();
            for (var seat = 0; seat < _lines.Length; seat++)
            {
                var (line, person) = (_lines[seat], now.Choices.People[seat]);
                Shown(line.Invite, !person.IsHere && now.CanInvite);
                Shown(line.Person, person.IsHere || !now.CanInvite);
                line.Name.text = person.IsHere ? now.NameOf(seat) : Say.Of("sala.free");
                line.State.text = !person.IsHere ? "" : Say.Of(person.IsReady ? "sala.ready" : "sala.choosing");
                line.Person.Q<Mark>().MarkDirtyRepaint();
            }
            _colour.Redraw();
            var me = now.Me >= 0 && now.Me < RoomChoices.Seats && now.Choices.People[now.Me].IsReady;
            _ready.Q<Words>().text = Say.Of(me ? "sala.not_ready" : "sala.i_am_ready");
            if (!now.IsHost)
            {
                _stations.Show(now.Choices.Rules.Stations <= 3 ? 0 : 1);
                _service.Show(now.Choices.HasService);
            }
            var here = now.Choices.People.Count(p => p.IsHere);
            var missing = now.Choices.NotReady(now.IsHost ? now.Me : -1);
            _missing.text = !now.IsHost ? Say.Of("sala.wait_host") : missing > 0 ? Say.Of("sala.missing", ("people", missing))
                : here < now.Choices.Rules.FewestPlayers ? Say.Of("sala.with_passengers") : Say.Of("sala.all_ready");
            _start.SetEnabled(now.IsHost && missing == 0);
            // One more than those who play.
            var watches = now.Me >= RoomChoices.Seats;
            _ready.SetEnabled(!watches);
            _note.text = watches ? Say.Of("sala.watching") : now.IsBlocked && Settings.Now.UsesMicrophone ? Say.Of("sala.microphone_busy") : now.HowToTalk;
            var voice = LocalVoice.Current;
            var hears = Settings.Now.UsesMicrophone && (voice == null || voice.Active != null);
            _shout.SetEnabled(hears);
            _shout.Q<Words>().text = !hears ? Say.Of("sala.no_microphone") : voice != null && voice.IsCalibrated ? Say.Of("sala.shout_again") : Say.Of("sala.shout_first", ("key", Controls.NameOf(Act.Wheel)));
        }

        public override bool Back()
        {
            if (!_state().IsHost || _state().Choices.People.Count(p => p.IsHere) < 2) _front.Rooms.Leave();
            else _front.Go(() => new ConfirmPage(_front, Say.Of("sala.leave_sure"), Say.Of("sala.leave"), () => _front.Rooms.Leave()));
            return true;
        }

        private void Invite() => _front.Go(() => new InvitePage(_front));
        private void ChooseMatch() => RoomLink.Current.ChooseMatch(_stations.Index == 0 ? 3 : 5, _service.On);
    }

    /// <summary>One of the six colours. Those of other people are crossed, and cannot be chosen.</summary>
    public sealed class ColourChoice : Setting
    {
        private const float Mark = 72f, Gap = 9f;

        private readonly int _me;
        private readonly Func<RoomChoices> _choices;
        private readonly Action<int> _chosen;

        public ColourChoice(string name, int me, Func<RoomChoices> choices, Action<int> chosen) : base(name, "", 6 * Mark + 5 * Gap, 0f, 0f)
        {
            (_me, _choices, _chosen) = (me, choices, chosen);
            Control.style.height = Mark + 12f;
            Control.RegisterCallback<ClickEvent>(e =>
            {
                var colour = Mathf.FloorToInt(e.localPosition.x / (Mark + Gap));
                if (IsFree(colour)) _chosen(colour);
                e.StopPropagation();
            });
        }

        public void Redraw() => Control.MarkDirtyRepaint();

        private bool IsFree(int colour) => _choices().People.Where((p, seat) => seat != _me && p.IsHere).All(p => p.Colour != colour);

        protected override void Turn(int way)
        {
            var colour = _choices().People[_me].Colour;
            for (var i = 1; i < 6; i++)
                if (IsFree((colour + way * i + 6) % 6))
                {
                    _chosen((colour + way * i + 6) % 6);
                    return;
                }
        }

        protected override void PaintControl(Painter2D pen, Rect r)
        {
            for (var colour = 0; colour < 6; colour++)
            {
                var place = new Rect(colour * (Mark + Gap), 3f, Mark, Mark);
                Draw.Mark(pen, place, colour, !IsFree(colour));
                if (_choices().People[_me].Colour == colour) Draw.Line(pen, Look.Cream, 6f, new Vector2(place.x + 6f, r.height - 1f), new Vector2(place.xMax - 6f, r.height - 1f));
            }
        }
    }

    /// <summary>Friends who are online, to call into the room.</summary>
    public sealed class InvitePage : Page
    {
        private const float RefreshSeconds = 2f;

        private readonly Front _front;
        private readonly Words _note;
        private Rows _rows;
        private string _shown;
        private float _next;

        /// <param name="names">Only for a picture.</param>
        public InvitePage(Front front, string[] names = null)
        {
            _front = front;
            Title(Say.Of("sala.invite_title"));
            _note = Note(1164f, 144f, 696f, 336f, Say.Of("sala.invite"));
            Button(Say.Of("menu.back_one"), 1164f, 492f, 696f, 96f, () => front.Back());
            Add(Help.Box(true));
            if (names != null) Fill(names, _ => false, _ => { });
        }

        public override void Refresh()
        {
            if (_front == null || Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + RefreshSeconds;
            var friends = _front.Rooms.Room.FriendsToInvite();
            var names = friends.Select(f => f.Name).ToArray();
            var now = string.Join("\n", names) + friends.Count(f => _front.Rooms.WasInvited(f));
            // Making the list again would lose the place in it.
            if (now == _shown) return;
            _shown = now;
            Fill(names, i => _front.Rooms.WasInvited(friends[i]), i =>
            {
                _front.Rooms.Invite(friends[i]);
                _next = 0f;
            });
            if (names.Length == 0) _note.text = Say.Of("sala.nobody_online");
        }

        private void Fill(string[] names, Func<int, bool> invited, Action<int> invite)
        {
            _rows?.RemoveFromHierarchy();
            _rows = new Rows(60f, 144f, 1080f, 744f);
            for (var i = 0; i < names.Length; i++)
            {
                var which = i;
                var row = new Press(Look.Dusk, () => invite(which));
                row.Column(new Words(PersonName.Clean(names[i]), Letter.M, true));
                if (invited(i)) row.Add(new Words(Say.Of("sala.invited_short")));
                _rows.Row(row, 96f);
            }
            Insert(0, _rows);
        }
    }

    /// <summary>Asks before something that cannot be taken back.</summary>
    public sealed class ConfirmPage : Page
    {
        public ConfirmPage(Front front, string question, string yes, Action act)
        {
            Note(480f, 324f, 960f, 192f, question);
            Button(Say.Of("menu.back_one"), 480f, 528f, 474f, 96f, () => front.Back());
            Button(yes, 966f, 528f, 474f, 96f, act, Look.Green);
        }
    }

    /// <summary>Something went wrong, in words, with one way out.</summary>
    public sealed class ErrorPage : Page
    {
        /// <param name="more">The coins so far, when a match ended with nobody to show them.</param>
        public ErrorPage(Front front, string what, string more = "")
        {
            Note(480f, 324f, 960f, 240f, what);
            if (front != null) Audio.SoundPlayer.Current?.Play("ui_error");
            if (more != "") Note(480f, 684f, 960f, 240f, more);
            Button(Say.Of("geral.understood"), 480f, 576f, 960f, 96f, () => front.Back());
        }
    }
}
