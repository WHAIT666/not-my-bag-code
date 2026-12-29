using System;
using System.Linq;
using NotMyBag.Client;
using NotMyBag.Match;
using NotMyBag.Net;
using NotMyBag.Rules;
using NotMyBag.Text;
using UnityEngine;
using UnityEngine.UIElements;

namespace NotMyBag.UI
{
    /// <summary>Screens to look at and to test the pieces with. Their words are written here on purpose: the real screens get theirs translated.</summary>
    public static class Samples
    {
        public static readonly string[] Names = { "Constança Vieira", "Дмитрий Иванов", "王小明", "Bernardo Martins", "김민준", "Maximiliano Bartolomeu Albuquerque" };

        /// <summary>A name for the photo, the screen, and what is behind it. The first ones are the real screens, with the longest words that they can get.</summary>
        public static readonly (string Name, Func<VisualElement> Screen, Func<VisualElement> Behind)[] All =
        {
            ("primeira-vez", () => new FirstTimePage(null), Veiled), ("primeira-vez-ocupado", () => new FirstTimePage(null, true), Veiled), ("menu", () => new MenuPage(null), Poster), ("menu-convite", () => new MenuPage(null, Names[5]), Poster),
            ("juntar", () => new JoinPage(null, "K7MP"), Veiled), ("juntar-erro", () => new JoinPage(null, "K7MP4TXR", Say.Of("sala.other_version")), Veiled),
            ("sala-anfitriao", () => new LobbyPage(null, () => Room(6, 0, true)), Veiled), ("sala-convidado", () => new LobbyPage(null, () => Room(3, 2, false)), Veiled),
            ("sala-sozinho", () => new LobbyPage(null, () => Room(1, 0, true)), Veiled), ("sala-ocupado", () => new LobbyPage(null, () => Room(6, 1, false, true)), Veiled),
            ("sala-assistir", () => new LobbyPage(null, () => Room(6, 6, false)), Veiled), ("convidar", () => new InvitePage(null, Names.Concat(Names).ToArray()), Veiled),
            ("grito-explicar", () => new ShoutPage(null), Veiled), ("grito-falar", () => new ShoutPage(null, 1), Veiled), ("grito-gritar", () => new ShoutPage(null, 2), Veiled),
            ("grito-falhou", () => new ShoutPage(null, 3), Veiled), ("confirmar", () => new ConfirmPage(null, Say.Of("sala.leave_sure"), Say.Of("sala.leave"), null), Veiled),
            ("erro", () => new ErrorPage(null, Say.Of("sala.lost")), Veiled),
            ("embarque", () => new JourneyPage(() => Boarding(1)), Carriage), ("embarque-ultima", () => new JourneyPage(() => Boarding(5)), Carriage),
            ("embarque-primeiro", () => new JourneyPage(FirstBoarding), Carriage), ("viagem-dica-longa", () => new JourneyPage(() => WithHint(Say.Of("viagem.hint_noise", ("points", 4)))), Carriage),
            ("viagem-dica-falar", () => new JourneyPage(() => WithHint(Say.Of("viagem.hint_talk", ("talk", "V"), ("wheel", "C")))), Carriage),
            ("travagem-aviso", () => new TrialPage(() => Braking(), false), Carriage), ("discutir-dica", () => new TrialPage(FirstTrial, false), Carriage),
            ("embarque-fiscal", () => new JourneyPage(() => Boarding(2, Special.Suspicious)), Carriage), ("embarque-cao", () => new JourneyPage(() => Boarding(3, Special.Dog)), Carriage),
            ("embarque-avaria", () => new JourneyPage(() => Boarding(5, Special.Blackout)), Carriage),
            ("viagem", WithHeads, Carriage), ("viagem-porta-aberta", () => new JourneyPage(AtOpenDoor), Carriage), ("viagem-queixa", () => new JourneyPage(Complaining), Carriage), ("viagem-porta", () => new JourneyPage(AtDoor), Carriage),
            ("viagem-mala", () => new JourneyPage(InBag), Carriage), ("viagem-bilhete", () => new JourneyPage(WithTicket), Carriage), ("objetos", Items, Carriage),
            ("opcoes-imagem", () => new OptionsPage(null, OptionsPage.List.Picture), Veiled), ("opcoes-som", () => new OptionsPage(null, OptionsPage.List.Sound), Veiled),
            ("opcoes-voz", () => new OptionsPage(null, OptionsPage.List.Voice), Veiled), ("opcoes-voz-ocupado", () => new OptionsPage(null, OptionsPage.List.Voice, true), Veiled), ("opcoes-comandos", () => new OptionsPage(null, OptionsPage.List.Keys), Veiled),
            ("opcoes-acesso", () => new OptionsPage(null, OptionsPage.List.Access), Veiled), ("pausa", () => new PausePage(null), Carriage), ("pausa-parada", () => new PausePage(null, true), Carriage), ("entrar-a-meio", () => new JoinedPage(null, Say.Of("pausa.joined")), Carriage),
            ("pausa-jogadores", () => new PeoplePage(null, Names), Carriage),
            ("creditos", () => new CreditsPage(null), Veiled), ("creditos-licenca", () => new LicencePage(null, CreditsPage.All[0].Name, CreditsPage.All[0].Text), Veiled),
            ("erro-moedas", () => new ErrorPage(null, Say.Of("sala.lost"), Say.Of("pausa.coins", ("list", "Constança Vieira +14, Bernardo Marti… −12, Tó +3, Ana 0"))), Veiled),
            ("viagem-dica", () => new JourneyPage(() => WithHint(Say.Of("viagem.hint_notice", ("seconds", 15)))), Carriage), ("viagem-roda", () => new JourneyPage(() => WithWheel(null)), Carriage), ("viagem-roda-nomes", () => new JourneyPage(() => WithWheel(Phrase.SawTouching)), Carriage),
            ("travagem", () => new TrialPage(() => Court(Match.Stage.Opening, 6), false), Carriage), ("discutir", () => new TrialPage(() => Court(Match.Stage.Discussion, 6), false), Carriage),
            ("discutir-veredito", () => new TrialPage(() => Judged(PlayerView.None), false), Carriage), ("discutir-condenado", () => new TrialPage(() => Judged(5), false), Carriage),
            ("votar", () => new TrialPage(() => Court(Match.Stage.Voting, 6), true), Carriage), ("votar-quatro", () => new TrialPage(() => Voted(), true), Carriage),
            ("votar-assistir", () => new TrialPage(Watching, true), Carriage), ("viagem-saiu", () => new JourneyPage(SomebodyLeft), Carriage),
            ("palpite", () => new TrialPage(() => Court(Match.Stage.Guessing, 5), true), Carriage), ("repeticao", () => new ReplayPage(() => Truth(1, 2)), Carriage),
            ("repeticao-tres", () => new ReplayPage(() => Truth(3, 0)), Carriage), ("fim", () => new EndPage(Ended(false, true)), Veiled), ("fim-empate", () => new EndPage(Ended(true, false)), Veiled), ("fim-convidado", () => new EndPage(Ended(false, false, false, 3)), Veiled), ("repeticao-sem-culpado", () => new ReplayPage(NoVerdict), Carriage), ("fim-treino", () => new EndPage(Ended(false, true, true)), Veiled), ("fim-sair", () => new ConfirmPage(null, Say.Of("fim.leave_sure"), Say.Of("sala.leave"), null), Veiled), ("pecas", Pieces, Carriage), ("nomes", Alphabets, Carriage)
        };

