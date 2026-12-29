using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NotMyBag.Audio;
using NotMyBag.Client;
using NotMyBag.Match;
using NotMyBag.Net;
using NotMyBag.Text;
using NotMyBag.Voice;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Scripting;
using UnityEngine.UIElements;
using Cursor = UnityEngine.Cursor;

namespace NotMyBag.UI
{
    /// <summary>Decides which screen is open: the menus outside a match, and what belongs to each moment inside one.</summary>
    [StartsWithGame, Preserve]
    public sealed class Front : MonoBehaviour
    {
        private const int PracticeStations = 3;
        private const float MenuSeconds = 0.1f, GameSeconds = 0.05f, JustOpened = 0.15f, DeniedSeconds = 1.5f, RoomNameSeconds = 2f, TrainingSeconds = 10f;

        private int _here;

        private enum Place { Nowhere, Menus, Lobby, Journey, Trial, Vote, Replay, End, Pause }

        private readonly Stack<Func<Page>> _pages = new Stack<Func<Page>>();
        private Stage _stage;
        private Place _place;
        private Page _page;
        private MenuPoster _poster, _veiled;
        private Veil _dim;
        private Session _session;
        private readonly JourneyState _journey = new JourneyState();
        private readonly TrialState _trial = new TrialState();
        private readonly ReplayState _replay = new ReplayState();
        private readonly WheelInput _wheel = new WheelInput();
        private bool _menus, _onlyMatch, _training, _ticket;
        private float _refreshAt, _openedAt;
        private int _trialNumber = -1, _nameShift;
        private readonly Hints _hints = new Hints();
        private string _coins = "";
        private bool _resumes;

        public static Front Current { get; private set; }
        public Rooms Rooms { get; private set; }
        public IHost Host { get; private set; }
        public Page Open => _page;
        public Stage Stage => _stage;

        // Boot adds the parts that have secrets or rooms before this one.
        private void Awake() => (Current, Rooms, Host, _session) = (this, GetComponent<Rooms>(), GetComponent<IHost>(), GetComponent<Session>());

        private void Start()
        {
            // Without a graphics card UI Toolkit fails as it draws words. A check, a tour or a set of photos chooses its own screens.
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            var args = Environment.GetCommandLineArgs();
            _onlyMatch = args.Contains("-tour") && !args.Contains("menu");
            if (!args.Any(a => a.StartsWith("-check") || a == "-photos" || a == "-demoMic")) { if (Opening.IsWanted) Opening.Play(Begin); else Begin(); }
        }

        /// <summary>Opens the screens.</summary>
        public void Begin()
        {
            _stage = Stage.Open();
            _stage.Cancelled += Cancel;
            _stage.IsQuiet = () => _page != null && _page.HasKeys;
            Say.Changed += Remake;
            Rooms.Changed += OnRooms;
            _menus = true;
        }

        private void OnDestroy()
        {
            Say.Changed -= Remake;
            Time.timeScale = 1f;
        }

        private void Cancel()
        {
            // The press that opened a page must not close it too.
            if (_page == null || Time.unscaledTime - _openedAt < JustOpened) return;
            SoundPlayer.Current?.Play("ui_back");
            if (!_page.Back()) Back();
        }

        /// <summary>Another page in the place of this one.</summary>
        /// <param name="chosen">What is chosen at first, among everything that can be.</param>
        public void Swap(Func<Page> page, int chosen)
        {
            _pages.Pop();
            _pages.Push(page);
            Show(page, chosen);
        }

        /// <summary>Out of the pause, one frame later: the same press would open it again.</summary>
        public void Resume() => _resumes = true;

        public bool IsPlaying => Walker.Mine != null;

        /// <summary>The pause of somebody who plays alone stops the train, the passengers and every clock.</summary>
        public bool IsStopped => _place == Place.Pause && Host.IsHosting && Walker.All.Count == 1;

        // In practice. A room has a way back to it.
        private bool IsAlone => Host.IsHosting && !Rooms.Room.IsIn && Walker.All.Count == 1;

        public void Go(Func<Page> page)
        {
            _pages.Push(page);
            if (_place != Place.Nowhere) Show(page);
        }

