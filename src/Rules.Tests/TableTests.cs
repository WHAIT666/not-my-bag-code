using NotMyBag.Client;
using NotMyBag.Host;
using NotMyBag.Match;

namespace NotMyBag.Rules.Tests;

public partial class TableTests
{
    private const int Ana = 0, Rui = 1, Bia = 2, Cheese = 0, Bottle = 1, Inkwell = 2, Bucket = 3, Clock = 4, Chicken = 5;

    /// <summary>A table where the test chooses whose each item is and where each bag stands.</summary>
    private sealed class Game
    {
        public readonly Table Table;
        public int Now;

        public Game(int[] kinds, int people = 4, bool timed = false, int placeSeed = 1, int inPlay = 6)
        {
            // Finds a seed that deals these items, so that nothing in Table exists only for tests.
            for (var seed = 0; ; seed++)
            {
                var table = Dealt(kinds.Length == 0 ? placeSeed : seed, placeSeed, people, timed, inPlay);
                if (!Enumerable.Range(0, kinds.Length).All(i => table.View(i).MyItem == kinds[i])) continue;
                Table = table;
                return;
            }
        }

        /// <summary>The first draws choose the items, and the others where the bags stand.</summary>
        public static Table Dealt(int itemSeed, int placeSeed, int people, bool timed = false, int kinds = 6)
        {
            var (items, places) = (new Random(itemSeed), new Random(placeSeed));
            var draws = 0;
            var table = new Table(new RulesConfig { ItemKinds = kinds, FastestMmPerSecond = 0 }, () => draws++ < kinds - 1 ? items.NextDouble() : places.NextDouble());
            for (var i = 0; i < people; i++) table.Sit(i, 5, 2.8f);
            if (timed) table.StartMatch(0); else table.Deal(0);
            return table;
        }

        public bool Do(int who, Ask ask, int index = 0)
        {
            var (x, z) = Where[who];
            return Table.Do(who, ask, index, x, z, Now);
        }

        public readonly (float X, float Z)[] Where = Enumerable.Repeat((5f, 2.8f), Table.MaxSeats).ToArray();

        public void Go(int who, float x, float z)
        {
            Where[who] = (x, z);
            Table.MoveTo(who, x, z, Now);
        }

        /// <summary>To where they see somebody, in the same room.</summary>
        public void Watch(int who, int whom) => Go(who, Where[whom].X, Where[whom].Z - 1.5f);

        public void GoToBag(int who, int bag)
        {
            var b = Table.View(who).Bags[bag];
            var (x, z) = TrainPlan.BagPlace(b.Room, b.Place);
            Go(who, x, z - 0.7f);
        }

        public void Wait(int ms)
        {
            Now += ms;
            Table.Tick(Now);
        }

        public void WaitFor(Func<PlayerView, bool> moment)
        {
            for (var steps = 0; !moment(Table.View(Ana)); steps++)
            {
                Assert.True(steps < 3000, "it never came");
                Wait(100);
            }
        }

        public void Open(int who, int bag)
        {
            GoToBag(who, bag);
            Assert.True(Do(who, Ask.OpenBag, bag));
            Wait(2000);
            Assert.True(Table.View(who).IsBagOpen);
        }

        public void Move(int who, int kind, int from, int to)
        {
            Open(who, from);
            Assert.True(Do(who, Ask.Take, kind));
            Open(who, to);
            Assert.True(Do(who, Ask.Put));
            Assert.True(Do(who, Ask.CloseBag));
        }
    }

