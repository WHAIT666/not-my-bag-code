using NotMyBag.Audio;
using NotMyBag.Client;
using NotMyBag.Host;
using NotMyBag.Match;

namespace NotMyBag.Rules.Tests;

/// <summary>What a screen could tell that its player did not see. Each came out of the review of 27 December. NMB_LONG=1 plays many more matches.</summary>
public partial class SecretsTests
{
    private static readonly bool IsLong = Environment.GetEnvironmentVariable("NMB_LONG") == "1";
    private static int Seeds(int many, int few) => IsLong ? many : few;

    private const int Ana = 0, Rui = 1, Bia = 2;
    private const int Cheese = 0, Bottle = 1, Inkwell = 2, Bucket = 3, Clock = 4, Chicken = 5, Alarm = 6, Fish = 7, Frog = 8, Coal = 9, Ham = 10, Bust = 11;

    public static IEnumerable<object[]> Pairs()
    {
        var pairs = new[] { (Cheese, Inkwell), (Bucket, Chicken), (Bottle, Clock), (Alarm, Frog), (Fish, Coal), (Ham, Bust) };
        foreach (var people in new[] { 5, 6 })
            foreach (var (first, second) in pairs)
                foreach (var special in new[] { Special.None, Special.Suspicious, Special.Dog, Special.Blackout })
                    yield return new object[] { people, first, second, special };
    }

    /// <summary>Two worlds that differ only in whose two items are, with five and six people, all twelve items, each special rule, somebody who watches and somebody who leaves.</summary>
    [Theory]
    [MemberData(nameof(Pairs))]
    public void Nobody_is_told_whose_an_item_is_in_a_full_train(int people, int first, int second, Special special)
    {
        var done = new System.Collections.Concurrent.ConcurrentDictionary<string, int>();
        Parallel.For(1, Seeds(41, 3), seed =>
        {
            World New(int a, int b) => new World(people, new[] { a, b }, seed, new RulesConfig { SpecialsFromStation = special == Special.None ? 0 : 1 }, special, watcher: true);
            var (one, two) = (New(first, second), New(second, first));
            Assert.Equal(one.Table.View(0).Bags, two.Table.View(0).Bags);
            one.Table.Night = two.Table.Night = 99;
            foreach (var world in new[] { one, two })
            {
                var swapped = world == two;
                world.Wait(10000);
                world.Move(swapped ? Rui : Ana, first, swapped ? Rui : Ana, Bia);
                world.Move(swapped ? Ana : Rui, second, swapped ? Ana : Rui, Bia);
                // Dirty hands are fair evidence, so both get them.
                foreach (var who in new[] { Ana, Rui }) world.Open(who, Bia);
                for (var i = 0; i < people; i++) world.Go(i, 5f, 2.8f);
            }
            two.Now = one.Now;
            var viewers = Enumerable.Range(2, people - 2).Append(Limits.WatcherSeat).ToArray();
            var random = new Random(seed * 1000 + people);
            var gone = -1;
            for (var turn = 0; turn < 6000; turn++)
            {
                var worlds = new[] { one, two };
                // Somebody else leaves in the middle, and a stranger may take the chair.
                if (gone < 0 && random.Next(400) == 0)
                {
                    gone = people - 1;
                    foreach (var world in worlds) world.Table.Leave(gone, world.Now);
                }
                else if (gone >= 0 && random.Next(400) == 0)
                    foreach (var world in worlds) world.Table.Sit(gone, 5f, 2.8f);
                Turn(worlds, random, Enumerable.Range(0, people).ToArray(), people, alike: true, done: done, quick: true);
                Assert.Equal(one.Table.View(Bia).Stage, two.Table.View(Bia).Stage);
                if (one.Table.View(Bia).Stage == Stage.Replay)
                {
                    // Until now nobody could tell. The replay must.
                    Assert.NotEqual(one.Table.View(Bia).ToBytes(), two.Table.View(Bia).ToBytes());
                    done.AddOrUpdate("stations", 1, (_, n) => n + 1);
                    return;
                }
                foreach (var viewer in viewers)
                {
                    var (a, b) = (one.Table.View(viewer), two.Table.View(viewer));
                    Assert.True(a.ToBytes().SequenceEqual(b.ToBytes()), $"seed {seed}, turn {turn}: seat {viewer} can tell the worlds apart: {World.Difference(a, b)}");
                }
            }
            Assert.Fail("the station never ended");
        });
        Enough(done, 100, "open", "take", "put", "tray", "door", "serve");
        Enough(done, 20, "accept", "lift");
        Enough(done, 1, "cover");
    }