        private static LobbyState Room(int people, int me, bool isHost, bool isBlocked = false)
        {
            var choices = new RoomChoices();
            for (var seat = 0; seat < people; seat++) choices.Take(seat, Names[seat], seat, seat, seat % 2 == 0);
            return new LobbyState { Choices = choices, NameOf = seat => Names[seat], Me = me, IsHost = isHost, CanInvite = true, Code = "K7MP-4TXR", IsBlocked = isBlocked, HowToTalk = Say.Of("viagem.hint_talk", ("talk", "V"), ("wheel", "C")) };
        }

        private static VisualElement Carriage() => new CarriageBackdrop();
        private static VisualElement Poster() => new MenuPoster();
        private static VisualElement Veiled() => new MenuPoster(true);

        private static JourneyState Train(Phase phase, int station)
        {
            var rooms = TrainPlan.BagRooms;
            var view = new PlayerView { Phase = phase, Station = station, Stations = 5, Night = 2, MyItem = 4, Deal = 1 };
            for (var seat = 0; seat < 6; seat++)
            {
                view.Bags.Add(new PlayerView.Bag { Room = rooms[seat < 4 ? seat + 1 : seat - 2] });
                view.People.Add(new PlayerView.Person { InHand = PlayerView.None, AtBag = PlayerView.None, OnTray = PlayerView.None, GaveTo = PlayerView.None });
            }
            return new JourneyState { View = view, NameOf = seat => Names[seat], Me = 0, Room = TrainPlan.Restaurant, BoardingLeft = 10, NoticeLeft = 15 };
        }