    [Fact]
    public void A_view_survives_the_trip()
    {
        var view = new PlayerView { ClosedDoors = 0b11110111111, MyItem = 3, Carried = 5, MyBagInUse = 2, IsBagOpen = true, Phase = Phase.Braked, Deal = 200, NoticeBag = 1, IsSealed = true, IsTunnelNear = true };
        view.Finds.Add(new PlayerView.Find { Bag = PlayerView.None, Person = 2, Kind = 4 });
        view.Bags.Add(new PlayerView.Bag { Room = 6, Place = 1 });
        view.People.Add(new PlayerView.Person { InHand = PlayerView.None, AtBag = 4, Gesture = GestureKind.Point, Pitch = -30, Smells = true, GaveTo = 2, HasTray = true, OnTray = PlayerView.Empty, IsServing = true });
        view.Rings.Add(new PlayerView.Ring { Room = 9, Kind = BellKind.Window, Now = BellNow.Served, Left = 15, ServedBy = 0b100001 });
        (view.MyTray, view.MyRing, view.IsWaiting, view.IsShown, view.MyTips, view.TraysLeft) = (Tray.Item, 2, true, true, 2, 1);
        view.Contents.AddRange(new[] { 1, 4 });
        (view.Station, view.Stations, view.Stage, view.Trial, view.Trials, view.TrialKind, view.Accused, view.MyVote) = (2, 5, Stage.Voting, 1, 3, 4, 0, 2);
        view.Verdicts.Add(new PlayerView.Verdict { Kind = 3, Convicted = PlayerView.None });
        view.Truths.Add(new PlayerView.Truth { Kind = 3, Owner = 5 });
        view.Moves.Add(new PlayerView.Move { Who = 1, Kind = 3, Bag = 2, Out = true, To = PlayerView.None });
        (view.Shaking, view.MyNoise, view.OfferFrom, view.MyOffer, view.Special) = (0b100010, 3, 5, 0, Special.Dog);
        view.Sounds.Add(new PlayerView.Sound { Id = 300, Kind = NoiseKind.Item, X = 354, Z = 56, Who = PlayerView.None });
        view.Lines.Add(new PlayerView.Line { Id = 7, Who = 3, Phrase = Phrase.SawInRoom, About = 1, Room = 9 });
        view.Passengers.Add(new PlayerView.Passenger { Seat = 2, X = 3540, Z = 210, Yaw = -90 });
        view.Lamps.Add(new PlayerView.Unrest { Room = 10, Points = 24 });
        view.Votes.Add(new PlayerView.Vote { Kind = 3, Who = 1, For = 0 });
        view.Coins.AddRange(new[] { -8, 4 });
        view.Totals.AddRange(new[] { -30, 200 });
        (view.BestLiar, view.Victim, view.Away, view.Night) = (4, 1, 0b10001, 31234);
        var bytes = view.ToBytes();
        Assert.Equal(bytes, PlayerView.FromBytes(bytes).ToBytes());
        Assert.Equal(new[] { 1, 4 }, PlayerView.FromBytes(bytes).Contents);
        Assert.Equal(PlayerView.None, PlayerView.FromBytes(bytes).People[0].InHand);
        Assert.Equal(0b10001, PlayerView.FromBytes(bytes).Away);
        Assert.Equal((4, 1, 31234), (PlayerView.FromBytes(bytes).BestLiar, PlayerView.FromBytes(bytes).Victim, PlayerView.FromBytes(bytes).Night));
    }

    // It says nothing, because it is the same for everybody and changes no draw of the rules.
    [Fact]
    public void TheNightIsTheSameForAllAndLeavesTheRulesAlone()
    {
        var (clear, stormy) = (new Game(new[] { 0, 1, 2, 3 }, 4), new Game(new[] { 0, 1, 2, 3 }, 4));
        stormy.Table.Night = 777;
        for (var viewer = 0; viewer < 4; viewer++)
        {
            var view = stormy.Table.View(viewer);
            Assert.Equal(777, view.Night);
            view.Night = 0;
            Assert.Equal(clear.Table.View(viewer).ToBytes(), view.ToBytes());
        }
    }

    [Theory]
    [InlineData(1, 4)]
    [InlineData(2, 4)]
    [InlineData(3, 3)]
    [InlineData(4, 4)]
    [InlineData(5, 5)]
    [InlineData(6, 6)]
    public void Bags_stand_one_to_a_room_and_then_share(int people, int bags)
    {
        for (var seed = 0; seed < 200; seed++)
        {
            var view = Game.Dealt(seed, seed, people).View(0);
            Assert.Equal(bags, view.Bags.Count);
            Assert.Equal(Math.Min(4, bags), view.Bags.Take(4).Select(b => b.Room).Distinct().Count());
            Assert.Equal(bags, view.Bags.Distinct().Count());
            Assert.All(view.Bags, b => Assert.Equal(b.Room, TrainPlan.RoomAt(TrainPlan.BagPlace(b.Room, b.Place).X, TrainPlan.BagPlace(b.Room, b.Place).Z)));
        }
    }

    [Fact]
    public void Two_seconds_open_a_bag_and_walking_closes_it()
    {
        var game = new Game(new[] { Cheese, Bucket });
        game.GoToBag(Ana, Ana);
        Assert.True(game.Do(Ana, Ask.OpenBag, Ana));
        game.Wait(1999);
        Assert.Empty(game.Table.View(Ana).Contents);
        Assert.False(game.Do(Ana, Ask.Take, Cheese));
        game.Wait(1);
        Assert.Equal(new[] { Cheese }, game.Table.View(Ana).Contents);
        game.Go(Ana, game.Where[Ana].X, game.Where[Ana].Z - 0.6f);
        Assert.Equal(PlayerView.None, game.Table.View(Ana).MyBagInUse);
        Assert.Empty(game.Table.View(Ana).Contents);
    }

