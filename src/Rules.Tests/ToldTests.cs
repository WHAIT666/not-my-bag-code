using System.Reflection;
using NotMyBag.Audio;
using NotMyBag.Client;
using NotMyBag.Match;
using NotMyBag.Net;

namespace NotMyBag.Rules.Tests;

/// <summary>What mistakes planted on 28 December 2026 showed that no other test was checking: what goes from the host to the screens, the sounds and the hints.</summary>
public class ToldTests
{
    private const int Ana = 0, Rui = 1, Bia = 2, Cheese = 0, Bottle = 1;

    [Fact]
    public void What_a_lifted_lid_shows_is_never_taken_for_an_item()
    {
        Assert.Equal(3, new[] { PlayerView.None, PlayerView.Soup, PlayerView.Empty }.Distinct().Count());
        Assert.All(new[] { PlayerView.None, PlayerView.Soup, PlayerView.Empty }, n => Assert.True(n < 0));
    }

    [Fact]
    public void Every_number_that_the_room_sends_arrives_in_its_place()
    {
        var sent = new RulesConfig();
        var numbers = new[]
        {
            "Stations", "BoardingMs", "NoticeToSealMs", "OpenMs", "BellPatienceMs", "SoupMs", "WindowMs", "TogetherMs", "OfferMs", "InspectionMs", "DiscussionMs", "VotingMs", "ReplayMs",
            "NoisePointsPerPlayer", "BagCapacity", "FewestPlayers", "OwnerVoteIgnoredFrom", "GuessMs"
        }.Select(n => typeof(RulesConfig).GetProperty(n)!).ToList();
        for (var i = 0; i < numbers.Count; i++) numbers[i].SetValue(sent, 1001 + i);
        var got = RoomChoices.FromBytes(new RoomChoices(sent).ToBytes()).Rules;
        Assert.Equal(Enumerable.Range(1001, numbers.Count), numbers.Select(n => (int)n.GetValue(got)!));
    }

    /// <summary>What the screens read is what the host wrote. Going and coming back twice is not enough: two numbers that change places going out change places again coming in.</summary>
    [Fact]
    public void Every_number_of_a_view_arrives_in_its_place()
    {
        var random = new Random(8);
        object Any(Type type) =>
            type == typeof(bool) ? random.Next(2) == 0
            : type.IsEnum ? Enum.ToObject(type, random.Next(3))
            : type == typeof(int) ? random.Next(120)
            : Filled(type);
        object Filled(Type type)
        {
            var one = Activator.CreateInstance(type)!;
            foreach (var field in type.GetFields(BindingFlags.Public | BindingFlags.Instance))
                if (field.GetValue(one) is System.Collections.IList list) for (var i = random.Next(4); i > 0; i--) list.Add(Any(field.FieldType.GetGenericArguments()[0]));
                else field.SetValue(one, Any(field.FieldType));
            return one;
        }
        for (var i = 0; i < 200; i++)
        {
            var sent = (PlayerView)Filled(typeof(PlayerView));
            Assert.Equal("", World.Difference(sent, PlayerView.FromBytes(sent.ToBytes())));
        }
    }

    [Fact]
    public void The_dirty_hands_of_only_one_person_go_into_the_three_phrases()
    {
        var view = new PlayerView { Phase = Phase.Braked, Accused = Rui };
        for (var i = 0; i < 4; i++)
        {
            view.Bags.Add(new PlayerView.Bag { Room = TrainPlan.BagRooms[i] });
            view.People.Add(new PlayerView.Person { Stains = Stain.Ink });
        }
        Assert.Equal(new[] { Phrase.HasDirtyHands, Phrase.NotMine, Phrase.TrustMe }, new Witness().Three(view, Ana).Select(s => s.Phrase));
    }