        private static JourneyState Boarding(int station, Special special = Special.None)
        {
            var s = Train(Phase.Boarding, station);
            s.View.Special = special;
            if (station > 1) s.View.Coins.AddRange(new[] { 3, -12, 0, 5, -2, 14 });
            // The most that can come together, and what is more usual.
            if (station > 1) s.View.MyCoins.AddRange(station == 5 ? new[] { 0, 2, 6, 0, -6, 4 } : new[] { 0, 0, 1, 1, -1, 2 });
            return s;
        }

        private static JourneyState FirstBoarding()
        {
            var s = Boarding(1);
            s.Hint = Say.Of("viagem.goal");
            return s;
        }

        private static TrialState Braking()
        {
            var s = Court(Match.Stage.Opening, 6);
            s.InStage = 0.5f;
            return s;
        }

        private static TrialState FirstTrial()
        {
            var s = Court(Match.Stage.Discussion, 4);
            s.Lines.Clear();
            s.Hint = Say.Of("julgamento.hint_ask");
            return s;
        }

        private static TrialState Watching()
        {
            var s = Court(Match.Stage.Voting, 6);
            (s.Me, s.Watches) = (6, Say.Of("sala.watching"));
            return s;
        }

        private static JourneyState SomebodyLeft()
        {
            var s = Travelling();
            (s.View.OfferFrom, s.News) = (PlayerView.None, Say.Of("viagem.left", ("person", Page.Short(Names[5]))));
            return s;
        }

        private static VisualElement WithHeads()
        {
            var page = new JourneyPage(Travelling);
            page.ShowHeads(new[] { (5, new Vector2(520f, 420f)), (2, new Vector2(1250f, 470f)) }, seat => Names[seat]);
            return page;
        }

        private static JourneyState Travelling()
        {
            var s = Train(Phase.Journey, 2);
            for (var i = 0; i < 3; i++) s.View.Rings.Add(new PlayerView.Ring { Room = TrainPlan.BagRooms[i + 3], Kind = (BellKind)i, Left = 13 - i * 4 });
            (s.View.NoticeBag, s.View.Carried, s.View.MyNoise, s.View.OfferFrom) = (3, 4, 1, 5);
            (s.Aimed, s.ShowsRoom, s.Offered, s.Microphone) = ((Hands.Target.Bag, 3, default), true, 0.3f, MicrophoneNow.Sending);
            s.Noises.Add((NoiseKind.Whistle, new Vector2(1500f, 420f)));
            return s;
        }