    [Fact]
    public void A_guest_that_the_host_still_sees_arriving_keeps_the_bag_open()
    {
        var game = new Game(new[] { Cheese, Bucket });
        game.GoToBag(Ana, Ana);
        var (x, z) = game.Where[Ana];
        game.Go(Ana, x, z - 1.6f);
        Assert.True(game.Table.Do(Ana, Ask.OpenBag, Ana, x, z, game.Now));
        for (var late = 1.6f; late >= 0; late -= 0.18f)
        {
            game.Wait(33);
            game.Table.MoveTo(Ana, x, z - late, game.Now);
        }
        Assert.Equal(Ana, game.Table.View(Ana).MyBagInUse);
    }

    [Fact]
    public void Things_out_of_reach_are_refused()
    {
        var game = new Game(new[] { Cheese, Bucket });
        var bag = game.Table.View(Ana).Bags[Ana];
        var (x, z) = TrainPlan.BagPlace(bag.Room, bag.Place);
        game.Go(Ana, x, z - 1.7f);
        Assert.False(game.Do(Ana, Ask.OpenBag, Ana));
        // Near enough, but on the other side of a wall: a bag against the wall of the next cabin.
        for (var seed = 0; ; seed++)
        {
            var other = Game.Dealt(seed, seed, 4);
            var index = other.View(Ana).Bags.FindIndex(b => b.Room == TrainPlan.Cabin1 && b.Place == 1);
            if (index < 0) continue;
            var next = TrainPlan.Rooms[TrainPlan.Cabin2];
            other.MoveTo(Ana, next.X0 + 0.3f, TrainPlan.Width - 0.3f, 0);
            Assert.False(other.Do(Ana, Ask.OpenBag, index, next.X0 + 0.3f, TrainPlan.Width - 0.3f, 0));
            break;
        }
        game.Go(Ana, 22.5f, 0.7f);
        Assert.False(game.Do(Ana, Ask.Door, 0));
        // Claims to be there, but the host sees them at the other end of the train.
        Assert.False(game.Table.Do(Ana, Ask.Door, 0, TrainPlan.Doorways[0].X, TrainPlan.Doorways[0].Z, 0));
        Assert.False(game.Table.Do(Ana, Ask.Door, 0, float.NaN, float.NaN, 0));
        Assert.False(game.Do(Ana, (Ask)99, 0));
        Assert.False(game.Do(Ana, Ask.Take, 99));
    }

    [Fact]
    public void Every_door_closes_except_the_arch()
    {
        var game = new Game(new[] { Cheese });
        for (var d = 0; d < TrainPlan.Doorways.Count; d++)
        {
            game.Go(Ana, TrainPlan.Doorways[d].X + 0.3f, TrainPlan.Doorways[d].Z + 0.3f);
            Assert.Equal(TrainPlan.Doorways[d].HasDoor, game.Do(Ana, Ask.Door, d));
        }
        // All but the two arches between carriages.
        const int all = 0b1_1110_1111_1011_1111;
        Assert.Equal(all, game.Table.View(Bia).ClosedDoors);
        Assert.Equal(1 << TrainPlan.Cabin1, TrainPlan.OpenTo(TrainPlan.Cabin1, all));
    }

    [Fact]
    public void Others_see_a_large_item_but_never_a_small_one()
    {
        var game = new Game(new[] { Cheese, Bucket });
        game.Open(Ana, Ana);
        game.Open(Rui, Rui);
        Assert.True(game.Do(Ana, Ask.Take, Cheese));
        Assert.True(game.Do(Rui, Ask.Take, Bucket));
        var seen = game.Table.View(Bia);
        Assert.Equal(PlayerView.None, seen.People[Ana].InHand);
        Assert.Equal(Bucket, seen.People[Rui].InHand);
        Assert.Equal(Cheese, game.Table.View(Ana).Carried);
    }

    [Fact]
    public void A_closed_door_hides_what_happens_behind_it()
    {
        var game = new Game(new[] { Bucket });
        var room = game.Table.View(Ana).Bags[Ana].Room;
        for (var d = 0; d < TrainPlan.Doorways.Count; d++)
        {
            var door = TrainPlan.Doorways[d];
            if (door.A != room && door.B != room) continue;
            game.Go(Rui, door.X, door.Z);
            Assert.True(game.Do(Rui, Ask.Door, d));
        }
        game.Open(Ana, Ana);
        Assert.True(game.Do(Ana, Ask.Take, Bucket));
        var far = TrainPlan.Rooms[room].CentreX < 11 ? 22.5f : 0.5f;
        game.Go(Bia, far, 0.7f);
        Assert.Equal(PlayerView.None, game.Table.View(Bia).People[Ana].InHand);
        Assert.Equal(PlayerView.None, game.Table.View(Bia).People[Ana].AtBag);
    }