        public void Back()
        {
            if (_pages.Count < 2) return;
            _pages.Pop();
            if (_place != Place.Nowhere) Show(_pages.Peek());
        }

        /// <summary>A match against passengers of the game.</summary>
        public void Train()
        {
            if (_training) return;
            _training = true;
            _session.HostAlone();
            StartCoroutine(StartTraining());
        }

        private IEnumerator StartTraining()
        {
            // Nothing is on the screen until then, so it must not wait for ever.
            var end = Time.realtimeSinceStartup + TrainingSeconds;
            while (Walker.Mine == null || Walker.Mine.Seat < 0 || !Host.IsHosting)
            {
                if (Time.realtimeSinceStartup > end)
                {
                    _training = false;
                    Rooms.Leave(Say.Of("sala.badly_created"));
                    yield break;
                }
                yield return null;
            }
            // Long enough for everything to happen once.
            RoomLink.Current.ChooseMatch(PracticeStations, true);
            Host.StartMatch();
            while (PlayerLink.View.Phase == Phase.None) yield return null;
            _training = false;
        }

        // An invitation can arrive on any page.
        private void OnRooms()
        {
            if ((Rooms.Room.IsBusy || Rooms.Message != "") && _place == Place.Menus && !(_page is JoinPage) && !(_page is ErrorPage)) Go(() => new JoinPage(this));
        }

        private void Update()
        {
            if (!_menus) return;
            if (_resumes)
            {
                _resumes = false;
                Walker.HasMouse = true;
            }
            if (Controls.Pressed(Act.Menu))
            {
                if (GetComponent<MicTest.MicTest>() is { } test) Destroy(test);
                // Start, or whatever key the player chose for the menu. Esc comes by itself, and only the first of the two counts.
                else if (_place != Place.Nowhere && _place != Place.Journey && !(_page is JoinPage)) Cancel();
            }
            _page?.Tick();
            var place = Now();
            if (place != _place) Enter(place);
            if (place == Place.Menus && Settings.Trouble != SettingsTrouble.None)
            {
                var lost = Settings.Trouble == SettingsTrouble.Lost;
                Settings.Trouble = SettingsTrouble.None;
                Go(() => new ErrorPage(this, Say.Of(lost ? "opcoes.lost" : "opcoes.not_saved")));
            }
            Time.timeScale = IsStopped ? 0f : 1f;
            // Not while a microphone is measured.
            if (SoundPlayer.Current != null) SoundPlayer.Current.Music = Rooms.Silent ? null : place == Place.Menus ? "music_menu" : place == Place.Lobby ? "music_lobby" : null;
            HearTheDoor(place);
            if (place == Place.Journey && Controls.Pressed(Act.Ticket)) _ticket = !_ticket;
            StepHints(place);
            _wheel.Step((place == Place.Journey && PlayerLink.View.Phase != Phase.Boarding) || (place == Place.Trial && PlayerLink.View.Stage == Match.Stage.Discussion), Plays ? Walker.Mine.Seat : PlayerView.None);
            if (place == Place.Trial && !Controls.Taken) SayPhrase();
            if (_page == null || Time.unscaledTime < _refreshAt) return;
            _refreshAt = Time.unscaledTime + (_place == Place.Journey || _place == Place.Trial || _place == Place.Vote || _place == Place.Replay ? GameSeconds : MenuSeconds);
            _page.Refresh();
        }

        private Place Now()
        {
            if (_training || GetComponent<MicTest.MicTest>() != null) return Place.Nowhere;
            var phase = PlayerLink.View.Phase;
            if (Walker.Mine != null && Walker.HasMouse && (phase == Phase.Boarding || phase == Phase.Journey || phase == Phase.Free)) return Place.Journey;
            if (Walker.Mine != null && phase == Phase.Final) return Place.End;
            if (Walker.Mine != null && Walker.HasMouse && phase == Phase.Braked)
            {
                var stage = PlayerLink.View.Stage;
                return stage == Match.Stage.Voting || stage == Match.Stage.Guessing ? Place.Vote : stage == Match.Stage.Replay || stage == Match.Stage.Over ? Place.Replay : Place.Trial;
            }
            if (_onlyMatch) return Place.Nowhere;
            if (Walker.Mine == null) return Place.Menus;
            return Walker.Mine.Seat < 0 ? Place.Nowhere : phase == Phase.None ? Place.Lobby : Place.Pause;
        }