        private static JourneyState Complaining()
        {
            var s = Train(Phase.Journey, 2);
            foreach (var room in TrainPlan.BagRooms.Skip(3)) s.View.Rings.Add(new PlayerView.Ring { Room = room, Now = BellNow.Complained });
            (s.View.NoticeBag, s.View.IsSealed, s.View.Carried, s.View.MyTray, s.View.MyNoise) = (0, true, 7, Tray.Item, 4);
            (s.Aimed, s.Near) = ((Hands.Target.Lid, 3, default), 5);
            return s;
        }

        private static JourneyState AtOpenDoor()
        {
            var s = Travelling();
            s.Aimed = (Hands.Target.Door, 1, default);
            var me = s.View.People[0];
            me.Stains = Stain.Ink;
            s.View.People[0] = me;
            return s;
        }

        private static JourneyState AtDoor()
        {
            var s = Train(Phase.Journey, 2);
            var me = s.View.People[0];
            me.Stains = Stain.Ink;
            s.View.People[0] = me;
            s.View.Rings.Add(new PlayerView.Ring { Room = TrainPlan.BagRooms[2], Kind = BellKind.Together, Left = 8 });
            (s.View.MyTray, s.View.MyRing, s.Served, s.WasRefused, s.Microphone) = (Tray.Soup, 0, 0.6f, true, MicrophoneNow.On);
            return s;
        }

        private static JourneyState InBag()
        {
            var s = Travelling();
            (s.View.MyBagInUse, s.View.IsBagOpen, s.View.Carried, s.View.OfferFrom) = (3, true, 3, PlayerView.None);
            s.View.Contents.AddRange(new[] { 4, 11 });
            return s;
        }

        private static JourneyState WithTicket()
        {
            var s = Travelling();
            (s.ShowsTicket, s.View.OfferFrom, s.View.Carried) = (true, PlayerView.None, PlayerView.None);
            return s;
        }

        private static JourneyState WithHint(string hint)
        {
            var s = Travelling();
            (s.View.OfferFrom, s.Hint) = (PlayerView.None, hint);
            return s;
        }

        private static JourneyState WithWheel(Phrase? waiting)
        {
            var s = Travelling();
            s.View.OfferFrom = PlayerView.None;
            s.Lines.Add(new PlayerView.Line { Who = 5, Phrase = Phrase.LookAtHands, About = 3, Room = PlayerView.None });
            s.Lines.Add(new PlayerView.Line { Who = 3, Phrase = Phrase.SawInRoom, About = 5, Room = TrainPlan.CorridorB });
            s.Wheel = new WheelState { IsOpen = true, Waiting = waiting, Lit = 2, People = { 1, 2, 3, 4, 5 } };
            return s;
        }

        public static TrialState Court(Match.Stage stage, int people)
        {
            var view = Train(Phase.Braked, 2).View;
            for (var seat = people; seat < 6; seat++) view.Bags[seat] = new PlayerView.Bag { Room = PlayerView.None };
            (view.Stage, view.Trial, view.Trials) = (stage, 1, 3);
            foreach (var kind in new[] { 11, 7, 4 }) view.Finds.Add(new PlayerView.Find { Bag = 3, Person = PlayerView.None, Kind = kind });
            if (stage != Match.Stage.Opening) (view.TrialKind, view.Accused) = (4, 3);
            var s = new TrialState { View = view, NameOf = seat => Names[seat], Me = 0, Left = 15, InStage = 2f, Apart = people < 6 ? 335f : 300f, CanSkip = true };
            s.Phrases.AddRange(new[] { new Said(Phrase.SawInRoom, 5, TrainPlan.CorridorB), new Said(Phrase.HasDirtyHands, 3), new Said(Phrase.WasServing, PlayerView.None, TrainPlan.Luggage) });
            if (stage == Match.Stage.Discussion) s.Lines.Add(new PlayerView.Line { Who = 3, Phrase = Phrase.SawInRoom, About = 5, Room = TrainPlan.CorridorB });
            return s;
        }