    [Fact]
    public void The_replay_says_once_that_somebody_innocent_paid()
    {
        PlayerView At(Stage stage, int convicted)
        {
            var view = new PlayerView { Phase = Phase.Braked, Stage = stage };
            view.Verdicts.Add(new PlayerView.Verdict { Kind = Cheese, Convicted = convicted });
            if (stage != Stage.Voting) view.Truths.Add(new PlayerView.Truth { Kind = Cheese, Owner = Ana });
            return view;
        }
        int Heard(Stage before, Stage now, int convicted) => Cues.Between(At(before, convicted), At(now, convicted), Bia).Count(c => c.Sound == "replay_innocent");
        Assert.Equal((1, 0, 0, 0), (Heard(Stage.Voting, Stage.Replay, Rui), Heard(Stage.Replay, Stage.Replay, Rui), Heard(Stage.Replay, Stage.Over, Rui), Heard(Stage.Over, Stage.Over, Rui)));
        Assert.Equal((0, 0), (Heard(Stage.Voting, Stage.Replay, Ana), Heard(Stage.Voting, Stage.Replay, PlayerView.None)));
        // Whoever sits in the first chair can be innocent too.
        var (accused, freed) = (At(Stage.Voting, Ana), At(Stage.Replay, Ana));
        freed.Truths[0] = new PlayerView.Truth { Kind = Cheese, Owner = Rui };
        Assert.Contains(Cues.Between(accused, freed, Bia), c => c.Sound == "replay_innocent");
        // One of two is enough.
        var (voting, replay) = (At(Stage.Voting, Rui), At(Stage.Replay, Rui));
        foreach (var view in new[] { voting, replay }) view.Verdicts.Insert(0, new PlayerView.Verdict { Kind = Bottle, Convicted = Rui });
        replay.Truths.Add(new PlayerView.Truth { Kind = Bottle, Owner = Rui });
        Assert.Contains(Cues.Between(voting, replay, Bia), c => c.Sound == "replay_innocent");
        bool Votes(Stage before, Stage now) => Cues.Between(new PlayerView { Phase = Phase.Braked, Stage = before }, new PlayerView { Phase = Phase.Braked, Stage = now }, Bia).Any(c => c.Sound == "trial_vote");
        Assert.Equal((true, false), (Votes(Stage.Discussion, Stage.Voting), Votes(Stage.Voting, Stage.Voting)));
    }

    [Fact]
    public void A_witness_remembers_only_others_at_a_bag_in_the_light_and_in_the_picture()
    {
        PlayerView At(int who, int bag, bool dark = false)
        {
            var view = new PlayerView { Phase = Phase.Journey, IsDark = dark };
            for (var i = 0; i < 4; i++)
            {
                view.Bags.Add(new PlayerView.Bag { Room = TrainPlan.BagRooms[i] });
                view.People.Add(new PlayerView.Person { AtBag = i == who ? bag : PlayerView.None });
            }
            return view;
        }
        bool Remembers(PlayerView seen, bool inPicture = true)
        {
            var witness = new Witness();
            witness.See(seen, Ana, _ => inPicture);
            return witness.Three(new PlayerView { Accused = Rui }, Ana).Any(s => s.Phrase == Phrase.SawInRoom);
        }
        Assert.True(Remembers(At(Bia, 3)));
        Assert.False(Remembers(At(Bia, 3), false));
        Assert.False(Remembers(At(Bia, 3, true)));
        Assert.False(Remembers(At(Ana, 3)));
        Assert.False(Remembers(At(Bia, PlayerView.None)));
        Assert.False(Remembers(At(Bia, 4)));
    }

    [Fact]
    public void Each_mark_on_the_hands_can_be_told_from_the_others()
    {
        var marks = ItemKinds.All.Select(k => k.Stain).Where(s => s != Stain.None).ToList();
        Assert.Equal(marks.Count, marks.Distinct().Count());
        for (var i = 0; i < marks.Count; i++) for (var j = 0; j < i; j++) Assert.Equal(Stain.None, marks[i] & marks[j]);
    }

    [Fact]
    public void A_noise_sounds_where_it_was_made()
    {
        var now = new PlayerView { Phase = Phase.Journey };
        now.Sounds.Add(new PlayerView.Sound { Id = 1, Kind = NoiseKind.Knock, X = 354, Z = 56, Who = PlayerView.None });
        var cue = Cues.Between(new PlayerView { Phase = Phase.Journey }, now, Ana).Single();
        Assert.Equal(("noise_knock", PlayerView.None, 35.4f, 5.6f), (cue.Sound, cue.Who, cue.X, cue.Z));
        // Each only once, though they stay in the list for a moment.
        var later = new PlayerView { Phase = Phase.Journey };
        later.Sounds.AddRange(now.Sounds);
        later.Sounds.Add(new PlayerView.Sound { Id = 2, Kind = NoiseKind.Whistle, Who = PlayerView.None });
        Assert.Equal(new[] { "noise_whistle" }, Cues.Between(now, later, Ana).Select(c => c.Sound));
        var last = new PlayerView { Phase = Phase.Journey };
        last.Sounds.AddRange(later.Sounds);
        Assert.Empty(Cues.Between(later, last, Ana));
    }

    [Fact]
    public void No_item_is_neither_small_nor_large()
    {
        Assert.False(ItemKinds.IsSmall(PlayerView.None) || ItemKinds.IsLarge(PlayerView.None));
        for (var kind = 0; kind < ItemKinds.All.Count; kind++) Assert.Equal((ItemKinds.All[kind].Size == ItemSize.Small, ItemKinds.All[kind].Size == ItemSize.Large), (ItemKinds.IsSmall(kind), ItemKinds.IsLarge(kind)));
    }

