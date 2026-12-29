using NotMyBag.MicTest;

namespace NotMyBag.Rules.Tests;

public class TrialPlanTests
{
    private static TrialPlan Plan(int seed = 1) => new(new[] { "A", "B" }, new[] { "c", "d", "e" }, 20, new Random(seed));

    private static void Speak(TrialPlan plan, int attempt) => plan.Record(attempt, -20f, plan.Current!.shout);

    [Fact]
    public void Has_twenty_of_each_in_mixed_order()
    {
        var plan = Plan();
        for (var i = 1; plan.Current != null; i++) Speak(plan, i);
        Assert.Equal(40, plan.Done.Count);
        Assert.Equal(20, plan.Done.Count(t => t.shout));
        Assert.InRange(plan.Done.Zip(plan.Done.Skip(1)).Count(p => p.First.shout != p.Second.shout), 10, 30);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Repeats_the_phrase_the_person_meant(bool speakingNow)
    {
        var plan = Plan();
        for (var i = 1; i <= 5; i++) Speak(plan, i);
        plan.AskToRepeat(speakingNow);
        Speak(plan, 6);
        Assert.Equal(speakingNow ? 6 : 5, Assert.Single(plan.Discarded).attempt);
        for (var i = 7; plan.Current != null; i++) Speak(plan, i);
        Assert.Equal(40, plan.Done.Count);
        Assert.Equal(20, plan.Done.Count(t => t.shout));
        Assert.Equal(41, plan.Done.Max(t => t.attempt));
    }

    [Fact]
    public void The_very_last_phrase_can_be_repeated()
    {
        var plan = Plan();
        for (var i = 1; plan.Current != null; i++) Speak(plan, i);
        plan.AskToRepeat(false);
        plan.PutBackRepeat();
        Assert.NotNull(plan.Current);
        Assert.Equal(39, plan.Done.Count);
    }

    [Fact]
    public void Asking_before_the_first_phrase_does_nothing()
    {
        var plan = Plan();
        plan.AskToRepeat(false);
        Speak(plan, 1);
        Assert.Empty(plan.Discarded);
    }
}
