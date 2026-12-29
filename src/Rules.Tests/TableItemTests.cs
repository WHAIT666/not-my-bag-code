using NotMyBag.Client;
using NotMyBag.Host;
using NotMyBag.Match;

namespace NotMyBag.Rules.Tests;

public partial class TableTests
{
    // The view without the cloud, which everybody may see.
    private static byte[] WithoutSmell(PlayerView view)
    {
        view.People = view.People.Select(p => { p.Smells = false; return p; }).ToList();
        return view.ToBytes();
    }

    /// <summary>Everybody starts with their own item in their own bag, so a trait that showed there would name the owner.</summary>
    [Theory]
    [InlineData(Cheese)]
    [InlineData(Clock)]
    [InlineData(Chicken)]
    public void A_trait_sleeps_until_the_item_leaves_its_first_bag(int kind)
    {
        var game = new Game(new[] { kind, Bottle }, 4, true);
        var none = new Game(new[] { Bucket, Bottle }, 4, true);
        foreach (var g in new[] { game, none })
        {
            g.WaitFor(v => v.Phase == Phase.Journey);
            g.Open(Rui, Ana);
            g.Wait(18100);
            g.Watch(Bia, Rui);
            Assert.Equal((0, 0), (g.Table.View(Bia).Shaking, g.Table.View(Bia).Sounds.Count));
        }
        Assert.True(game.Do(Rui, Ask.Take, kind));
        Assert.Equal(kind == Cheese, game.Table.View(Bia).People[Rui].Smells);
        Assert.True(game.Do(Rui, Ask.Put));
        Assert.False(game.Table.View(Bia).People[Rui].Smells);
        Assert.Equal(kind == Chicken ? 1 << Ana : 0, game.Table.View(Bia).Shaking);
        game.Go(Bia, game.Where[Rui].X, game.Where[Rui].Z);
        var room = TrainPlan.RoomAt(game.Where[Rui].X, game.Where[Rui].Z);
        var before = game.Table.View(Bia).Lamps.Where(l => l.Room == room).Sum(l => l.Points);
        var heard = 0;
        while (game.Now < 10000 + 40100)
        {
            game.Wait(100);
            heard = Math.Max(heard, game.Table.View(Bia).Sounds.Count(s => s.Kind == NoiseKind.Item));
        }
        Assert.Equal(kind == Clock ? 1 : 0, heard);
        // Before the notice it counts for that draw, and after it for the next.
        if (kind == Clock && game.Table.View(Bia).NoticeBag < 0) Assert.Equal(before + 1, game.Table.View(Bia).Lamps.Where(l => l.Room == room).Sum(l => l.Points));
    }

    [Fact]
    public void A_smell_goes_through_the_coat_and_the_lid()
    {
        var game = new Game(new[] { Cheese, Bottle });
        GoToCounter(game, Ana);
        Assert.True(game.Do(Ana, Ask.TakeTray));
        game.Open(Ana, Ana);
        game.Watch(Bia, Ana);
        Assert.False(game.Table.View(Bia).People[Ana].Smells);
        Assert.True(game.Do(Ana, Ask.Take, Cheese));
        Assert.True(game.Table.View(Bia).People[Ana].Smells);
        Assert.True(game.Do(Ana, Ask.Cover));
        game.Wait(1500);
        Assert.True(game.Table.View(Bia).People[Ana].Smells);
        Assert.Equal(PlayerView.None, game.Table.View(Bia).People[Ana].OnTray);
    }

    [Fact]
    public void An_item_goes_from_hand_to_hand_only_if_the_other_accepts()
    {
        var game = new Game(new[] { Bottle, Bucket });
        Assert.False(game.Do(Ana, Ask.Give, Rui));      // nothing to give
        game.Open(Ana, Ana);
        Assert.True(game.Do(Ana, Ask.Take, Bottle));
        game.Go(Rui, game.Where[Ana].X, game.Where[Ana].Z - 2f);
        Assert.False(game.Do(Ana, Ask.Give, Rui));      // too far
        game.Go(Rui, game.Where[Ana].X, game.Where[Ana].Z - 1f);
        Assert.False(game.Do(Rui, Ask.Accept, Ana));    // nobody offered
        Assert.False(game.Do(Ana, Ask.Give, Ana));
        Assert.True(game.Do(Ana, Ask.Give, Rui));
        Assert.Equal((Rui, Ana), (game.Table.View(Ana).MyOffer, game.Table.View(Rui).OfferFrom));
        Assert.Equal((PlayerView.None, PlayerView.None), (game.Table.View(Bia).MyOffer, game.Table.View(Bia).OfferFrom));
        Assert.False(game.Do(Bia, Ask.Accept, Ana));
        game.Wait(5000);
        Assert.False(game.Do(Rui, Ask.Accept, Ana));    // it ran out
        Assert.Equal(PlayerView.None, game.Table.View(Ana).MyOffer);
        Assert.True(game.Do(Ana, Ask.Give, Rui));
        Assert.True(game.Do(Rui, Ask.Accept, Ana));
        Assert.Equal((PlayerView.None, Bottle), (game.Table.View(Ana).Carried, game.Table.View(Rui).Carried));
        game.Watch(Bia, Ana);
        var seen = game.Table.View(Bia);
        Assert.Equal((Rui, PlayerView.None), (seen.People[Ana].GaveTo, seen.People[Rui].InHand));
        game.Wait(1000);
        Assert.Equal(PlayerView.None, game.Table.View(Bia).People[Ana].GaveTo);
    }