        private static TrialState Judged(int convicted)
        {
            var s = Court(Match.Stage.Discussion, 5);
            s.View.Verdicts.Add(new PlayerView.Verdict { Kind = 11, Convicted = convicted });
            s.SinceVerdict = 1f;
            return s;
        }

        private static TrialState Voted()
        {
            var s = Court(Match.Stage.Voting, 4);
            s.View.MyVote = 3;
            return s;
        }

        private static ReplayState Truth(int trials, int station)
        {
            var view = Train(Phase.Braked, station + 1).View;
            view.Stage = Match.Stage.Replay;
            var kinds = new[] { 3, 4, 7, 8, 9, 11 };
            for (var i = 0; i < 6; i++) view.Truths.Add(new PlayerView.Truth { Kind = kinds[i], Owner = 5 - i });
            for (var t = 0; t < trials; t++)
            {
                view.Verdicts.Add(new PlayerView.Verdict { Kind = kinds[t], Convicted = t == 0 ? 3 : 4 });
                for (var who = 0; who < 6; who++) view.Votes.Add(new PlayerView.Vote { Kind = kinds[t], Who = who, For = who == 3 ? 4 : 3 });
            }
            view.Finds.Add(new PlayerView.Find { Bag = 1, Person = PlayerView.None, Kind = 8 });
            view.Moves.Add(new PlayerView.Move { Who = 5, Kind = 3, Bag = 5, To = PlayerView.None, Out = true });
            view.Moves.Add(new PlayerView.Move { Who = 5, Kind = 3, Bag = 2, To = PlayerView.None });
            view.Moves.Add(new PlayerView.Move { Who = 1, Kind = 3, Bag = 2, To = PlayerView.None, Out = true });
            view.Moves.Add(new PlayerView.Move { Who = 1, Kind = 3, Bag = PlayerView.None, To = 4 });
            view.Moves.Add(new PlayerView.Move { Who = 4, Kind = 3, Bag = 3, To = PlayerView.None });
            return new ReplayState { View = view, NameOf = seat => Names[seat], Me = 0, CanSkip = true };
        }

        private static ReplayState NoVerdict()
        {
            var s = Truth(2, 1);
            s.View.Verdicts[0] = new PlayerView.Verdict { Kind = s.View.Verdicts[0].Kind, Convicted = PlayerView.None };
            s.View.Verdicts[1] = new PlayerView.Verdict { Kind = s.View.Verdicts[1].Kind, Convicted = 0 };
            return s;
        }

        private static EndState Ended(bool tie, bool isHost, bool isAlone = false, int me = 0)
        {
            var view = Train(Phase.Final, 5).View;
            view.MyCoins.AddRange(tie ? new[] { 0, 0, 6, 2, -6, 4 } : isAlone ? new[] { 8, 0, 0, 0, 0, 0 } : new[] { 0, 2, 6, 0, -6, 4 });
            view.Totals.AddRange(new[] { 14, tie ? 14 : 9, -12, 6, 0, 3 });
            (view.BestLiar, view.Victim, view.Away) = (5, tie ? PlayerView.None : 3, tie ? 0 : 1 << 3);
            return new EndState { View = view, NameOf = seat => Names[seat], Me = me, IsHost = isHost, IsAlone = isAlone, Host = Names[5] };
        }

        /// <summary>The twelve items, on a plate and on paper.</summary>
        private static VisualElement Items()
        {
            var screen = new VisualElement();
            for (var kind = 0; kind < ItemKinds.All.Count; kind++)
            {
                var (x, y) = (60f + kind % 6 * 303f, 60f + kind / 6 * 486f);
                screen.Add(new Box(Look.Night).At(x, y, 285f, 228f).With(new ItemPicture(kind, 204f)));
                screen.Add(new Box(Look.Cream).At(x, y + 240f, 285f, 228f).With(new ItemPicture(kind, 204f, true)));
            }
            return screen;
        }