    /// <summary>The nouns that each phrase needs, by the list in section 9 of docs/MECANICAS.md.</summary>
    [Fact]
    public void Each_phrase_asks_for_the_name_or_the_room_that_it_says()
    {
        var people = new[] { Phrase.ItWas, Phrase.SawTouching, Phrase.LookAtHands, Phrase.SawInRoom, Phrase.HasDirtyHands };
        var rooms = new[] { Phrase.SawInRoom, Phrase.WasServing };
        Assert.All(Enum.GetValues<Phrase>(), p => Assert.Equal((people.Contains(p), rooms.Contains(p)), (Saying.NeedsPerson(p), Saying.NeedsRoom(p))));
    }

    [Fact]
    public void Serving_sounds_like_the_bell_of_that_room_and_not_of_another()
    {
        var view = new PlayerView { Phase = Phase.Journey };
        view.People.Add(new PlayerView.Person { InHand = PlayerView.None, IsServing = true });
        view.Rings.Add(new PlayerView.Ring { Room = 1, Kind = BellKind.Soup, Now = BellNow.Ringing });
        view.Rings.Add(new PlayerView.Ring { Room = 2, Kind = BellKind.Together, Now = BellNow.Served });
        view.Rings.Add(new PlayerView.Ring { Room = 2, Kind = BellKind.Window, Now = BellNow.Ringing });
        string? Heard(int room) => Cues.Going(view, Rui, _ => room).Select(h => h.Cue.Sound).SingleOrDefault(s => s.StartsWith("serve_"));
        Assert.Equal(("serve_soup", "serve_window", null), (Heard(1), Heard(2), Heard(3)));
    }

    [Fact]
    public void Any_of_the_six_colours_can_be_chosen()
    {
        for (var colour = 0; colour < RoomChoices.Seats; colour++)
        {
            var room = new RoomChoices();
            Assert.True(room.Take(2, "Ana", 0, colour, false));
            Assert.Equal(colour, room.People[2].Colour);
        }
    }

    [Fact]
    public void The_hint_about_the_vote_does_not_come_back_at_every_trial()
    {
        var hints = new Hints();
        PlayerView Trial(int deal) => new PlayerView { Phase = Phase.Braked, Stage = Stage.Discussion, Deal = deal, Station = deal, MyItem = 0 };
        for (var at = 0f; at < 7f; at += 0.5f) Assert.Equal(Hint.Ask, hints.Step(Trial(1), Ana, 0.5f));
        for (var deal = 1; deal < 4; deal++) for (var i = 0; i < 20; i++) Assert.Equal(Hint.None, hints.Step(Trial(deal), Ana, 0.5f));
    }

    [Fact]
    public void A_bell_that_rings_beside_one_already_served_is_still_worth_a_hint()
    {
        var view = new PlayerView { Phase = Phase.Journey, Station = 2, MyItem = 0 };
        view.Rings.Add(new PlayerView.Ring { Now = BellNow.Served });
        view.Rings.Add(new PlayerView.Ring { Now = BellNow.Ringing });
        var hints = new Hints();
        Assert.Contains(Hint.Bell, Enumerable.Range(0, 40).Select(_ => hints.Step(view, Ana, 0.5f)).ToList());
    }

    [Fact]
    public void Somebody_who_walks_out_of_sight_with_a_tray_did_not_put_it_back()
    {
        PlayerView Seen(bool tray, int left)
        {
            var view = new PlayerView { Phase = Phase.Journey, TraysLeft = left };
            foreach (var has in new[] { false, tray }) view.People.Add(new PlayerView.Person { InHand = PlayerView.None, AtBag = PlayerView.None, GaveTo = PlayerView.None, OnTray = PlayerView.None, HasTray = has });
            return view;
        }
        bool Returned(int before, int now) => Cues.Between(Seen(true, before), Seen(false, now), Ana).Any(c => c.Sound == "tray_return");
        Assert.Equal((false, false, false, true), (Returned(PlayerView.None, PlayerView.None), Returned(1, PlayerView.None), Returned(1, 1), Returned(1, 2)));
    }

    [Fact]
    public void The_hint_about_noise_waits_for_a_noise()
    {
        List<Hint> Given(NoiseKind? noise)
        {
            var view = new PlayerView { Phase = Phase.Journey, Station = 2, MyItem = 0 };
            if (noise != null) view.Sounds.Add(new PlayerView.Sound { Id = 1, Kind = noise.Value });
            var hints = new Hints();
            return Enumerable.Range(0, 60).Select(_ => hints.Step(view, Ana, 0.5f)).ToList();
        }
        Assert.DoesNotContain(Hint.Noise, Given(null));
        Assert.DoesNotContain(Hint.Noise, Given(NoiseKind.Item));       // that one is nobody's
        Assert.Contains(Hint.Noise, Given(NoiseKind.Knock));
    }
}