    /// <summary>A full coat must look like any other refusal.</summary>
    [Fact]
    public void Nobody_learns_that_a_coat_is_full_by_offering()
    {
        var games = new[] { new Game(new[] { Inkwell, Bottle }), new Game(new[] { Inkwell, Bottle }) };
        foreach (var game in games)
        {
            game.Open(Rui, Rui);
            if (game == games[0]) Assert.True(game.Do(Rui, Ask.Take, Bottle));
            Assert.True(game.Do(Rui, Ask.CloseBag));
            game.Open(Ana, Ana);
            Assert.True(game.Do(Ana, Ask.Take, Inkwell));
            game.Go(Rui, game.Where[Ana].X, game.Where[Ana].Z - 1f);
            Assert.True(game.Do(Ana, Ask.Give, Rui));
        }
        Assert.Equal(games[0].Table.View(Ana).ToBytes(), games[1].Table.View(Ana).ToBytes());
        Assert.False(games[0].Do(Rui, Ask.Accept, Ana));
        Assert.Equal(games[0].Table.View(Ana).ToBytes(), games[1].Table.View(Ana).ToBytes());
    }

    [Fact]
    public void A_noise_is_heard_near_and_counts_in_rooms_with_bags()
    {
        var game = new Game(new[] { Bottle, Bucket }, 4, true);
        game.WaitFor(v => v.Phase == Phase.Journey);
        var room = game.Table.View(Ana).Bags[Ana].Room;
        game.GoToBag(Ana, Ana);
        game.Go(Rui, game.Where[Ana].X, game.Where[Ana].Z);
        game.Go(Bia, room <= TrainPlan.Cabin3 ? TrainPlan.Length - 0.5f : 0.5f, 1f);
        Assert.True(game.Do(Ana, Ask.Noise, (int)NoiseKind.Whistle));
        Assert.Equal((NoiseKind.Whistle, Ana), game.Table.View(Rui).Sounds.Select(s => (s.Kind, s.Who)).Single());
        Assert.Empty(game.Table.View(Bia).Sounds);
        game.Go(Bia, game.Where[Ana].X, game.Where[Ana].Z);
        Assert.Empty(game.Table.View(Bia).Sounds);      // coming closer does not bring it back
        Assert.Equal((room, 1), game.Table.View(Rui).Lamps.Select(l => (l.Room, l.Points)).Single());
        Assert.Equal((1, 0), (game.Table.View(Ana).MyNoise, game.Table.View(Rui).MyNoise));
        game.Wait(1000);
        Assert.Empty(game.Table.View(Rui).Sounds);
        Assert.True(game.Do(Ana, Ask.Noise, (int)NoiseKind.Knock));     // heard, but too soon to count
        Assert.Equal(2, game.Table.View(Rui).Sounds.Single().Id);
        Assert.Equal(1, game.Table.View(Bia).Sounds.Single().Id);       // the first one was too far away, and nothing says so
        Assert.Equal(1, game.Table.View(Ana).MyNoise);
        Assert.False(game.Do(Ana, Ask.Noise, (int)NoiseKind.Item));     // only things do that
        Assert.False(game.Do(Ana, Ask.Noise, -1));
        game.WaitFor(v => v.NoticeBag >= 0);
        Assert.Empty(game.Table.View(Rui).Lamps);
        // Behind closed doors: heard, but not seen by whom.
        game.Go(Ana, 1f, 1f);
        game.Go(Rui, TrainPlan.Rooms[TrainPlan.Cabin1].CentreX, 3f);
        foreach (var d in Enumerable.Range(0, TrainPlan.Doorways.Count).Where(d => TrainPlan.Doorways[d].A == TrainPlan.Cabin1 || TrainPlan.Doorways[d].B == TrainPlan.Cabin1))
        {
            game.Go(Bia, TrainPlan.Doorways[d].X + 0.2f, TrainPlan.Doorways[d].Z + 0.2f);
            Assert.True(game.Do(Bia, Ask.Door, d));
        }
        Assert.True(game.Do(Ana, Ask.Noise, (int)NoiseKind.Shout));
        Assert.Equal(PlayerView.None, game.Table.View(Rui).Sounds.Single().Who);
    }