    public static IEnumerable<object[]> PairsWithoutAClock() => Pairs().Where(p => (Special)p[3] == Special.None).Select(p => new[] { p[0], p[1], p[2] });

    /// <summary>The same without a clock.</summary>
    [Theory]
    [MemberData(nameof(PairsWithoutAClock))]
    public void Nobody_is_told_whose_any_of_the_twelve_items_is(int people, int first, int second)
    {
        var done = new System.Collections.Concurrent.ConcurrentDictionary<string, int>();
        Parallel.For(1, Seeds(5, 2), seed =>
        {
            World New(int a, int b) => new World(people, new[] { a, b }, seed, watcher: true, timed: false);
            var (one, two) = (New(first, second), New(second, first));
            Assert.Equal(one.Table.View(0).Bags, two.Table.View(0).Bags);
            foreach (var world in new[] { one, two })
            {
                var swapped = world == two;
                world.Move(swapped ? Rui : Ana, first, swapped ? Rui : Ana, Bia);
                world.Move(swapped ? Ana : Rui, second, swapped ? Ana : Rui, Bia);
                foreach (var who in new[] { Ana, Rui }) world.Open(who, Bia);
                for (var i = 0; i < people; i++) world.Go(i, 5f, 2.8f);
            }
            two.Now = one.Now;
            var viewers = Enumerable.Range(2, people - 2).Append(Limits.WatcherSeat).ToArray();
            var random = new Random(seed * 77 + people);
            for (var turn = 0; turn < 12000; turn++)
            {
                Turn(new[] { one, two }, random, Enumerable.Range(0, people).ToArray(), people, alike: true, done: done);
                foreach (var viewer in viewers)
                {
                    var (a, b) = (one.Table.View(viewer), two.Table.View(viewer));
                    Assert.True(a.ToBytes().SequenceEqual(b.ToBytes()), $"seed {seed}, turn {turn}: seat {viewer} can tell the worlds apart: {World.Difference(a, b)}");
                }
            }
        });
        Enough(done, 1000, "open", "take", "put", "door");
        Enough(done, 100, "tray", "cover", "accept", "lift");
    }

    private static readonly string[] Asked = { "open", "open", "door", "close", "take", "take", "put", "put", "tray", "cover", "uncover", "lift", "serve", "give", "accept", "return", "gesture", "noise", "say", "say" };

