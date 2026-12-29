using NotMyBag.Client;

namespace NotMyBag.Rules.Tests;

public class ControlsTests
{
    [Fact]
    public void Every_action_has_a_key_or_a_button_and_no_key_does_two_things()
    {
        Assert.Equal(Enum.GetValues<Act>().Order(), DefaultKeys.All.Keys.Order());
        Assert.All(DefaultKeys.All.Values, k => Assert.True(k.Keys != "" || k.Pad != ""));
        var keys = DefaultKeys.All.Values.Select(k => k.Keys).Where(k => k != "").ToList();
        Assert.Equal(keys.Count, keys.Distinct().Count());
        // The cross to the sides does one thing with a bag open and another without.
        var twice = DefaultKeys.All.Values.Select(k => k.Pad).Where(k => k != "").GroupBy(k => k).Where(g => g.Count() > 1).Select(g => g.Key);
        Assert.Equal(new[] { "<Gamepad>/dpad/left", "<Gamepad>/dpad/right" }, twice.Order());
    }

    [Fact]
    public void Changing_a_key_swaps_it_with_whoever_had_it()
    {
        var random = new Random(3);
        var acts = Enum.GetValues<Act>();
        var paths = DefaultKeys.All.Values.Select(k => k.Keys).Where(k => k != "").Append("<Keyboard>/m").Append("<Keyboard>/f5").ToArray();
        var changed = new Dictionary<string, string>();
        for (var i = 0; i < 2000; i++)
        {
            var (act, path) = (acts[random.Next(acts.Length)], paths[random.Next(paths.Length)]);
            DefaultKeys.Give(act, path, changed);
            if (DefaultKeys.All[act].Keys != "") Assert.Equal(path, DefaultKeys.KeyOf(act, changed));
            var now = acts.Select(a => DefaultKeys.KeyOf(a, changed)).Where(k => k != "").ToList();
            Assert.Equal(now.Count, now.Distinct().Count());
        }
        DefaultKeys.Give(Act.Use, "<Keyboard>/m", changed);
        DefaultKeys.Give(Act.Use, DefaultKeys.All[Act.Use].Keys, changed);
        Assert.DoesNotContain(nameof(Act.Use), changed.Keys);
        Assert.Equal(DefaultKeys.All[Act.Use].Keys, DefaultKeys.KeyOf(Act.Use, new Dictionary<string, string> { ["Use"] = "nonsense" }));
    }

    [Fact]
    public void A_latch_follows_the_key_or_changes_with_each_press()
    {
        var latch = new Latch();
        Assert.Equal(new[] { true, true, false, true }, new[] { true, true, false, true }.Select(h => latch.Step(h, false)));
        latch = new Latch();
        Assert.Equal(new[] { true, true, true, false, false }, new[] { true, true, false, true, false }.Select(h => latch.Step(h, true)));
    }
}
