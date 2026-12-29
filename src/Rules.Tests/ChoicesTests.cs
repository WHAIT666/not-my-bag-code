using NotMyBag.Host;
using NotMyBag.Match;
using NotMyBag.Net;

namespace NotMyBag.Rules.Tests;

public class ChoicesTests
{
    [Fact]
    public void What_arrives_is_what_was_sent()
    {
        var sent = new RoomChoices(new RulesConfig { Stations = 3, BoardingMs = 4321, VotingMs = 7000, BellPatienceMs = 9999, OwnerVoteIgnoredFrom = 9 }) { HasService = false };
        Assert.True(sent.Take(2, "王小明", 3, 5, true));
        sent.Take(0, new string('x', 50), 1, 0, false);
        var got = RoomChoices.FromBytes(sent.ToBytes());
        Assert.Equal(sent.People, got.People);
        Assert.False(got.HasService);
        Assert.Equal((3, 4321, 7000, 9999, 9), (got.Rules.Stations, got.Rules.BoardingMs, got.Rules.VotingMs, got.Rules.BellPatienceMs, got.Rules.OwnerVoteIgnoredFrom));
        Assert.Equal(sent.ToBytes(), got.ToBytes());
        Assert.Equal(RoomChoices.LongestName, got.People[0].Name.Length);
    }

    private static string Called(string name)
    {
        var room = new RoomChoices();
        room.Take(1, name, 1, 1, false);
        return room.People[1].Name;
    }

    [Theory]
    [InlineData("  Ana   Sousa ", "Ana Sousa")]
    [InlineData("王小明", "王小明")]
    [InlineData("محمد أحمد", "محمد أحمد")]
    [InlineData("สมชาย ใจดี", "สมชาย ใจดี")]
    [InlineData("👨\u200d👩\u200d👧 Rui", "👨\u200d👩\u200d👧 Rui")]
    [InlineData("<size=500>{person}", "<size=500>{person}")]
    // Nobody sees these, so the screens call them by their number.
    [InlineData("   ", "")]
    [InlineData("\u3164", "")]
    [InlineData("\u2800\u2800", "")]
    [InlineData("\u200b\u200d\ufeff", "")]
    [InlineData("\t\r\n", "")]
    // These turn the rest of the phrase around, or write over other lines.
    [InlineData("\u202eanA", "anA")]
    [InlineData("Ana\nO grupo condenou Rui", "Ana O grupo condenou Rui")]
    [InlineData("Z\u0337\u0321\u031b\u035a\u034e\u0337\u0321!", "Z\u0337\u0321\u031b!")]
    public void A_name_can_be_read_in_a_phrase(string name, string read) => Assert.Equal(read, Called(name));

    [Fact]
    public void No_name_stops_the_room_from_being_sent()
    {
        var strict = new System.Text.UTF8Encoding(false, true);
        for (var before = 0; before < 34; before++)
            foreach (var sign in new[] { "😀", "\ud83d", "\ude00", "e\u0301" })
            {
                var name = Called(new string('a', before) + string.Concat(Enumerable.Repeat(sign, 64)));
                Assert.InRange(name.Length, 0, RoomChoices.LongestName);
                // The class library of Unity refuses half an emoji, and the one of these tests does not.
                Assert.Null(Record.Exception(() => strict.GetBytes(name)));
            }
    }

    [Fact]
    public void Two_people_here_never_have_the_same_name()
    {
        var room = new RoomChoices();
        for (var seat = 0; seat < 6; seat++) room.Take(seat, seat % 2 == 0 ? "Ana" : " ANA\u200b", 0, seat, false);
        // Each says who they are again with every choice, and keeps the name.
        for (var seat = 0; seat < 6; seat++) room.Take(seat, seat % 2 == 0 ? "Ana" : " ANA\u200b", 0, seat, true);
        Assert.Equal(new[] { "Ana", "ANA (2)", "Ana (3)", "ANA (4)", "Ana (5)", "ANA (6)" }, room.People.Select(p => p.Name));
        for (var seat = 0; seat < 6; seat++) room.Take(seat, new string('x', 40), 0, seat, false);
        Assert.Equal(6, room.People.Select(p => p.Name).Distinct().Count());
        Assert.All(room.People, p => Assert.InRange(p.Name.Length, 1, RoomChoices.LongestName));
        // Without Steam nobody has one, and the screens give each their number.
        for (var seat = 0; seat < 6; seat++) room.Take(seat, "", 0, seat, false);
        Assert.All(room.People, p => Assert.Equal("", p.Name));
    }

    [Fact]
    public void Two_people_never_have_the_same_colour()
    {
        var random = new Random(4);
        var room = new RoomChoices();
        for (var i = 0; i < 2000; i++)
        {
            var (seat, colour) = (random.Next(-1, 8), random.Next(-1, 7));
            if (random.Next(5) == 0) room.Leave(seat); else room.Take(seat, "a", random.Next(-1, 6), colour, random.Next(2) == 0);
            Assert.Equal(Enumerable.Range(0, 6), room.People.Select(p => p.Colour).Order());
            Assert.All(room.People, p => Assert.InRange(p.Character, 0, 3));
        }
    }

    [Fact]
    public void A_colour_is_only_free_when_nobody_here_has_it()
    {
        var room = new RoomChoices();
        Assert.True(room.Take(0, "Ana", 0, 3, false));
        Assert.True(room.Take(1, "Rui", 1, 1, true));
        Assert.False(room.Take(1, "Rui", 2, 3, true));
        Assert.Equal((1, 2), (room.People[1].Colour, room.People[1].Character));
        Assert.Equal((1, 0), (room.NotReady(1), room.NotReady(0)));
        room.Leave(0);
        Assert.True(room.Take(1, "Rui", 2, 3, true));
        Assert.Equal(0, room.NotReady(-1));
    }

    [Fact]
    public void Without_service_there_are_no_bells_and_no_trays()
    {
        var random = new Random(1);
        var config = new RulesConfig();
        var table = new Table(config, random.NextDouble) { HasService = false };
        var (x, z) = NotMyBag.Client.TrainPlan.Counter;
        for (var seat = 0; seat < 4; seat++) table.Sit(seat, x, z + 0.3f);
        table.StartMatch(0);
        for (var now = 0; now < config.BoardingMs + 60000; now += 100)
        {
            table.Tick(now);
            Assert.Empty(table.View(0).Rings);
            Assert.True(table.View(0).TraysLeft <= 0);
            Assert.False(table.Do(0, Ask.TakeTray, 0, x, z + 0.3f, now));
        }
        table.Clear();
        Assert.Equal(Phase.None, table.View(0).Phase);
        Assert.Empty(table.View(0).Bags);
        table.HasService = true;
        table.StartMatch(100000);
        Assert.Equal((Phase.Boarding, 1), (table.View(0).Phase, table.View(0).Station));
    }
}