    /// <summary>One random thing, done alike in every world. It counts what the host accepted, to show how much a test really did.</summary>
    private static void Turn(World[] worlds, Random random, int[] actors, int people, bool alike = false, bool mayTalk = true, System.Collections.Concurrent.ConcurrentDictionary<string, int>? done = null, bool quick = false)
    {
        var lead = worlds[0];
        var stage = lead.Table.View(actors[0]).Stage;
        if (stage == Stage.Voting || stage == Stage.Guessing)
        {
            // The vote of the owner does not count, and which of the two that is differs between the worlds: so those two vote alike.
            var same = 2 + random.Next(people - 2);
            foreach (var who in actors)
            {
                var vote = alike && who < 2 ? same : random.Next(people);
                foreach (var world in worlds) world.Do(who, Ask.Vote, vote);
            }
        }
        var actor = actors[random.Next(actors.Length)];
        var what = random.Next(mayTalk ? 20 : 15);
        var seat = random.Next(people);
        var doorway = random.Next(TrainPlan.Doorways.Count);
        var small = random.Next(4);
        var wait = quick ? (random.Next(8) == 0 ? 2000 : random.Next(4) == 0 ? 250 : 0) : random.Next(3) == 0 ? 2000 : random.Next(3) == 0 ? 300 : 0;
        var contents = lead.Table.View(actor).Contents;
        var kind = contents.Count > 0 && random.Next(4) != 0 ? contents[random.Next(contents.Count)] : random.Next(12);
        var results = new List<bool>();
        foreach (var world in worlds)
        {
            var view = world.Table.View(actor);
            switch (what)
            {
                case 0: case 1: world.GoToBag(actor, seat); results.Add(world.Do(actor, Ask.OpenBag, seat)); break;
                case 2: world.Go(actor, TrainPlan.Doorways[doorway].X, TrainPlan.Doorways[doorway].Z); results.Add(world.Do(actor, Ask.Door, doorway)); break;
                case 3: results.Add(world.Do(actor, Ask.CloseBag)); break;
                case 4: case 5: results.Add(world.Do(actor, Ask.Take, kind)); break;
                case 6: case 7: results.Add(world.Do(actor, Ask.Put)); break;
                case 8: world.GoToCounter(actor); results.Add(world.Do(actor, Ask.TakeTray)); break;
                case 9: results.Add(world.Do(actor, Ask.Cover)); break;
                case 10: results.Add(world.Do(actor, Ask.Uncover)); break;
                case 11: world.Go(actor, world.Where[seat].X, world.Where[seat].Z); results.Add(world.Do(actor, Ask.Lift, seat)); break;
                case 12:
                    var ring = view.Rings.FindIndex(r => r.Now == BellNow.Ringing);
                    if (ring >= 0)
                    {
                        var (x, z) = TrainPlan.ServicePlace(view.Rings[ring].Room, view.Rings[ring].Kind);
                        world.Go(actor, x, z + 0.3f);
                    }
                    results.Add(world.Do(actor, Ask.Serve));
                    break;
                case 13: world.Go(actor, world.Where[seat].X, world.Where[seat].Z); results.Add(world.Do(actor, Ask.Give, seat)); break;
                case 14: results.Add(world.Do(actor, Ask.Accept, view.OfferFrom)); break;
                case 15: world.GoToCounter(actor); results.Add(world.Do(actor, Ask.ReturnTray)); break;
                case 16: results.Add(world.Do(actor, Ask.Gesture, 1 + small % 3)); break;
                case 17: results.Add(world.Do(actor, Ask.Noise, small)); break;
                case 18: results.Add(world.Do(actor, Ask.Say, Saying.Pack(Phrase.ItWas, seat))); break;
                default: results.Add(world.Do(actor, Ask.Say, Saying.Pack(Phrase.SawInRoom, seat, TrainPlan.BagRooms[small]))); break;
            }
            world.Wait(wait);
        }
        Assert.True(results.All(r => r == results[0]), $"the host answered differently to request {what} of seat {actor}");
        if (results[0]) done?.AddOrUpdate(Asked[what], 1, (_, n) => n + 1);
        if (!results[0]) return;

        // What people do next, so that a station is not all walking about: wait for the bag and use it, take what is offered, hide under the lid.
        var (next, index, by, name) = (Ask.Door, 0, actor, "");
        var mood = random.Next(4);
        if (what < 2 && mood != 0)
        {
            foreach (var world in worlds) world.Wait(2000 - Math.Min(wait, 2000));
            var view = lead.Table.View(actor);
            if (!view.IsBagOpen) return;
            if (view.Carried >= 0) (next, name) = (Ask.Put, "put");
            else if (view.Contents.Count > 0) (next, index, name) = (Ask.Take, view.Contents[random.Next(view.Contents.Count)], "take");
        }
        else if (what == 13 && mood != 0) (next, index, by, name) = (Ask.Accept, actor, seat, "accept");
        else if (what is 4 or 5 && mood >= 2 && lead.Table.View(actor).MyTray != Tray.None) (next, name) = (Ask.Cover, "cover");
        if (name == "") return;
        var answers = worlds.Select(world => world.Do(by, next, index)).ToList();
        Assert.True(answers.All(r => r == answers[0]), $"the host answered differently to {next} of seat {by}");
        if (answers[0]) done?.AddOrUpdate(name, 1, (_, n) => n + 1);
    }

    private static string Told(System.Collections.Concurrent.ConcurrentDictionary<string, int> done) => string.Join(", ", done.OrderBy(d => d.Key).Select(d => $"{d.Key} {d.Value}"));

    private static void Enough(System.Collections.Concurrent.ConcurrentDictionary<string, int> done, int least, params string[] kinds)
    {
        if (!IsLong) return;
        foreach (var kind in kinds) Assert.True(done.GetValueOrDefault(kind) >= least, $"only {done.GetValueOrDefault(kind)} of '{kind}' were accepted, so this proves little: {Told(done)}");
    }