    /// <summary>What reaches a screen is what its player could see: a wall hides as much as a closed door. The trial would tell it otherwise.</summary>
    [Fact]
    public void A_wall_hides_what_happens_behind_it_with_every_door_open()
    {
        var game = new Game(new[] { Bucket });
        game.Open(Ana, Ana);
        Assert.True(game.Do(Ana, Ask.Take, Bucket));
        game.Watch(Bia, Ana);
        Assert.Equal((Bucket, Ana), (game.Table.View(Bia).People[Ana].InHand, game.Table.View(Bia).People[Ana].AtBag));
        var there = game.Table.View(Ana).Bags[Ana].Room;
        // On the other side of the corridor wall, far from any door.
        var corner = TrainPlan.Rooms[there].X0 + 0.3f;
        game.Go(Bia, corner, TrainPlan.CorridorWidth - 0.3f);
        Assert.Equal(PlayerView.None, game.Table.View(Bia).People[Ana].InHand);
    }

    /// <summary>
    /// Two worlds that differ only in whose two items are. From the moment the items lie in the same bags, everyone else
    /// must receive the same bytes, whatever anybody does. Report 10, section 6.4.
    /// </summary>
    [Theory]
    [InlineData(Cheese, Inkwell)]
    [InlineData(Bucket, Chicken)]
    [InlineData(Bottle, Clock)]
    public void Nobody_is_told_whose_an_item_is(int first, int second)
    {
        Parallel.For(1, 11, seed =>
        {
            var (one, two) = Twins(first, second);
            // Ana and Rui each carry their own item to the third bag, or the same moves with the items the other way round.
            one.Move(Ana, first, Ana, Bia);
            one.Move(Rui, second, Rui, Bia);
            two.Move(Rui, first, Rui, Bia);
            two.Move(Ana, second, Ana, Bia);
            BothTouch(one, two);
            PlayTheSame(one, two, seed, new[] { Bia, 3 });
        });
    }

    /// <summary>The same through a whole round, with the notice, the tunnel and what the inspector finds.</summary>
    [Theory]
    [InlineData(Cheese, Inkwell)]
    [InlineData(Bucket, Chicken)]
    public void Not_even_the_inspector_tells_whose_an_item_is(int first, int second)
    {
        Parallel.For(1, 41, seed =>
        {
            var (one, two) = Twins(first, second, true);
            one.Wait(10000);
            two.Wait(10000);
            one.Move(Ana, first, Ana, Bia);
            one.Move(Rui, second, Rui, Bia);
            two.Move(Rui, first, Rui, Bia);
            two.Move(Ana, second, Ana, Bia);
            BothTouch(one, two);
            PlayTheSame(one, two, seed, new[] { Bia, 3 }, 2000);
            // Until now nobody could tell. The replay must.
            Assert.Equal(Stage.Replay, one.Table.View(Bia).Stage);
            Assert.NotEqual(one.Table.View(Bia).ToBytes(), two.Table.View(Bia).ToBytes());
        });
    }

    /// <summary>The same with the items in two coats.</summary>
    [Fact]
    public void Nobody_is_told_what_is_in_a_coat()
    {
        var (one, two) = Twins(Cheese, Bottle);
        foreach (var game in new[] { one, two })
        {
            var swapped = game == two;
            game.Open(Ana, Ana);
            Assert.True(game.Do(Ana, Ask.Take, swapped ? Bottle : Cheese));
            game.Open(Rui, Rui);
            Assert.True(game.Do(Rui, Ask.Take, swapped ? Cheese : Bottle));
        }
        // Only the cheese tells, by its cloud.
        foreach (var game in new[] { one, two }) foreach (var viewer in new[] { Bia, 3 }) game.Watch(viewer, Ana);
        Assert.Equal((true, false), (one.Table.View(Bia).People[Ana].Smells, two.Table.View(Bia).People[Ana].Smells));
        foreach (var viewer in new[] { Bia, 3 }) Assert.Equal(WithoutSmell(one.Table.View(viewer)), WithoutSmell(two.Table.View(viewer)));
        Assert.NotEqual(one.Table.View(Ana).ToBytes(), two.Table.View(Ana).ToBytes());
    }

