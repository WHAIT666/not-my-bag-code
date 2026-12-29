using System;
using System.Collections.Generic;
using System.Linq;
using NotMyBag.Client;
using NotMyBag.Steam;
using NotMyBag.Text;
using NotMyBag.Voice;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace NotMyBag.UI
{
    /// <summary>Everything that a player can choose, in five lists. It is saved as it changes, and each line does what it says at once.</summary>
    public sealed class OptionsPage : Page
    {
        public enum List { Picture, Sound, Voice, Keys, Access }

        private const float Left = 564f, Width = 1296f, Top = 156f, Step = 96f, Control = 600f, KeyWidth = 420f, PadWidth = 320f, SwallowSeconds = 0.15f;

        private readonly Front _front;
        private readonly List _list;
        private readonly Dictionary<Act, Words> _keyOf = new Dictionary<Act, Words>(), _buttonOf = new Dictionary<Act, Words>();
        private readonly Meter _meter = new Meter(Control, 48f);
        private readonly bool _opens;
        private Act? _waiting;
        private float _quietUntil;
        private int _lines;
        private readonly Press _shout;
        private readonly Box _blocked;

        /// <param name="front">Null for a picture.</param>
        /// <param name="isBlocked">Only for a picture.</param>
        public OptionsPage(Front front, List list = List.Picture, bool isBlocked = false)
        {
            _front = front;
            _list = list;
            Title(Say.Of("opcoes.title"));
            var names = new[] { Say.Of("opcoes.picture"), Say.Of("opcoes.sound"), Say.Of("opcoes.voice"), Say.Of("opcoes.keys"), Say.Of("opcoes.access") };
            var row = 0;
            for (var i = 0; i < names.Length; i++)
            {
                var which = (List)i;
                if (which == List.Voice && !SteamSession.HasRooms) continue;
                var at = row++;
                Button(names[i], 60f, Top + at * Step, 480f, 84f, () => _front.Swap(() => new OptionsPage(_front, which), at), which == list ? Look.Green : (Color?)null);
            }
            Button(Say.Of("menu.back_one"), 60f, Top + 5.5f * Step, 480f, 84f, () => _front.Back());
            Add(Help.Box(true));

            var now = Settings.Now;
            switch (list)
            {
                case List.Picture:
                    Line(new Choice(Say.Of("opcoes.quality"), new[] { Say.Of("opcoes.low"), Say.Of("opcoes.medium"), Say.Of("opcoes.high") }, (int)now.Quality, i => Settings.Change(s => s.Quality = (PictureQuality)i), Control));
                    Line(new Switch(Say.Of("opcoes.full_screen"), now.FullScreen, Yes, No, on => Settings.Change(s => s.FullScreen = on)));
                    Line(Resolution(now));
                    Line(new Slide(Say.Of("opcoes.field_of_view"), 6, (now.FieldOfView - 60) / 5, i => $"{60 + i * 5}°", i => Settings.Change(s => s.FieldOfView = 60 + i * 5), Control));
                    break;
                case List.Sound:
                    Volume(Say.Of("opcoes.main_volume"), now.MainVolume, (s, v) => s.MainVolume = v);
                    Volume(Say.Of("opcoes.effects_volume"), now.EffectsVolume, (s, v) => s.EffectsVolume = v);
                    Volume(Say.Of("opcoes.train_volume"), now.TrainVolume, (s, v) => s.TrainVolume = v);
                    Volume(Say.Of("opcoes.music_volume"), now.MusicVolume, (s, v) => s.MusicVolume = v);
                    Volume(Say.Of("opcoes.voice_volume"), now.VoiceVolume, (s, v) => s.VoiceVolume = v);
                    break;
                case List.Voice:
                    Add(Choices.Microphone(Left, Next(), Width));
                    var heard = new Box(Look.Dusk).At(Left, Next(), Width, 84f);
                    (heard.style.justifyContent, heard.style.paddingLeft) = (Justify.SpaceBetween, 42f);
                    heard.Add(new Words(Say.Of("menu.say_something")));
                    heard.Add(_meter);
                    Add(heard);
                    Line(new Choice(Say.Of("opcoes.talk"), new[] { Say.Of("opcoes.talk_hold"), Say.Of("opcoes.talk_press"), Say.Of("opcoes.talk_open") }, (int)now.Talk, i => Settings.Change(s => s.Talk = (Talk)i), Control));
                    _shout = Button(Say.Of("sala.shout_title"), Left, Next(), Width, 84f, () => _front.Go(() => new ShoutPage(_front)), null, false, Letter.S);
                    Add(_blocked = new Box(Look.Dusk) { Rim = Look.Brass }.At(Left, Next(), Width, 132f).Column(new Words(Say.Of("menu.no_open"))));
                    Shown(_blocked, isBlocked);
                    break;
                case List.Keys: ListKeys(now); break;
                default:
                    Add(Choices.Language(Left, Next(), Width));
                    Add(Choices.Size(Left, Next(), Width));
                    Line(new Switch(Say.Of("opcoes.captions"), now.Captions, Yes, No, on => Settings.Change(s => s.Captions = on)));
                    Line(new Switch(Say.Of("opcoes.hints"), now.Hints, Yes, No, on => Settings.Change(s => s.Hints = on)));
                    Line(new Slide(Say.Of("opcoes.shake"), 10, now.ScreenShake / 10, i => $"{i * 10}%", i => Settings.Change(s => s.ScreenShake = i * 10), Control));
                    Line(new Switch(Say.Of("opcoes.fewer_flashes"), now.FewerFlashes, Yes, No, on => Settings.Change(s => s.FewerFlashes = on)));
                    break;
            }
            // In a room it is open already, and a check runs while somebody may be speaking near this PC.
            _opens = list == List.Voice && front != null && !Application.isBatchMode && LocalVoice.Current.Active == null;
            if (_opens) LocalVoice.Current.Open();
        }

        private static string Yes => Say.Of("geral.yes");
        private static string No => Say.Of("geral.no");

        private float Next() => Top + _lines++ * Step;
        private void Line(Box setting) => Add(setting.At(Left, Next(), Width, 84f));
        private void Volume(string name, int now, Action<SettingsFile, int> set) => Line(new Slide(name, 20, now / 5, i => $"{i * 5}%", i => Settings.Change(s => set(s, i * 5)), Control));

        private static Choice Resolution(SettingsFile now)
        {
            var sizes = Screen.resolutions.Select(r => (r.width, r.height)).Distinct().Where(r => r.width >= 1280 && r.height >= 720).ToList();
            var index = sizes.IndexOf((now.ScreenWidth, now.ScreenHeight)) + 1;
            return new Choice(Say.Of("opcoes.resolution"), sizes.Select(r => $"{r.width} × {r.height}").Prepend(Say.Of("opcoes.as_monitor")).ToArray(), index,
                i => Settings.Change(s => (s.ScreenWidth, s.ScreenHeight) = i == 0 ? (0, 0) : sizes[i - 1]), Control, false, false);
        }

        private void ListKeys(SettingsFile now)
        {
            var rows = new Rows(Left, Top, Width, 780f);
            rows.Row(new Slide(Say.Of("opcoes.sensitivity"), 19, Mathf.Clamp(Mathf.RoundToInt(now.Sensitivity * 10f) - 1, 0, 19), i => $"{(i + 1) * 10}%", i => Settings.Change(s => s.Sensitivity = (i + 1) / 10f), Control), 84f);
            rows.Row(new Switch(Say.Of("opcoes.invert"), now.InvertY, Yes, No, on => Settings.Change(s => s.InvertY = on)), 84f);
            rows.Row(new Switch(Say.Of("opcoes.run_toggles"), now.RunToggles, Yes, No, on => Settings.Change(s => s.RunToggles = on)), 84f);
            rows.Row(new Switch(Say.Of("opcoes.crouch_toggles"), now.CrouchToggles, Yes, No, on => Settings.Change(s => s.CrouchToggles = on)), 84f);
            var head = new Box(Look.Dusk);
            head.AddToClassList("setting");
            head.Add(new Words(""));
            Columns(head, new Words(Say.Of("opcoes.on_keyboard")), new Words(Say.Of("opcoes.on_pad")));
            rows.Row(head, 84f);
            foreach (var act in DefaultKeys.All.Keys.Where(a => DefaultKeys.All[a].Keys != ""))
            {
                var which = act;
                var row = new Press(Look.Dusk, () => Wait(which));
                row.AddToClassList("setting");
                row.Add(new Words(NameOf(act)));
                Columns(row, _keyOf[act] = new Words(KeyOf(act)), _buttonOf[act] = new Words(ButtonOf(act)));
                rows.Row(row, 84f);
            }
            rows.Row(new Press(Say.Of("opcoes.reset_keys"), Look.Dusk, () =>
            {
                Settings.Change(s => s.Keys.Clear());
                WriteKeys();
            }, Letter.S), 84f);
            Add(rows);
        }

        private static void Columns(Box row, Words key, Words pad)
        {
            (key.style.width, pad.style.width) = (KeyWidth, PadWidth);
            foreach (var words in new[] { key, pad })
            {
                words.style.unityTextAlign = TextAnchor.MiddleRight;
                row.Add(words);
            }
            row.Q<Words>().style.flexGrow = 1f;
        }

        // What only a controller does with a stick, or with the cross and one button.
        private static string ButtonOf(Act act)
        {
            switch (act)
            {
                case Act.Forward: case Act.Back: case Act.Left: case Act.Right: return Say.Of("opcoes.pad_stick");
                case Act.First: case Act.Second: case Act.Third: return Say.Of("opcoes.pad_cross");
                default: return DefaultKeys.All[act].Pad.StartsWith("<Gamepad>/dpad") ? $"{Say.Of("opcoes.pad_cross")} {Controls.ButtonOf(act)}" : Controls.ButtonOf(act);
            }
        }

        private static string KeyOf(Act act)
        {
            var path = DefaultKeys.KeyOf(act, Settings.Now.Keys);
            return InputControlPath.ToHumanReadableString(path, InputControlPath.HumanReadableStringOptions.OmitDevice, Keyboard.current);
        }

        private void WriteKeys()
        {
            foreach (var (act, words) in _keyOf) words.text = KeyOf(act);
            foreach (var (act, words) in _buttonOf) words.text = ButtonOf(act);
        }

        private void Wait(Act act)
        {
            _waiting = act;
            (_keyOf[act].text, _buttonOf[act].text) = (Say.Of("opcoes.press_a_key"), Say.Of("opcoes.b_gives_up"));
            Swallow();
        }

        // The same press also goes to the menu, which must not move or choose with it.
        private void Swallow() => _quietUntil = Time.unscaledTime + SwallowSeconds;
        private bool IsQuiet => _waiting != null || Time.unscaledTime < _quietUntil;

        /// <summary>True while the next key belongs to an action.</summary>
        public override bool HasKeys => IsQuiet;

        /// <summary>For the check.</summary>
        public bool IsWaiting => _waiting != null;

        public override void Tick()
        {
            if (_waiting is not { } act || Time.unscaledTime < _quietUntil) return;
            if (Controls.PadGivesUp)
            {
                _waiting = null;
                Swallow();
                WriteKeys();
                return;
            }
            if (Keyboard.current == null) return;
            var key = Keyboard.current.allKeys.FirstOrDefault(k => k != null && k.wasPressedThisFrame);
            if (key == null) return;
            _waiting = null;
            Swallow();
            // Esc always goes back, and the numbers belong to the vote and to the wheel.
            if (key.keyCode != Key.Escape || act == Act.Menu) Settings.Change(s => DefaultKeys.Give(act, "<Keyboard>/" + key.name, s.Keys));
            WriteKeys();
        }

        public override bool Back() => IsQuiet;

        public override void Refresh()
        {
            if (_list != List.Voice || LocalVoice.Current == null || _front == null) return;
            _meter.Value = Settings.Now.UsesMicrophone ? Meter.OfDb(LocalVoice.Current.Level) : 0f;
            _shout.SetEnabled(Settings.Now.UsesMicrophone);
            Shown(_blocked, Settings.Now.UsesMicrophone && LocalVoice.Current.IsBlocked);
        }

        public override void Closed()
        {
            if (_opens && !_front.Rooms.Room.IsIn) LocalVoice.Current.Close();
        }

        private static string NameOf(Act act)
        {
            switch (act)
            {
                case Act.Forward: return Say.Of("opcoes.act_forward");
                case Act.Back: return Say.Of("opcoes.act_back");
                case Act.Left: return Say.Of("opcoes.act_left");
                case Act.Right: return Say.Of("opcoes.act_right");
                case Act.Run: return Say.Of("opcoes.act_run");
                case Act.Crouch: return Say.Of("opcoes.act_crouch");
                case Act.Use: return Say.Of("opcoes.act_use");
                case Act.First: return Say.Of("opcoes.act_first");
                case Act.Second: return Say.Of("opcoes.act_second");
                case Act.Third: return Say.Of("opcoes.act_third");
                case Act.Put: return Say.Of("opcoes.act_put");
                case Act.Cover: return Say.Of("opcoes.act_cover");
                case Act.Give: return Say.Of("opcoes.act_give");
                case Act.Whistle: return Say.Of("opcoes.act_whistle");
                case Act.Knock: return Say.Of("opcoes.act_knock");
                case Act.Point: return Say.Of("opcoes.act_point");
                case Act.ShowHands: return Say.Of("opcoes.act_show_hands");
                case Act.Shrug: return Say.Of("opcoes.act_shrug");
                case Act.Wheel: return Say.Of("opcoes.act_wheel");
                case Act.Talk: return Say.Of("opcoes.act_talk");
                case Act.Ticket: return Say.Of("opcoes.act_ticket");
                default: return Say.Of("opcoes.act_menu");
            }
        }
    }
}