    /// <summary>Taking an item out and putting it back behind closed doors leaves no trace until the replay.</summary>
    [Theory]
    [InlineData(Bottle)]
    [InlineData(Bust)]
    [InlineData(Cheese)]
    [InlineData(Fish)]
    [InlineData(Ham)]
    public void What_was_put_back_behind_closed_doors_leaves_no_trace(int kind)
    {
        Parallel.For(1, Seeds(25, 6), seed =>
        {
            const int people = 5;
            // Nothing that rings, so that the worlds cannot drift apart by the rules themselves.
            var kinds = new[] { kind }.Concat(new[] { Bottle, Inkwell, Bucket, Chicken, Coal, Bust }.Where(k => k != kind)).Take(people).ToArray();
            var worlds = new[] { new World(people, kinds, seed), new World(people, kinds, seed) };
            foreach (var world in worlds)
            {
                world.Wait(10000);
                var room = world.Table.View(0).Bags[Ana].Room;
                world.GoToBag(Ana, Ana);
                world.Shut(Rui, room);
                var far = TrainPlan.Rooms[room].CentreX < TrainPlan.Length / 2 ? TrainPlan.Length - 0.5f : 0.5f;
                for (var i = 1; i < people; i++) world.Go(i, far, 1f);
            }
            var secret = worlds[1];
            Assert.True(secret.Do(Ana, Ask.OpenBag, Ana));
            foreach (var world in worlds) world.Wait(2000);
            Assert.True(secret.Do(Ana, Ask.Take, kind));
            foreach (var world in worlds) world.Wait(700);
            Assert.True(secret.Do(Ana, Ask.Put));
            Assert.True(secret.Do(Ana, Ask.CloseBag));
            var others = Enumerable.Range(1, people - 1).ToArray();
            var random = new Random(seed);
            for (var turn = 0; turn < 6000; turn++)
            {
                Assert.Equal(worlds[0].Table.View(Bia).Stage, worlds[1].Table.View(Bia).Stage);
                if (worlds[0].Table.View(Bia).Stage == Stage.Replay)
                {
                    // The replay tells what she did, and only the replay.
                    Assert.Equal("Moves", World.Difference(worlds[0].Table.View(Bia), worlds[1].Table.View(Bia)).Split('=')[0]);
                    return;
                }
                Compare(worlds, others, $"kind {kind}, seed {seed}, turn {turn}");
                Turn(worlds, random, others, people);
            }
            Assert.Fail("the station never ended");
        });
    }

    private static void Compare(World[] worlds, int[] viewers, string when, Func<PlayerView, PlayerView>? mask = null)
    {
        foreach (var viewer in viewers)
        {
            var (a, b) = (worlds[0].Table.View(viewer), worlds[1].Table.View(viewer));
            if (mask != null) (a, b) = (mask(a), mask(b));
            Assert.True(a.ToBytes().SequenceEqual(b.ToBytes()), $"{when}: seat {viewer} can tell the worlds apart: {World.Difference(a, b)}");
        }
    }

    /// <summary>What somebody does in the open changes only what the rules let others see of that person.</summary>
    [Fact]
    public void What_is_done_in_the_open_shows_only_on_that_person()
    {
        Parallel.For(1, Seeds(41, 3), seed =>
        {
            const int people = 5, hidden = 4;
            var kinds = new[] { Bottle, Cheese, Inkwell, Bucket, Chicken };
            var worlds = new[] { new World(people, kinds, seed), new World(people, kinds, seed) };
            var room = worlds[0].Table.View(0).Bags[Ana].Room;
            // The one who must see nothing: in a cabin of another carriage, or the last room, with its doors shut.
            var away = room <= TrainPlan.Cabin3 ? TrainPlan.Bunks : TrainPlan.Cabin1;
            foreach (var world in worlds)
            {
                world.Wait(10000);
                world.Shut(hidden, away);
                world.Go(hidden, TrainPlan.Rooms[away].CentreX, TrainPlan.Rooms[away].CentreZ);
                for (var i = 0; i < hidden; i++) world.GoToBag(i, Ana);
            }
            var secret = worlds[1];
            var random = new Random(seed);
            PlayerView Mask(PlayerView view)
            {
                view.People[Ana] = default;
                // A latch is heard five metres away, by rule.
                (view.Shaking, view.TraysLeft, view.HeardAt, view.Latches) = (0, 0, 0, 0);
                return view;
            }
            for (var turn = 0; turn < 400 && secret.Now < secret.Brake - 3000; turn++)
            {
                var view = secret.Table.View(Ana);
                switch (random.Next(9))
                {
                    case 0:
                        var bag = random.Next(people);
                        // Not in the room of whoever must see nothing, nor where the latch would be heard through the wall.
                        var (bx, bz) = secret.BagPlace(bag);
                        if (secret.Table.View(0).Bags[bag].Room == away || MathF.Abs(bx - TrainPlan.Rooms[away].CentreX) < 9f) break;
                        secret.GoToBag(Ana, bag);
                        secret.Do(Ana, Ask.OpenBag, bag);
                        break;
                    case 1: if (view.Contents.Count > 0) secret.Do(Ana, Ask.Take, view.Contents[random.Next(view.Contents.Count)]); break;
                    case 2: secret.Do(Ana, Ask.Put); break;
                    case 3: secret.Do(Ana, Ask.CloseBag); break;
                    case 4: secret.GoToCounter(Ana); secret.Do(Ana, Ask.TakeTray); break;
                    case 5: secret.Do(Ana, Ask.Cover); break;
                    case 6: secret.Do(Ana, Ask.Uncover); break;
                    case 7: secret.GoToCounter(Ana); secret.Do(Ana, Ask.ReturnTray); break;
                    default: secret.GoToBag(Ana, Ana); break;
                }
                var wait = random.Next(2) == 0 ? 2000 : 250;
                foreach (var world in worlds) world.Wait(wait);
                Compare(worlds, new[] { Rui, Bia, 3 }, $"seed {seed}, turn {turn}, watching", Mask);
                Compare(worlds, new[] { hidden }, $"seed {seed}, turn {turn}, behind doors");
            }
        });
    }