        private void Enter(Place place)
        {
            // The mouse chooses people, and nobody looks around then.
            if (place == Place.Vote || place == Place.End) (Cursor.lockState, Cursor.visible) = (CursorLockMode.None, true);
            else if (_place == Place.Vote || _place == Place.End) Walker.HasMouse = Walker.HasMouse;
            var isNew = _place == Place.Nowhere || _place == Place.Menus || _place == Place.Lobby;
            _place = place;
            _pages.Clear();
            if (place == Place.Nowhere)
            {
                Close();
                return;
            }
            if (place == Place.Journey)
            {
                _ticket = false;
                _pages.Push(() => new JourneyPage(Journey, _wheel.Choose));
            }
            else if (place == Place.Pause && isNew && !Plays) _pages.Push(() => new JoinedPage(this, WhyNot));
            else if (place == Place.Pause) _pages.Push(() => new PausePage(this));
            else if (place == Place.Replay) _pages.Push(() => new ReplayPage(Replay));
            else if (place == Place.End) _pages.Push(() => new EndPage(End(), () => Host.StartMatch(), LeaveEnd));
            else if (place == Place.Trial || place == Place.Vote) _pages.Push(() => new TrialPage(Trial, place == Place.Vote, TrialView.Vote, _wheel.Choose));
            else if (place == Place.Lobby)
            {
                Walker.HasMouse = false;
                _pages.Push(() => new LobbyPage(this, Lobby));
            }
            else
            {
                _pages.Push(() => new MenuPage(this));
                var coins = _coins;
                _coins = "";
                if (Rooms.Message != "") _pages.Push(() => new ErrorPage(this, Rooms.Message, coins == "" ? "" : Say.Of("pausa.coins", ("list", coins))));
                if (Settings.IsNew) _pages.Push(() => new FirstTimePage(this));
            }
            // A vote starts with nobody chosen, so that a key of the discussion never votes.
            Show(_pages.Peek(), place == Place.Vote ? -1 : 0);
        }

        // Somebody came into the room, or left it, also in the middle of a match.
        private void HearTheDoor(Place place)
        {
            var here = Walker.Mine == null ? 0 : RoomLink.Now.People.Count(p => p.IsHere);
            if (_here > 0 && here > _here && place == Place.Lobby) SoundPlayer.Current?.Play("room_join");
            if (_here > 0 && here > 0 && here < _here) SoundPlayer.Current?.Play("room_leave");
            _here = here;
        }

        private void LeaveEnd()
        {
            if (IsAlone) Rooms.Leave();
            else if (Host.IsHosting) Host.BackToRoom();
            else Go(() => new ConfirmPage(this, Say.Of("fim.leave_sure"), Say.Of("sala.leave"), () => Rooms.Leave()));
        }

        /// <summary>This person has an item in this station.</summary>
        private static bool Plays => Walker.Mine != null && PlayerLink.View.MyItem != PlayerView.None;
        private static string WhyNot => Say.Of(Walker.Mine.Seat >= Limits.MaxSeats ? "sala.watching" : PlayerLink.View.Station >= PlayerLink.View.Stations ? "pausa.joined_last" : "pausa.joined");
        private static string News => Moments.Current.Gone is var seat && seat >= 0 ? Say.Of("viagem.left", ("person", Page.Short(Names.Of(seat)))) : "";

        private LobbyState Lobby() => new LobbyState { Choices = RoomLink.Now, NameOf = Names.Of, Me = Walker.Mine == null ? 0 : Walker.Mine.Seat, HowToTalk = Rooms.HowToTalk, IsBlocked = LocalVoice.Current.IsBlocked, IsHost = Host.IsHosting, CanInvite = Rooms.Room.IsIn, Code = Rooms.Room.Code };