        /// <summary>How names from Steam look in alphabets that the font does not have.</summary>
        public static VisualElement Alphabets()
        {
            var screen = new VisualElement();
            var names = new[]
            {
                "Ελένη Παππά", "Дмитрий Іванов", "王小明", "陳大文", "さくら タロウ", "김민준", "สมชาย ใจดี", "Nguyễn Văn Đức", "محمد أحمد", "דוד כהן", "राहुल शर्मा", "გიორგი", "Արամ",
                "★ Rui ツ", "Ana 😀🚂", "தமிழ்", "አበበ", "សុខា"
            };
            for (var i = 0; i < names.Length; i++)
            {
                var box = new Box(Look.Dusk).At(60f + i % 2 * 906f, 48f + i / 2 * 108f, 894f, 96f).With(new Mark(i % 6, 72f)).Column(new Words(names[i], Letter.M, true));
                screen.Add(box);
            }
            return screen;
        }

        public static VisualElement Pieces()
        {
            var screen = new VisualElement();
            screen.Add(new Slide("Voz", 10, 7, v => $"{v * 10}%").At(60f, 48f, 930f, 84f));
            screen.Add(new Choice("Tamanho do texto", new[] { "Normal", "Grande", "Enorme" }, 0, null, 390f).At(60f, 144f, 930f, 84f));
            screen.Add(new Switch("Legendas", true, "Sim", "Não").At(60f, 240f, 930f, 84f));
            screen.Add(new Switch("Tremor do ecrã", false, "Sim", "Não").At(60f, 336f, 930f, 84f));
            screen.Add(new Press("Estou pronto", Look.Green).At(60f, 828f, 930f, 96f, true));
            var closed = new Press("Começar", Look.Green).At(60f, 936f, 930f, 96f, true);
            closed.SetEnabled(false);
            screen.Add(closed);
            var people = new Rows(1014f, 48f, 846f, 636f);
            for (var i = 0; i < 9; i++) people.Row(new Press(Look.Dusk).With(new Mark(i % 6, 72f)).Column(new Words(Names[i % 6], Letter.M, true)), 96f);
            screen.Add(people);
            return screen;
        }
    }

    /// <summary>The inside of a carriage: walnut, velvet, and the night in the window.</summary>
    public sealed class CarriageBackdrop : VisualElement
    {
        private static readonly Color Dark = new Color32(0x3A, 0x26, 0x1A, 255), Hill = new Color32(0x14, 0x24, 0x2C, 255);

        public CarriageBackdrop() => generateVisualContent += c => Paint(c.painter2D, contentRect);

        private static void Paint(Painter2D pen, Rect r)
        {
            void Block(Color colour, float x0, float y0, float x1, float y1) => Draw.Fill(pen, colour, new Vector2(x0, y0), new Vector2(x1, y0), new Vector2(x1, y1), new Vector2(x0, y1));
            var (x, floor) = (r.center.x, r.yMax);
            Block(Look.Walnut, r.x, r.y, r.xMax, floor);
            for (var i = -3; i <= 3; i++) Block(Dark, x + i * 640f - 6f, r.y, x + i * 640f + 6f, floor);
            Block(Dark, r.x, floor - 420f, r.xMax, floor);
            Block(Look.Brass, r.x, floor - 420f, r.xMax, floor - 414f);
            foreach (var middle in new[] { x - 960f, x - 320f, x + 320f, x + 960f })
            {
                Block(Look.Brass, middle - 236f, 236f, middle + 236f, 616f);
                Block(Look.Night, middle - 226f, 246f, middle + 226f, 606f);
                Draw.Fill(pen, Hill, new Vector2(middle - 226f, 606f), new Vector2(middle - 226f, 520f), new Vector2(middle - 60f, 470f), new Vector2(middle + 90f, 540f), new Vector2(middle + 226f, 500f), new Vector2(middle + 226f, 606f));
                Block(Look.Bordeaux, middle - 270f, floor - 300f, middle + 270f, floor);
            }
        }
    }
}