    [Fact]
    public void A_phrase_reaches_only_those_who_would_hear_a_voice()
    {
        var game = new Game(new[] { Bottle, Bucket }, 4, true);
        game.Go(Ana, 5f, 1f);
        game.Go(Rui, 12.5f, 1f);
        game.Go(Bia, 14f, 1f);
        game.Go(3, 6.5f, 1f);
        game.WaitFor(v => v.Phase == Phase.Journey);
        Assert.True(game.Do(Ana, Ask.Say, Saying.Pack(Phrase.ItWas, Bia)));
        var line = game.Table.View(Rui).Lines.Single();
        Assert.Equal((1, Ana, Phrase.ItWas, Bia, PlayerView.None), (line.Id, line.Who, line.Phrase, line.About, line.Room));
        Assert.Empty(game.Table.View(Bia).Lines);
        Assert.False(game.Do(Ana, Ask.Say, Saying.Pack(Phrase.NotMine)));       // too soon
        game.Wait(1500);
        foreach (var wrong in new[] { Saying.Pack(Phrase.ItWas), Saying.Pack(Phrase.ItWas, Ana), Saying.Pack(Phrase.ItWas, 5), Saying.Pack(Phrase.NotMine, Bia), Saying.Pack(Phrase.SawInRoom, Bia), Saying.Pack(Phrase.SawInRoom, Bia, 99), 200, -1 })
            Assert.False(game.Do(Ana, Ask.Say, wrong));
        game.Go(Bia, 8f, 1f);
        Assert.True(game.Do(Ana, Ask.Say, Saying.Pack(Phrase.NotMine)));
        Assert.Equal((2, 1), (game.Table.View(Rui).Lines.Single().Id, game.Table.View(Bia).Lines.Single().Id));
        game.WaitFor(v => v.IsDark);
        Assert.True(game.Do(Ana, Ask.Say, Saying.Pack(Phrase.Careful)));
        Assert.Empty(game.Table.View(Bia).Lines);
        Assert.Single(game.Table.View(3).Lines);
        game.WaitFor(v => v.Stage == Stage.Discussion);
        Assert.True(game.Do(Ana, Ask.Say, Saying.Pack(Phrase.SawInRoom, Rui, TrainPlan.Luggage)));
        for (var i = 0; i < 4; i++) Assert.Equal(TrainPlan.Luggage, game.Table.View(i).Lines.Single().Room);
    }

    [Fact]
    public void A_voice_reaches_eight_metres_two_in_the_tunnel_and_everybody_on_trial()
    {
        var game = new Game(new[] { Bottle, Bucket }, 4, true);
        game.Go(Ana, 1f, 1f);
        game.Go(Rui, 8.9f, 1f);
        game.Go(Bia, 9.1f, 1f);
        game.Go(3, 2.9f, 1f);
        Assert.True(game.Table.Hears(Bia, Ana));        // boarding
        game.WaitFor(v => v.Phase == Phase.Journey);
        Assert.Equal((true, false, true), (game.Table.Hears(Rui, Ana), game.Table.Hears(Bia, Ana), game.Table.Hears(Bia, Rui)));
        game.WaitFor(v => v.IsDark);
        Assert.Equal((false, true), (game.Table.Hears(Rui, Ana), game.Table.Hears(3, Ana)));
        game.WaitFor(v => v.Stage == Stage.Discussion);
        Assert.True(game.Table.Hears(Bia, Ana));
    }

    [Fact]
    public void Gestures_show_to_those_who_look_and_only_pointing_works_on_trial()
    {
        var game = new Game(new[] { Bottle, Bucket }, 4, true);
        Assert.False(game.Do(Ana, Ask.Gesture, (int)GestureKind.Shrug));        // boarding
        game.WaitFor(v => v.Phase == Phase.Journey);
        Assert.True(game.Do(Ana, Ask.Gesture, (int)GestureKind.Point | -20 * 8));
        Assert.Equal((GestureKind.Point, -20), (game.Table.View(Bia).People[Ana].Gesture, game.Table.View(Bia).People[Ana].Pitch));
        game.Wait(2500);
        Assert.Equal(GestureKind.None, game.Table.View(Bia).People[Ana].Gesture);
        foreach (var wrong in new[] { 0, 4, 7, 1 | 100 * 8, 1 | -100 * 8 }) Assert.False(game.Do(Ana, Ask.Gesture, wrong));
        game.WaitFor(v => v.IsDark);
        Assert.True(game.Do(Ana, Ask.Gesture, (int)GestureKind.ShowHands));
        Assert.Equal(GestureKind.None, game.Table.View(Bia).People[Ana].Gesture);
        game.WaitFor(v => v.Stage == Stage.Discussion);
        Assert.False(game.Do(Ana, Ask.Gesture, (int)GestureKind.ShowHands));
        Assert.True(game.Do(Ana, Ask.Gesture, (int)GestureKind.Point));
        Assert.Equal(GestureKind.Point, game.Table.View(Bia).People[Ana].Gesture);
    }
}