        private JourneyState Journey()
        {
            var (s, hands, moments, me, voice) = (_journey, Hands.Current, Moments.Current, Walker.Mine, LocalVoice.Current);
            s.View = PlayerLink.View;
            if (me == null) return s;
            (s.Rules, s.NameOf, s.Me, s.Room) = (RoomLink.Now.Rules, Names.Of, me.Seat, me.Room);
            (s.Aimed, s.Near, s.Chosen) = (hands.Aimed, hands.Near, hands.Chosen);
            (s.BoardingLeft, s.NoticeLeft, s.Opened, s.Offered, s.WaitingFor, s.WasRefused) = (moments.Left, moments.Left, moments.Opened, moments.Offered, moments.WaitingFor, moments.WasRefused);
            s.Served = s.View.MyRing >= 0 && s.View.MyRing < s.View.Rings.Count ? moments.Served(s.View.Rings[s.View.MyRing].Kind) : 0f;
            s.WasDenied = Time.unscaledTime - PlayerLink.RefusedAt < DeniedSeconds;
            (s.ShowsRoom, s.ShowsTicket) = (moments.InRoom < RoomNameSeconds, _ticket);
            s.Microphone = voice.Active == null ? MicrophoneNow.None : voice.Muted ? MicrophoneNow.On : MicrophoneNow.Sending;
            (s.ShowsCaptions, s.Wheel) = (Settings.Now.Captions, _wheel.State);
            s.Lines.Clear();
            s.Lines.AddRange(moments.Said);
            s.News = News;
            s.Hint = Plays ? Words(_hints.Now) : s.View.Phase == Phase.Journey ? WhyNot : "";
            // For whoever is still here if the host leaves: nobody else would show them.
            if (s.View.Phase == Phase.Boarding && s.View.Totals.Count > 0)
                _coins = string.Join(", ", Enumerable.Range(0, s.View.Bags.Count).Where(p => s.View.Bags[p].Room >= 0).Select(p => $"{Page.Short(Names.Who(p))} {JourneyPage.Signed(s.View.Totals[p])}"));
            s.Noises.Clear();
            foreach (var sound in ItemView.Current.Heard) s.Noises.Add((sound.Kind, OnStage(new Vector3(sound.X / 10f, 1.9f, sound.Z / 10f))));
            return s;
        }

        // Its time only runs while nothing else has its place.
        private void StepHints(Place place)
        {
            if (Walker.Mine == null || PlayerLink.View.Phase == Phase.None) return;
            var (view, moments, me) = (PlayerLink.View, Moments.Current, Walker.Mine.Seat);
            var canRead = Settings.Now.Hints && ((place == Place.Journey && !view.IsBagOpen) || place == Place.Trial) && (view.Phase == Phase.Boarding || (!(Settings.Now.Captions && moments.Said.Any()) && moments.Gone < 0));
            _hints.Step(view, me, Time.unscaledDeltaTime, canRead, Rooms.IsHeard || moments.Said.Any(l => l.Who == me));
        }

        private string Words(Hint hint)
        {
            if (!Settings.Now.Hints) return "";
            switch (hint)
            {
                case Hint.None: return "";
                case Hint.Goal: return Say.Of("viagem.goal");
                case Hint.Hide: return Say.Of("viagem.hint_hide");
                case Hint.Carry: return Say.Of("viagem.hint_carry");
                case Hint.Notice: return Say.Of("viagem.hint_notice", ("seconds", Moments.Current.Left));
                case Hint.Ask: return Say.Of("julgamento.hint_ask");
                case Hint.Bell: return Say.Of("viagem.hint_bell");
                case Hint.Noise: return Say.Of("viagem.hint_noise", ("points", RoomLink.Now.Rules.NoisePointsPerPlayer));
                case Hint.Dark: return Say.Of("viagem.hint_dark");
                case Hint.Brake: return Say.Of("viagem.hint_brake");
                case Hint.Sealed: return Say.Of("viagem.hint_sealed");
                case Hint.Dirty: return Say.Of("viagem.hint_dirty");
                case Hint.Tray: return Say.Of("viagem.hint_tray");
                default: return Rooms.HowToTalk;
            }
        }