    /// <summary>The whole round as one player sees it, second by second, against section 4 of docs/MECANICAS.md.</summary>
    [Fact]
    public void A_round_boards_warns_seals_goes_dark_and_brakes()
    {
        var brakes = new List<int>();
        for (var seed = 0; seed < 300; seed++)
        {
            var table = Game.Dealt(seed, seed, 4, true);
            int notice = -1, seal = -1, dark = -1, light = -1, brake = -1, start = -1;
            for (var ms = 0; ms <= 96000; ms += 50)
            {
                table.Tick(ms);
                var view = table.View(Bia);
                if (start < 0 && view.Phase == Phase.Journey) start = ms;
                if (notice < 0 && view.NoticeBag >= 0) notice = ms;
                if (seal < 0 && view.IsSealed) seal = ms;
                if (dark < 0 && view.IsDark) dark = ms;
                if (dark >= 0 && light < 0 && !view.IsDark) light = ms;
                if (brake < 0 && view.Phase == Phase.Braked) brake = ms;
                Assert.Equal(brake >= 0, view.Finds.Count > 0);
            }
            Assert.Equal(10000, start);
            Assert.InRange(notice - start, 25000, 35050);
            Assert.InRange(seal - notice, 14950, 15050);
            Assert.InRange(dark - start, 52000, 60050);
            Assert.InRange(light - dark, 7950, 8050);
            Assert.InRange(brake - light, 1950, 95000 - light + 50);
            brakes.Add(brake - start);
        }
        Assert.True(brakes.Min() < 66000 && brakes.Max() > 83000, $"brakes from {brakes.Min()} to {brakes.Max()}");
    }

    /// <summary>Two seconds before the tunnel, in the same message for everybody, wherever they are and whatever anybody hides. Not a moment of it may tell the worlds apart.</summary>
    [Theory]
    [InlineData(Cheese, Inkwell)]
    [InlineData(Bucket, Chicken)]
    public void The_lamps_of_everybody_blink_together_before_the_tunnel(int first, int second)
    {
        var (one, two) = Twins(first, second, true);
        foreach (var game in new[] { one, two })
        {
            game.Wait(10000);
            var swapped = game == two;
            game.Move(swapped ? Rui : Ana, first, swapped ? Rui : Ana, Bia);
            game.Go(Ana, 5, 2.8f);
            game.Go(Rui, 9, 1);
            game.Go(Bia, 33, 3);
        }
        two.Now = one.Now = Math.Max(one.Now, two.Now);
        int near = -1, dark = -1;
        for (; one.Now < 90000 && dark < 0; one.Wait(50), two.Wait(50))
        {
            var views = new[] { one, two }.SelectMany(g => Enumerable.Range(0, Table.MaxSeats + 1).Select(seat => g.Table.View(seat))).ToList();
            Assert.Single(views.Select(v => (v.IsTunnelNear, v.IsDark)).Distinct());
            Assert.False(views[0].IsTunnelNear && views[0].IsDark);
            if (near < 0 && views[0].IsTunnelNear) near = one.Now;
            if (views[0].IsDark) dark = one.Now;
        }
        Assert.InRange(dark - near, 1950, 2050);
    }

    [Fact]
    public void Nobody_does_anything_while_boarding_or_after_the_brake()
    {
        var game = new Game(new[] { Cheese, Bucket }, 4, true);
        game.GoToBag(Ana, Ana);
        game.Wait(9999);
        Assert.False(game.Do(Ana, Ask.OpenBag, Ana));
        game.Wait(1);
        Assert.True(game.Do(Ana, Ask.OpenBag, Ana));
        game.Wait(2000);
        Assert.True(game.Do(Ana, Ask.Take, Cheese));
        game.Wait(90000);
        Assert.False(game.Do(Ana, Ask.Put));
        // Caught with it, for all to see. The inspector still opened the bag of the notice.
        var view = game.Table.View(Bia);
        Assert.Contains(view.Finds, f => f.Person == Ana && f.Kind == Cheese && f.Bag == PlayerView.None);
        Assert.Equal(view.NoticeBag, view.Finds[0].Bag);
        Assert.Equal(2, view.Finds.Where(f => f.Bag >= 0).Select(f => f.Bag).Distinct().Count());
    }

    [Fact]
    public void A_sealed_bag_stays_shut_and_the_dark_hides_hands()
    {
        var game = new Game(new[] { Cheese, Bucket }, 4, true);
        game.Wait(10000);
        game.Open(Rui, Rui);
        Assert.True(game.Do(Rui, Ask.Take, Bucket));
        Assert.True(game.Do(Rui, Ask.CloseBag));
        game.Go(Rui, 5, 2.8f);
        Assert.Equal(Bucket, game.Table.View(Bia).People[Rui].InHand);
        game.WaitFor(v => v.IsSealed);
        var notice = game.Table.View(Ana).NoticeBag;
        game.GoToBag(Ana, notice);
        Assert.False(game.Do(Ana, Ask.OpenBag, notice));
        game.WaitFor(v => v.IsDark);
        Assert.Equal(PlayerView.None, game.Table.View(Bia).People[Rui].InHand);
        Assert.Equal(Bucket, game.Table.View(Rui).Carried);
        game.Wait(8000);
        Assert.Equal(Bucket, game.Table.View(Bia).People[Rui].InHand);
    }