    /// <summary>Rule 39: what is done in the dark is not seen when the light comes back.</summary>
    [Theory]
    [InlineData(false, 1500)]
    [InlineData(false, 800)]
    [InlineData(false, 300)]
    [InlineData(true, 1500)]
    [InlineData(true, 800)]
    [InlineData(true, 300)]
    public void What_is_done_in_the_dark_stays_there_when_the_light_comes_back(bool passes, int beforeTheEnd)
    {
        var worlds = new[] { new World(4, new[] { Bottle, Inkwell, Bucket, Chicken }, 3), new World(4, new[] { Bottle, Inkwell, Bucket, Chicken }, 3) };
        foreach (var world in worlds)
        {
            world.Wait(10000);
            world.GoToCounter(Ana);
            Assert.True(world.Do(Ana, Ask.TakeTray));
            world.Open(Ana, Ana);
            Assert.True(world.Do(Ana, Ask.Take, Bottle));
            // In both worlds the soup is already gone, so that the tray is the same afterwards.
            Assert.True(world.Do(Ana, Ask.Cover));
            Assert.True(world.Do(Ana, Ask.Uncover));
            Assert.True(world.Do(Ana, Ask.CloseBag));
            world.Go(Rui, world.Where[Ana].X, world.Where[Ana].Z - 0.8f);
            world.Go(Bia, world.Where[Ana].X, world.Where[Ana].Z - 1.6f);
            world.Go(3, world.Where[Ana].X, world.Where[Ana].Z - 1.2f);
            world.Wait(world.TunnelEnd - beforeTheEnd - world.Now);
            Assert.True(world.Table.View(Bia).IsDark);
        }
        var secret = worlds[1];
        if (passes)
        {
            Assert.True(secret.Do(Ana, Ask.Give, Rui));
            Assert.True(secret.Do(Rui, Ask.Accept, Ana));
            Assert.True(secret.Do(Rui, Ask.Give, Ana));
            Assert.True(secret.Do(Ana, Ask.Accept, Rui));
        }
        else
        {
            Assert.True(secret.Do(Ana, Ask.Cover));
            Assert.True(secret.Do(Ana, Ask.Uncover));
        }
        // The same again for whoever did it.
        Assert.Equal(worlds[0].Table.View(Ana).Carried, secret.Table.View(Ana).Carried);
        Assert.Equal(worlds[0].Table.View(Ana).MyTray, secret.Table.View(Ana).MyTray);
        Compare(worlds, new[] { Bia, 3 }, "still dark");
        for (var ms = 0; ms < beforeTheEnd + 2000; ms += 50)
        {
            foreach (var world in worlds) world.Wait(50);
            Compare(worlds, new[] { Bia, 3 }, $"{(passes ? "handed over" : "covered")} {beforeTheEnd} ms before the light, {ms + 50} ms later");
        }
    }

    /// <summary>Walls hide a hand in a bag from somebody 20 m away, and so does the phrase of the trial.</summary>
    [Fact]
    public void A_phrase_never_says_what_a_wall_hid()
    {
        for (var seed = 1; ; seed++)
        {
            Assert.True(seed < 200, "no deal with a bag in the last room");
            var world = new World(4, new[] { Bottle, Inkwell, Bucket, Chicken }, seed);
            var bags = world.Table.View(0).Bags;
            if (bags[Ana].Room != TrainPlan.Bunks) continue;
            world.Wait(10000);
            var cabin = TrainPlan.Rooms[TrainPlan.Cabin1];
            world.Go(Bia, cabin.X0 + 0.5f, cabin.Z1 - 0.5f);
            var witness = new Witness();
            witness.See(world.Table.View(Bia), Bia, _ => true);
            world.GoToBag(Rui, Ana);
            var (x, z) = world.BagPlace(Ana);
            var metres = MathF.Sqrt((x - world.Where[Bia].X) * (x - world.Where[Bia].X) + (z - world.Where[Bia].Z) * (z - world.Where[Bia].Z));
            Assert.True(metres > 20f);
            Assert.True(world.Do(Rui, Ask.OpenBag, Ana));
            for (var i = 0; i < 30; i++)
            {
                world.Wait(100);
                witness.See(world.Table.View(Bia), Bia, _ => true);
            }
            var seen = world.Table.View(Bia);
            var trial = PlayerView.FromBytes(seen.ToBytes());
            (trial.Phase, trial.Stage, trial.Accused, trial.TrialKind) = (Phase.Braked, Stage.Discussion, Ana, Bottle);
            var first = witness.Three(trial, Bia)[0];
            Assert.False(seen.People[Rui].AtBag == Ana || (first.Phrase == Phrase.SawInRoom && first.About == Rui),
                $"{metres:F0} m away, behind walls, Bia is told that Rui is at the bag ({seen.People[Rui].AtBag}), or offered {first.Phrase} about {first.About}");
            return;
        }
    }