        private TrialState Trial()
        {
            var (s, moments, me) = (_trial, Moments.Current, Walker.Mine);
            s.View = PlayerLink.View;
            if (me == null) return s;
            (s.NameOf, s.Me, s.Left, s.InStage, s.SinceVerdict) = (Names.Of, me.Seat, moments.Left, moments.InStage, moments.SinceVerdict);
            (s.InspectionMs, s.CanSkip, s.ShowsCaptions, s.Wheel) = (RoomLink.Now.Rules.InspectionMs, TrialView.Current.CanSkip, Settings.Now.Captions, _wheel.State);
            s.Lines.Clear();
            s.Lines.AddRange(moments.Said);
            (s.Hint, s.News, s.Watches) = (Words(_hints.Now), News, Plays ? "" : WhyNot);
            var seats = TrialView.Seats();
            if (seats.Count > 1) s.Apart = OnStage(TrialView.Seated(seats[1]), false).x - OnStage(TrialView.Seated(seats[0]), false).x;
            s.Phrases.Clear();
            if (s.View.TrialKind < 0 || !Plays) return s;
            if (_trialNumber != s.View.Trial) (_trialNumber, _nameShift) = (s.View.Trial, 0);
            var others = seats.Where(p => p != me.Seat).ToList();
            foreach (var said in moments.Witness.Three(s.View, me.Seat))
                s.Phrases.Add(said.About < 0 ? said : said.With(others[((others.IndexOf(said.About) + _nameShift) % others.Count + others.Count) % others.Count]));
            return s;
        }

        private ReplayState Replay()
        {
            var (s, me) = (_replay, Walker.Mine);
            s.View = PlayerLink.View;
            if (me != null) (s.Rules, s.NameOf, s.Me, s.InStage, s.CanSkip) = (RoomLink.Now.Rules, Names.Of, me.Seat, Moments.Current.InStage, TrialView.Current.CanSkip);
            return s;
        }

        private EndState End()
        {
            var host = Array.FindIndex(RoomLink.Now.People, p => p.IsHere);
            return new EndState { View = PlayerLink.View, NameOf = Names.Of, Me = Walker.Mine.Seat, IsHost = Host.IsHosting, IsAlone = IsAlone, Host = Names.Of(host) };
        }

        private void SayPhrase()
        {
            if (!Application.isFocused && !Application.isBatchMode) return;
            if (Controls.Pressed(Act.Right, Act.Next)) _nameShift++;
            if (Controls.Pressed(Act.Left, Act.Before)) _nameShift--;
            if (PlayerLink.View.Stage != Match.Stage.Discussion) return;
            var phrases = Trial().Phrases;
            for (var i = 0; i < phrases.Count; i++)
            {
                var (keys, pad) = TrialPage.KeyOf(i);
                if (Controls.Pressed(keys, pad)) PlayerLink.Mine.Request(Ask.Say, phrases[i].Packed);
            }
        }

        /// <summary>Where a place in the world is on the 1920 x 1080 of the screens, or the edge on that side.</summary>
        private static Vector2 OnStage(Vector3 place, bool clamped = true)
        {
            var at = Camera.main.WorldToViewportPoint(place);
            if (at.z < 0f) (at.x, at.y) = (at.x < 0.5f ? 1f : 0f, 0.5f);
            var on = OnStage((Vector2)at);
            return clamped ? new Vector2(Mathf.Clamp(on.x, 210f, Stage.Width - 210f), Mathf.Clamp(on.y, 345f, 540f)) : on;
        }

        /// <param name="viewport">From the camera, from 0 to 1.</param>
        public static Vector2 OnStage(Vector2 viewport)
        {
            var height = Mathf.Max(Stage.Height, Stage.Width / Camera.main.aspect);
            var width = height * Camera.main.aspect;
            return new Vector2(viewport.x * width - (width - Stage.Width) / 2f, (1f - viewport.y) * height);
        }

        private void Show(Func<Page> make, int chosen = 0)
        {
            _page?.Closed();
            _page = make();
            _openedAt = Time.unscaledTime;
            _stage.Show(_page, _place == Place.Pause ? _dim ??= new Veil() : _place == Place.Journey || _place == Place.Trial || _place == Place.Vote || _place == Place.Replay ? null : _page.HasClearPicture ? _poster ??= new MenuPoster() : _veiled ??= new MenuPoster(true), chosen);
            _page.Refresh();
        }

        private void Close()
        {
            _page?.Closed();
            _page = null;
            _stage.Clear();
        }

        // The same page in another language, with the same thing chosen.
        private void Remake()
        {
            if (_page != null) Show(_pages.Peek(), _stage.ChosenIndex);
        }
    }
}
