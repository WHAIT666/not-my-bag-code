using NotMyBag.Client;
using NotMyBag.Match;
using NotMyBag.Steam;

namespace NotMyBag.Rules.Tests;

public class WitnessTests
{
    private const int Me = 1;

    private static PlayerView Seen(Phase phase, params (int Who, int Bag)[] atBags)
    {
        var view = new PlayerView { Phase = phase, Deal = 1 };
        for (var seat = 0; seat < 4; seat++)
        {
            view.Bags.Add(new PlayerView.Bag { Room = TrainPlan.BagRooms[seat] });
            view.People.Add(new PlayerView.Person { InHand = PlayerView.None, AtBag = atBags.Where(a => a.Who == seat).Select(a => a.Bag).DefaultIfEmpty(PlayerView.None).First() });
        }
        return view;
    }

    private static PlayerView Trial(int accused, params int[] stained)
    {
        var view = Seen(Phase.Braked);
        (view.Stage, view.Accused) = (Stage.Discussion, accused);
        foreach (var who in stained) view.People[who] = new PlayerView.Person { Stains = Stain.Ink };
        return view;
    }

    [Fact]
    public void Somebody_who_saw_nothing_gets_three_phrases_that_say_nothing()
    {
        var witness = new Witness();
        witness.See(Seen(Phase.Journey), Me, _ => true);
        Assert.Equal(new[] { new Said(Phrase.NotMine), new Said(Phrase.TrustMe), new Said(Phrase.LookAtHands, 3) }, witness.Three(Trial(3), Me));
        // Accused, they do not point at themselves.
        Assert.Equal(0, witness.Three(Trial(Me), Me)[2].About);
    }

    [Fact]
    public void Who_was_at_the_bag_of_the_trial_comes_first_and_then_stains_and_service()
    {
        var witness = new Witness();
        witness.See(Seen(Phase.Journey, (2, 3), (Me, 3)), Me, _ => true);
        witness.See(Seen(Phase.Journey, (0, 2)), Me, _ => true);
        var serving = Seen(Phase.Journey);
        serving.Rings.Add(new PlayerView.Ring { Room = TrainPlan.BagRooms[1] });
        serving.MyRing = 0;
        witness.See(serving, Me, _ => true);
        Assert.Equal(new[] { new Said(Phrase.SawInRoom, 2, TrainPlan.BagRooms[3]), new Said(Phrase.HasDirtyHands, 0), new Said(Phrase.WasServing, PlayerView.None, TrainPlan.BagRooms[1]) }, witness.Three(Trial(3, 0, Me), Me));
        // For another bag, the last thing they saw.
        Assert.Equal(new Said(Phrase.SawInRoom, 0, TrainPlan.BagRooms[2]), witness.Three(Trial(0), Me)[0]);
        var next = Seen(Phase.Journey);
        next.Deal = 2;
        witness.See(next, Me, _ => true);
        Assert.Equal(Phrase.NotMine, witness.Three(Trial(3), Me)[0].Phrase);
    }

    [Fact]
    public void The_host_takes_every_phrase_that_the_screen_offers()
    {
        var random = new Random(2);
        for (var i = 0; i < 300; i++)
        {
            var witness = new Witness();
            for (var k = 0; k < 4; k++) witness.See(Seen(Phase.Journey, (random.Next(4), random.Next(4))), Me, _ => true);
            foreach (var said in witness.Three(Trial(random.Next(4), random.Next(4)), Me))
            {
                Assert.Equal((said.Phrase, said.About, said.Room), Saying.Unpack(said.Packed));
                Assert.True(Saying.NeedsPerson(said.Phrase) ? said.About >= 0 && said.About != Me : said.About == PlayerView.None);
                Assert.Equal(Saying.NeedsRoom(said.Phrase), said.Room >= 0);
            }
        }
    }

    [Theory]
    [InlineData(true, "NotMyBag.exe")]
    [InlineData(true, "NotMyBag.exe", "-checkSteam", "-batchmode")]
    [InlineData(true, "NotMyBag.exe", "-batchmode", "-checkRoom")]
    [InlineData(false, "NotMyBag.exe", "-checkStage")]
    [InlineData(false, "NotMyBag.exe", "-checkOptions")]
    [InlineData(false, "NotMyBag.exe", "-photos")]
    [InlineData(false, "NotMyBag.exe", "-tour", "round")]
    [InlineData(false, "NotMyBag.exe", "-demoMic")]
    [InlineData(false, "NotMyBag.exe", "-batchmode", "-localHost")]
    public void Only_people_and_the_checks_about_Steam_open_it(bool allowed, params string[] arguments) => Assert.Equal(allowed, SteamAccess.IsAllowed(arguments));

    [Theory]
    [InlineData("00000000")]
    [InlineData("oooo-oooo")]
    public void Eight_zeros_are_no_room(string code) => Assert.False(RoomCode.TryReadLobby(code, out _));
}