    /// <summary>After the brake no bag shakes any more.</summary>
    [Fact]
    public void No_bag_shakes_after_the_brake()
    {
        var world = new World(4, new[] { Chicken, Bottle, Inkwell, Bucket }, 5);
        world.Wait(10000);
        // Rui takes the hen out of her bag and puts it back: now it is awake.
        world.Open(Rui, Ana);
        Assert.True(world.Do(Rui, Ask.Take, Chicken));
        Assert.True(world.Do(Rui, Ask.Put));
        Assert.True(world.Do(Rui, Ask.CloseBag));
        world.WaitFor(v => v.Stage == Stage.Discussion);
        var trial = TrainPlan.Rooms[TrainPlan.Restaurant];
        for (var i = 0; i < 4; i++) world.Go(i, trial.CentreX, trial.CentreZ);
        world.Wait(100);
        Assert.Equal(0, world.Table.View(Bia).Shaking);
    }

    /// <summary>A view of another version never passes for one of this version, except with more at the end.</summary>
    [Fact]
    public void A_view_of_another_version_throws()
    {
        var world = new World(4, new[] { Bottle, Inkwell, Bucket, Chicken }, 1);
        world.Wait(15000);
        var bytes = world.Table.View(Ana).ToBytes();
        // A newer host that sends one more number at the end: the older game reads it and never knows.
        var longer = bytes.Concat(new byte[] { 7, 7 }).ToArray();
        var read = PlayerView.FromBytes(longer);
        Assert.NotEqual(longer.Length, read.ToBytes().Length);
        // An older host, without the last number: this one at least throws.
        Assert.ThrowsAny<Exception>(() => PlayerView.FromBytes(bytes.Take(bytes.Length - 2).ToArray()));
        // One byte more in the middle (a new field of each person) gives another match altogether, and no error.
        var shifted = bytes.Take(8).Concat(new byte[] { 0 }).Concat(bytes.Skip(8)).ToArray();
        string? problem = null;
        try { var wrong = PlayerView.FromBytes(shifted); problem = World.Difference(world.Table.View(Ana), wrong); }
        catch (Exception e) { problem = "throws " + e.GetType().Name; }
        Assert.True(problem!.StartsWith("throws"), "a view with one byte more in the middle was read without any error, as: " + problem);
    }
    /// <summary>Leaving during the vote and coming back does not wipe a fine.</summary>
    [Fact]
    public void Leaving_and_coming_back_does_not_wipe_a_fine()
    {
        int[] Station(bool dodges)
        {
            var world = new World(4, new[] { Bucket, Bottle, Inkwell, Cheese }, 2, named: true);
            world.Wait(10000);
            world.Open(Ana, Ana);
            Assert.True(world.Do(Ana, Ask.Take, Bucket));
            world.WaitFor(v => v.Stage == Stage.Voting);
            // The only large item, so it is tried first: found in her hands.
            Assert.Equal((Bucket, Ana), (world.Table.View(Bia).TrialKind, world.Table.View(Bia).Accused));
            foreach (var voter in new[] { Rui, Bia, 3 }) Assert.True(world.Do(voter, Ask.Vote, Ana));
            if (dodges)
            {
                world.Table.Leave(Ana, world.Now);
                world.Wait(1000);
                world.Table.Sit(Ana, 5f, 2.8f, "steam-0");
            }
            world.WaitFor(v => v.Verdicts.Count == 1);
            Assert.Equal(Ana, world.Table.View(Bia).Verdicts[0].Convicted);
            world.WaitFor(v => v.Phase == Phase.Boarding && v.Station == 2);
            // She is back in the game.
            Assert.NotEqual(PlayerView.None, world.Table.View(Ana).MyItem);
            return world.Table.View(Bia).Coins.ToArray();
        }
        var (stays, dodges) = (Station(false), Station(true));
        Assert.Equal(-3, stays[Ana]);
        Assert.True(dodges[Ana] <= stays[Ana], $"Ana pays {stays[Ana]} if she stays and {dodges[Ana]} if she leaves and comes back");
    }
    /// <summary>A place that is not a number is not believed, not even while boarding.</summary>
    [Fact]
    public void A_place_that_is_not_a_number_is_not_believed()
    {
        var world = new World(4, new[] { Alarm, Bottle, Inkwell, Cheese }, 2, fastest: 7400);
        world.Wait(5000);
        world.Table.MoveTo(Ana, float.NaN, float.NaN, world.Now);
        world.Wait(6000);
        Assert.Equal(Phase.Journey, world.Table.View(Bia).Phase);
        // An honest game says where it is, thirty times a second.
        for (var i = 0; i < 300; i++)
        {
            world.Wait(33);
            world.Table.MoveTo(Ana, 5f, 2.8f, world.Now);
        }
        var seats = world.Secret<Array>("_seats");
        var x = (float)seats.GetValue(Ana)!.GetType().GetField("X")!.GetValue(seats.GetValue(Ana))!;
        Assert.False(float.IsNaN(x), "the table still has Ana nowhere");
    }
    /// <summary>A latch that is only heard has no name.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_latch_has_no_name(bool inTheTunnel)
    {
        for (var seed = 1; ; seed++)
        {
            Assert.True(seed < 300, "no deal with a bag against the wall of the next cabin");
            var world = new World(4, new[] { Bottle, Inkwell, Bucket, Chicken }, seed);
            var bag = world.Table.View(0).Bags[Ana];
            if (bag.Room != TrainPlan.Cabin1 || bag.Place != 1) continue;
            world.Wait(10000);
            if (inTheTunnel) world.Wait(world.TunnelEnd - 6000 - world.Now); else world.Shut(3, TrainPlan.Cabin1);
            var (x, z) = world.BagPlace(Ana);
            // On the other side of the wall between the two cabins.
            world.Go(Bia, TrainPlan.Rooms[TrainPlan.Cabin2].X0 + 0.6f, z - 0.7f);
            world.GoToBag(Rui, Ana);
            var witness = new Witness();
            Assert.True(world.Do(Rui, Ask.OpenBag, Ana));
            for (var i = 0; i < 25; i++)
            {
                world.Wait(100);
                witness.See(world.Table.View(Bia), Bia, _ => true);
                Assert.Equal(inTheTunnel, world.Table.View(Bia).IsDark);
            }
            var trial = PlayerView.FromBytes(world.Table.View(Bia).ToBytes());
            (trial.Phase, trial.Stage, trial.Accused, trial.TrialKind) = (Phase.Braked, Stage.Discussion, Ana, Bottle);
            var first = witness.Three(trial, Bia)[0];
            Assert.False(first.Phrase == Phrase.SawInRoom && first.About == Rui, inTheTunnel ? "in the dark" : "behind a wall");
            return;
        }
    }

