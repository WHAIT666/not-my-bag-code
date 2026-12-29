using NotMyBag.Client;
using NotMyBag.Match;

namespace NotMyBag.Rules.Tests;

public class NamesTests
{
    [Fact]
    public void Each_seat_has_its_own_name()
    {
        var seats = new[] { 1, 2, 3 };
        Assert.Equal(new[] { "Vera", "Ivo", "Nina" }, seats.Select(s => StandIns.NameOf(s, seats, new[] { "Ana Sousa" })));
    }

    [Theory]
    [InlineData("Vera")]
    [InlineData("vera Lopes")]
    [InlineData(" NINA ")]
    [InlineData("Otto")]
    public void Never_the_name_of_somebody_who_plays(string person)
    {
        var seats = new[] { 1, 2, 3 };
        var names = seats.Select(s => StandIns.NameOf(s, seats, new[] { person })).ToList();
        Assert.Equal(3, names.Distinct().Count());
        Assert.DoesNotContain(names, n => string.Equals(n, person.Trim().Split(' ')[0], StringComparison.OrdinalIgnoreCase));
        // Two people called like that leave enough names for the other four.
        var four = new[] { 2, 3, 4, 5 };
        Assert.Equal(4, four.Select(s => StandIns.NameOf(s, four, new[] { "Hugo", "Ivo" })).Distinct().Count());
    }

    private static (float X, float Z) Middle(int room) => (TrainPlan.Rooms[room].CentreX, TrainPlan.Rooms[room].CentreZ);

    private static bool May(int closedDoors, (float X, float Z) me, (float X, float Z) them, Action<PlayerView>? change = null)
    {
        var view = new PlayerView { Phase = Phase.Journey, ClosedDoors = closedDoors };
        change?.Invoke(view);
        return Sight.MayName(view, me.X, me.Z, them.X, them.Z);
    }

    [Fact]
    public void A_name_shows_only_near_in_the_light_and_with_open_doors()
    {
        // From the corridor into the first cabin, through its door, and the same from the other side of the wall.
        var door = Enumerable.Range(0, TrainPlan.Doorways.Count).First(i => TrainPlan.Doorways[i].HasDoor && (TrainPlan.Doorways[i].A == TrainPlan.Cabin1 || TrainPlan.Doorways[i].B == TrainPlan.Cabin1));
        var (x, z) = (TrainPlan.Doorways[door].X, TrainPlan.Doorways[door].Z);
        var (me, them) = ((x, z - 0.8f), (x, z + 0.8f));
        Assert.True(May(0, me, them));
        Assert.True(May(0, them, me));
        Assert.False(May(1 << door, me, them));
        Assert.False(May(0, me, them, v => v.IsDark = true));
        Assert.False(May(0, me, (float.NaN, 0f)));
        // From one cabin to the next there is a door in the middle, and a wall beside it.
        (float X, float Z) ByTheWindow(int room) => (TrainPlan.Rooms[room].CentreX, TrainPlan.Width - 0.6f);
        Assert.True(May(0, Middle(TrainPlan.Cabin1), Middle(TrainPlan.Cabin2)));
        Assert.False(May(0, ByTheWindow(TrainPlan.Cabin1), ByTheWindow(TrainPlan.Cabin2)));
        // Along the corridor, near and too far.
        Assert.True(May(0, (1f, 0.6f), (8.5f, 0.6f)));
        Assert.False(May(0, (1f, 0.6f), (9.5f, 0.6f)));
        // They board, sit on trial and vote with their names in other places.
        foreach (var phase in new[] { Phase.None, Phase.Boarding, Phase.Braked, Phase.Final }) Assert.False(May(0, me, me, v => v.Phase = phase));
    }
}