    /// <summary>Coins worked out by hand from the table in section 6 of docs/MECANICAS.md.</summary>
    [Fact]
    public void Trials_convict_and_pay_as_the_document_says()
    {
        for (var seed = 1; ; seed++)
        {
            Assert.True(seed < 500, "no seed opens the two bags that this test needs");
            var game = new Game(new[] { Cheese, Bucket, Bottle, Clock }, 4, true, seed);
            game.Wait(10000);
            game.Move(Ana, Cheese, Ana, Rui);
            game.WaitFor(v => v.Stage == Stage.Discussion);
            var view = game.Table.View(Ana);
            if (!view.Finds.Select(f => f.Kind).Order().SequenceEqual(new[] { Cheese, Bottle, Bucket })) continue;

            Assert.Equal((3, Bucket, Rui), (view.Trials, view.TrialKind, view.Accused));
            Assert.False(game.Do(Ana, Ask.Vote, Rui));      // not yet
            var votes = new Dictionary<int, int[]>
            {
                [Bucket] = new[] { Rui, Ana, Rui, Ana },        // guilty, 2 to 1: the owner's own vote does not count
                [Cheese] = new[] { Rui, Ana, Rui, Rui },        // framed, 2 to 1
                [Bottle] = new[] { Bia, 3, Ana, Rui }           // a tie
            };
            var convicted = new Dictionary<int, int> { [Bucket] = Rui, [Cheese] = Rui, [Bottle] = PlayerView.None };
            for (var t = 0; t < 3; t++)
            {
                game.WaitFor(v => v.Stage == Stage.Voting && v.Trial == t);
                view = game.Table.View(Ana);
                Assert.Equal(view.TrialKind == Bottle ? Bia : Rui, view.Accused);
                Assert.False(game.Do(Ana, Ask.Vote, Ana));
                Assert.False(game.Do(Ana, Ask.Vote, 4));
                Assert.True(game.Do(Ana, Ask.Vote, 3));         // changes their mind
                for (var i = 0; i < 4; i++) Assert.True(game.Do(i, Ask.Vote, votes[view.TrialKind][i]));
                Assert.Equal(votes[view.TrialKind][Ana], game.Table.View(Ana).MyVote);
                Assert.Empty(game.Table.View(Ana).Votes);
                Assert.Empty(game.Table.View(Ana).Truths);
                Assert.Empty(game.Table.View(Ana).Moves);
                game.WaitFor(v => v.Verdicts.Count == t + 1);
                Assert.Equal(convicted[view.TrialKind], game.Table.View(Bia).Verdicts[t].Convicted);
            }
            view = game.Table.View(Bia);
            Assert.Equal(Stage.Replay, view.Stage);
            Assert.Equal(new[] { (Cheese, Ana), (Bottle, Bia), (Bucket, Rui), (Clock, 3) }, view.Truths.Select(t => (t.Kind, t.Owner)));
            Assert.Equal(new[] { (Ana, Ana, true), (Ana, Rui, false) }, view.Moves.Select(m => (m.Who, m.Bag, m.Out)));
            Assert.Equal(12, view.Votes.Count);
            Assert.Empty(view.Coins);

            game.WaitFor(v => v.Phase == Phase.Boarding);
            view = game.Table.View(Bia);
            // Ana: +1 bucket, +1 framed Rui, +1 bottle. Rui: -3 bucket, -1 convicted for nothing, +1 for voting Ana.
            // Bia: +1 bucket, -1 for the wrong conviction. The fourth: -1 for the same, +1 for the clock that nobody found in their own bag.
            Assert.Equal(new[] { 3, -3, 0, 0 }, view.Coins);
            // Each is told what only their own were for: hidden, hidden at home, votes, framed, fines, tips.
            Assert.Equal(new[] { new[] { 0, 0, 2, 1, 0, 0 }, new[] { 0, 0, 1, 0, -4, 0 }, new[] { 0, 0, 0, 0, 0, 0 }, new[] { 0, 1, -1, 0, 0, 0 } },
                Enumerable.Range(0, 4).Select(i => game.Table.View(i).MyCoins.ToArray()));
            // One station played: the match so far is that one.
            Assert.Equal(view.Coins, view.Totals);
            Assert.Equal((2, 5), (view.Station, view.Stations));
            Assert.Empty(view.Verdicts);
            return;
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(4)]
    [InlineData(6)]
    public void A_match_has_five_stations_and_the_totals_come_last(int people)
    {
        for (var seed = 1; seed <= 20; seed++)
        {
            var table = Game.Dealt(seed, seed, people, true);
            var sums = new int[Table.MaxSeats];
            var (stations, station, moved) = (0, 0, 0);
            var ms = 0;
            for (; table.View(0).Phase != Phase.Final; ms += 200)
            {
                Assert.True(ms < 900000, "the match never ended");
                table.Tick(ms);
                var view = table.View(0);
                Assert.Equal(view.Coins.Count, view.Totals.Count);
                if (view.Station != station || view.Phase == Phase.Final)
                {
                    for (var i = 0; i < view.Coins.Count; i++) sums[i] += view.Coins[i];
                    station = view.Station;
                    stations = Math.Max(stations, station);
                }
                if (view.Stage == Stage.Replay) moved += view.Moves.Count;
            }
            var end = table.View(0);
            Assert.Equal(5, stations);
            Assert.InRange(ms, 5 * 105000, 5 * 175000);
            Assert.Equal(sums.Take(end.Totals.Count), end.Totals);
            Assert.Equal(Math.Max(4, people), end.Totals.Count);
            // Only the stand-ins for missing people move anything here.
            Assert.Equal(people < 3, moved > 0);
        }
    }

    [Fact]
    public void Three_people_play_without_stand_ins_and_the_match_ends_when_one_leaves()
    {
        var table = Game.Dealt(1, 1, 5, true);
        table.Leave(1, 0);
        table.Leave(3, 0);
        table.StartMatch(0);
        var view = table.View(0);
        Assert.Equal(new[] { true, false, true, false, true }, view.Bags.Select(b => b.Room >= 0));
        Assert.Equal(PlayerView.None, table.View(1).MyItem);
        table.Leave(4, 30000);
        for (var ms = 30000; table.View(0).Phase != Phase.Final; ms += 200)
        {
            Assert.True(ms < 180000, "the match went on with two people");
            table.Tick(ms);
        }
        Assert.Equal(1, table.View(0).Station);
        Assert.All(table.View(0).Finds, f => Assert.True(f.Bag is -1 or 0 or 2 or 4));
    }

    [Fact]
    public void Who_takes_the_chair_of_somebody_convicted_does_not_pay_for_them()
    {
        var game = new Game(new[] { Bucket, Cheese, Bottle, Inkwell }, 4, true);
        game.Wait(10000);
        game.Open(Ana, Ana);
        Assert.True(game.Do(Ana, Ask.Take, Bucket));
        game.WaitFor(v => v.Stage == Stage.Voting);
        // The only large item, so it is always first.
        Assert.Equal((Bucket, Ana), (game.Table.View(Bia).TrialKind, game.Table.View(Bia).Accused));
        Assert.True(game.Do(Rui, Ask.Vote, Ana));
        game.Table.Leave(Ana, game.Now);
        Assert.True(game.Do(Bia, Ask.Vote, Ana));
        Assert.True(game.Do(3, Ask.Vote, Ana));
        Assert.Equal(Ana, game.Table.View(Bia).Accused);
        // Somebody who takes the empty seat is not that player.
        game.Table.Sit(Ana, 1, 1);
        Assert.Equal(PlayerView.None, game.Table.View(Ana).MyItem);
        Assert.False(game.Do(Ana, Ask.Vote, Bia));

        game.WaitFor(v => v.Verdicts.Count == 1);
        Assert.Equal(Ana, game.Table.View(Bia).Verdicts[0].Convicted);
        var found = game.Table.View(Bia).Finds.Select(f => f.Kind).ToList();
        game.WaitFor(v => v.Phase == Phase.Boarding);
        // Nobody votes again. The others get 1 for the right vote, and 1 if their item, which never left home, was not found.
        int Coins(int kind) => 1 + (found.Contains(kind) ? 0 : 1);
        Assert.Equal(new[] { 0, Coins(Cheese), Coins(Bottle), Coins(Inkwell) }, game.Table.View(Bia).Coins);
    }

    [Fact]
    public void Dirty_hands_show_when_seen_and_always_on_trial()
    {
        var game = new Game(new[] { Inkwell, Cheese }, 4, true);
        game.Wait(10000);
        Assert.False(game.Table.View(Bia).People[Ana].Stained);
        game.Open(Ana, Ana);
        Assert.True(game.Table.View(Ana).People[Ana].Stained);
        game.WaitFor(v => v.IsDark);
        Assert.False(game.Table.View(Bia).People[Ana].Stained);
        game.WaitFor(v => v.Stage == Stage.Discussion);
        Assert.True(game.Table.View(Bia).People[Ana].Stained);
        Assert.False(game.Table.View(Bia).People[Rui].Stained);
    }

    // The same bags in the same places, with the items of the first two players exchanged.
    private static (Game, Game) Twins(int first, int second, bool timed = false)
    {
        var others = Enumerable.Range(0, 6).Except(new[] { first, second }).Take(2).ToArray();
        var one = new Game(new[] { first, second, others[0], others[1] }, 4, timed);
        var two = new Game(new[] { second, first, others[0], others[1] }, 4, timed);
        Assert.Equal(one.Table.View(0).Bags, two.Table.View(0).Bags);
        one.Table.Night = two.Table.Night = 4321;
        return (one, two);
    }

    // Dirty hands are fair evidence of who carried what, so both get them before the worlds are compared.
    private static void BothTouch(Game one, Game two)
    {
        foreach (var game in new[] { one, two })
            foreach (var who in new[] { Ana, Rui }) game.Open(who, Bia);
    }

    private static void PlayTheSame(Game one, Game two, int seed, int[] viewers, int turns = 12000)
    {
        two.Now = one.Now;
        for (var i = 0; i < 4; i++)
        {
            one.Go(i, 5, 2.8f);
            two.Go(i, 5, 2.8f);
        }
        var random = new Random(seed);
        var done = 0;
        for (var turn = 0; turn < turns; turn++)
        {
            if (one.Table.View(Bia).Stage == Stage.Voting)
            {
                // The vote of the owner does not count. Which of the two that is differs between the worlds, so both vote alike.
                var alike = 2 + random.Next(2);
                var votes = new[] { alike, alike, random.Next(4), random.Next(4) };
                foreach (var game in new[] { one, two }) for (var i = 0; i < 4; i++) game.Do(i, Ask.Vote, votes[i]);
            }
            var who = random.Next(4);
            var what = random.Next(18);
            var index = random.Next(what == 2 ? TrainPlan.Doorways.Count : what < 2 || what is 11 or 13 or 14 ? 4 : what == 15 ? 3 : 6);
            var wait = random.Next(3) == 0 ? 2000 : 0;
            var results = new List<bool>();
            foreach (var game in new[] { one, two })
            {
                if (what < 2) game.GoToBag(who, index);
                if (what == 2) game.Go(who, TrainPlan.Doorways[index].X, TrainPlan.Doorways[index].Z);
                if (what == 8) GoToCounter(game, who);
                if (what is 11 or 13) game.Go(who, game.Where[index].X, game.Where[index].Z);
                if (what == 12 && game.Table.View(who).Rings.FindIndex(r => r.Now == BellNow.Ringing) is var at && at >= 0) GoToServe(game, who, game.Table.View(who).Rings[at]);
                results.Add(what switch
                {
                    < 2 => game.Do(who, Ask.OpenBag, index),
                    2 => game.Do(who, Ask.Door, index),
                    3 => game.Do(who, Ask.CloseBag),
                    < 6 => game.Do(who, Ask.Take, index),
                    < 8 => game.Do(who, Ask.Put),
                    8 => game.Do(who, Ask.TakeTray),
                    9 => game.Do(who, Ask.Cover),
                    10 => game.Do(who, Ask.Uncover),
                    11 => game.Do(who, Ask.Lift, index),
                    12 => game.Do(who, Ask.Serve),
                    13 => game.Do(who, Ask.Give, index),
                    14 => game.Do(who, Ask.Accept, game.Table.View(who).OfferFrom),
                    15 => game.Do(who, Ask.Noise, index),
                    16 => game.Do(who, Ask.Gesture, 1 + index % 3),
                    _ => game.Do(who, Ask.Say, Saying.Pack(Phrase.ItWas, index))
                });
                game.Wait(wait);
            }
            Assert.Equal(results[0], results[1]);
            if (results[0] && what is > 3 and < 8) done++;
            Assert.Equal(one.Table.View(Bia).Stage, two.Table.View(Bia).Stage);
            if (one.Table.View(Bia).Stage == Stage.Replay) return;
            foreach (var viewer in viewers)
                Assert.True(one.Table.View(viewer).ToBytes().SequenceEqual(two.Table.View(viewer).ToBytes()), $"player {viewer} can tell the worlds apart, turn {turn}");
        }
        if (turns >= 12000) Assert.True(done > 50, $"only {done} items changed place, so this proves little");
    }
}