    private static List<string> Heard(World world, int viewer) =>
        Cues.Going(world.Table.View(viewer), viewer, seat => TrainPlan.RoomAt(world.Where[seat].X, world.Where[seat].Z)).Select(h => h.Cue.Sound).Order().ToList();

    /// <summary>On trial nobody hears whether an item ever left its first bag.</summary>
    [Fact]
    public void On_trial_nobody_hears_whether_an_item_ever_left_its_bag()
    {
        for (var seed = 1; ; seed++)
        {
            Assert.True(seed < 300, "no seed in which the inspector opens that bag");
            var worlds = new[] { new World(4, new[] { Chicken, Bottle, Inkwell, Cheese }, seed), new World(4, new[] { Chicken, Bottle, Inkwell, Cheese }, seed) };
            foreach (var world in worlds)
            {
                world.Wait(10000);
                var room = world.Table.View(0).Bags[Ana].Room;
                world.Shut(Rui, room);
                var far = TrainPlan.Rooms[room].CentreX < TrainPlan.Length / 2 ? TrainPlan.Length - 0.5f : 0.5f;
                foreach (var other in new[] { Ana, Bia, 3 }) world.Go(other, far, 1f);
                world.Open(Rui, Ana);
                if (world == worlds[1])
                {
                    Assert.True(world.Do(Rui, Ask.Take, Chicken));
                    Assert.True(world.Do(Rui, Ask.Put));
                }
                Assert.True(world.Do(Rui, Ask.CloseBag));
                // He opens the doors again and leaves, as anybody would.
                for (var d = 0; d < TrainPlan.Doorways.Count; d++)
                    if ((world.Table.View(0).ClosedDoors >> d & 1) != 0)
                    {
                        world.Go(Rui, TrainPlan.Doorways[d].X, TrainPlan.Doorways[d].Z);
                        Assert.True(world.Do(Rui, Ask.Door, d));
                    }
                world.Go(Rui, far, 1f);
                world.WaitFor(v => (v.Stage == Stage.Discussion && v.TrialKind == Chicken) || v.Stage == Stage.Replay);
            }
            if (worlds.Any(w => w.Table.View(Bia).Stage == Stage.Replay || w.Table.View(Bia).Accused != Ana)) continue;
            var trial = TrainPlan.Rooms[TrainPlan.Restaurant];
            foreach (var world in worlds)
            {
                for (var i = 0; i < 4; i++) world.Go(i, trial.CentreX, trial.CentreZ);
                world.Wait(100);
            }
            Assert.True(Heard(worlds[0], Bia).SequenceEqual(Heard(worlds[1], Bia)),
                $"[{string.Join(", ", Heard(worlds[0], Bia))}] or [{string.Join(", ", Heard(worlds[1], Bia))}]");
            return;
        }
    }

