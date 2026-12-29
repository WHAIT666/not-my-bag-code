using NotMyBag.Client;
using NotMyBag.Host;
using NotMyBag.Match;

namespace NotMyBag.Rules.Tests;

/// <summary>Places that only a changed game says it is in. The host must not show anybody more for saying them.</summary>
public class OutsideTests
{
    private const int Ana = 0, Rui = 1, Bia = 2;

    /// <summary>A place so far away that the distance to it is no longer a number.</summary>
    [Theory]
    [InlineData(1e30f, 0f)]
    [InlineData(0f, -1e30f)]
    [InlineData(float.MaxValue, float.MaxValue)]
    public void Nobody_sees_through_walls_by_saying_that_they_are_nowhere(float x, float z)
    {
        var world = new World(4, new[] { 11, 0, 1, 2 }, 5, fastest: 7400);
        world.GoToBag(Ana, Ana);
        world.Go(Rui, 6f, 1f);
        world.Go(Bia, 5f, 1f);
        world.Wait(10000);
        Assert.True(world.Do(Ana, Ask.OpenBag, Ana));
        Assert.False(TrainPlan.MaySee(5f, 1f, world.Where[Ana].X, world.Where[Ana].Z, 0), "pick another seed");
        for (var i = 0; i < 3; i++) world.Table.MoveTo(Bia, x, z, world.Now += 30);
        Assert.Equal(PlayerView.None, world.Table.View(Bia).People[Ana].AtBag);
        // Nor does anybody lose sight of whoever says it.
        Assert.True(world.Do(Bia, Ask.Gesture, (int)GestureKind.Shrug));
        Assert.Equal(GestureKind.Shrug, world.Table.View(Rui).People[Bia].Gesture);
    }

    /// <summary>The windows have no walls for the host: outside the train, every room would be in sight, and nobody could see who looks.</summary>
    [Theory]
    [InlineData(18f, 10000f)]
    [InlineData(18f, 9f)]
    [InlineData(-5f, 3.8f)]
    public void Nobody_looks_in_from_outside_the_train(float x, float z)
    {
        var world = new World(4, new[] { 11, 0, 1, 2 }, 5, fastest: 7400);
        foreach (var who in new[] { Ana, Rui, 3 }) world.GoToBag(who, who);
        world.Go(Bia, 5f, 1f);
        Assert.All(new[] { Ana, Rui, 3 }, who => Assert.False(TrainPlan.MaySee(5f, 1f, world.Where[who].X, world.Where[who].Z, 0), "pick another seed"));
        world.Go(Bia, x, z);
        world.Wait(10000);
        foreach (var who in new[] { Ana, Rui, 3 }) Assert.True(world.Do(who, Ask.OpenBag, who));
        for (var i = 0; i < 3; i++) { world.Now += 30; world.Go(Bia, x, z); }
        var view = world.Table.View(Bia);
        Assert.All(new[] { Ana, Rui, 3 }, who => Assert.Equal(PlayerView.None, view.People[who].AtBag));
    }
}
