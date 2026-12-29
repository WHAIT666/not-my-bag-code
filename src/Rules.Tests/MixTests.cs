using NotMyBag.Audio;

namespace NotMyBag.Rules.Tests;

public class MixTests
{
    [Fact]
    public void Talking_never_hides_a_bag_a_bell_or_the_gong()
    {
        var mix = new Mix();
        for (var t = 0f; t < 2f; t += 0.02f)
        {
            mix.Sounds(Group.Voices, t);
            mix.Advance(t, 0.02f);
        }
        foreach (var group in new[] { Group.Latch, Group.Bell, Group.Gong, Group.Alarm, Group.Rest, Group.Steps }) Assert.Equal(0f, mix.Db(group));
        Assert.Equal(-4f, mix.Db(Group.Train));
        Assert.Equal(-10f, mix.Db(Group.Music));
    }

    [Fact]
    public void The_gong_pushes_down_everything_but_bags_and_lets_go()
    {
        var mix = new Mix();
        mix.Sounds(Group.Gong, 0f);
        for (var t = 0f; t < 1f; t += 0.02f) mix.Advance(t, 0.02f);
        Assert.Equal((-6f, -10f, 0f, 0f), (mix.Db(Group.Voices), mix.Db(Group.Train), mix.Db(Group.Latch), mix.Db(Group.Gong)));
        for (var t = 1f; t < 3f; t += 0.02f) mix.Advance(t, 0.02f);
        Assert.All(Enum.GetValues<Group>(), g => Assert.Equal(0f, mix.Db(g)));
    }

    /// <summary>The rules say that a latch is heard at 5 metres. A little further it must be gone.</summary>
    [Fact]
    public void A_sound_reaches_exactly_as_far_as_its_list_says()
    {
        Assert.Equal(0f, Mix.Distance(1f, 5f));
        Assert.Equal(-8f, Mix.Distance(5f, 5f), 3);
        Assert.Equal(0f, Mix.ToLinear(Mix.Distance(5.5f, 5f)));
        for (var m = 0f; m < 6f; m += 0.1f) Assert.True(Mix.Distance(m + 0.1f, 5f) <= Mix.Distance(m, 5f));
        Assert.Equal(0f, Mix.Distance(30f, 0f));
    }

    [Fact]
    public void Every_sound_has_a_group_that_exists_in_the_mix() => Assert.Equal(Enum.GetValues<Group>().Order(), SoundList.All.Select(s => Mix.GroupOf(s.Name)).Distinct().Order());
}