    /// <summary>From the brake to the replay only the sounds of the trial are left.</summary>
    [Fact]
    public void Only_the_trial_sounds_on_trial()
    {
        var heard = new System.Collections.Concurrent.ConcurrentDictionary<string, int>();
        Parallel.For(1, Seeds(41, 3), seed =>
        {
            var crowd = new Crowd(5, seed, new RulesConfig { Stations = 3 });
            var trial = TrainPlan.Rooms[TrainPlan.Restaurant];
            var before = crowd.Table.View(Bia);
            while (crowd.Table.View(0).Phase != Phase.Final)
            {
                crowd.Step(100);
                // The game sits everybody at the table.
                if (crowd.Table.View(0).Phase == Phase.Braked) for (var i = 0; i < 5; i++) crowd.Table.MoveTo(i, trial.CentreX, trial.CentreZ, crowd.Now);
                var now = crowd.Table.View(Bia);
                if (now.Phase == Phase.Braked && before.Phase == Phase.Braked)
                {
                    foreach (var cue in Cues.Between(before, now, Bia)) heard.AddOrUpdate(cue.Sound, 1, (_, n) => n + 1);
                    foreach (var held in Cues.Going(now, Bia, _ => TrainPlan.Restaurant)) heard.AddOrUpdate(held.Cue.Sound, 1, (_, n) => n + 1);
                }
                before = now;
            }
        });
        // Of the trial, or fair there: what somebody was caught with still clucks in their hands.
        var fair = new[] { "inspector_", "trial_", "item_down_", "music_trial", "train_idle_loop", "replay_", "voice_", "item_chicken", "item_frog", "item_bucket" };
        var strange = heard.Where(h => !fair.Any(f => h.Key.StartsWith(f))).OrderBy(h => h.Key).Select(h => $"{h.Key} ({h.Value})").ToList();
        Assert.True(strange.Count == 0, "still heard on trial: " + string.Join(", ", strange));
    }

    /// <summary>Whoever comes back during the replay still sees what the station gave or cost.</summary>
    [Fact]
    public void Whoever_comes_back_during_the_replay_still_sees_their_coins()
    {
        var world = new World(4, new[] { Bucket, Bottle, Inkwell, Cheese }, 2, new RulesConfig { Stations = 2 }, named: true);
        world.Wait(10000);
        world.Open(Ana, Ana);
        Assert.True(world.Do(Ana, Ask.Take, Bucket));
        world.WaitFor(v => v.Stage == Stage.Voting);
        foreach (var voter in new[] { Rui, Bia, 3 }) Assert.True(world.Do(voter, Ask.Vote, Ana));
        world.WaitFor(v => v.Stage == Stage.Replay);
        world.Wait(1000);
        world.Table.Leave(Ana, world.Now);
        world.Wait(1000);
        world.Table.Sit(Ana, 5f, 2.8f, "steam-0");
        world.WaitFor(v => v.Phase == Phase.Boarding && v.Station == 2);
        var shown = world.Table.View(Bia).Coins[Ana];
        world.WaitFor(v => v.Phase == Phase.Final);
        var end = world.Table.View(Bia);
        Assert.True(shown + end.Coins[Ana] == end.Totals[Ana], $"{shown} and {end.Coins[Ana]} do not add up to {end.Totals[Ana]}");
    }
}
