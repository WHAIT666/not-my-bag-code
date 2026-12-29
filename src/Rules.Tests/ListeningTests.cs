using NotMyBag.Audio;
using NotMyBag.Client;
using NotMyBag.Match;

namespace NotMyBag.Rules.Tests;

/// <summary>What the listening of whole matches found, one by one.</summary>
public partial class SecretsTests
{
    /// <summary>Whoever stands by the counter hears a tray when it leaves it, and not each time that somebody with one comes into sight.</summary>
    [Fact]
    public void A_tray_sounds_only_when_it_leaves_the_counter()
    {
        var world = new World(4, new[] { Bottle, Inkwell, Bucket, Chicken }, 5);
        world.Wait(10000);
        world.GoToCounter(Ana);
        world.Go(Bia, TrainPlan.Counter.X + 0.6f, TrainPlan.Counter.Z + 1f);
        int Heard(string sound, Action change) { var before = world.Table.View(Bia); change(); return Cues.Between(before, world.Table.View(Bia), Bia).Count(c => c.Sound == sound); }
        Assert.Equal(1, Heard("tray_pick", () => Assert.True(world.Do(Ana, Ask.TakeTray))));
        var far = TrainPlan.Rooms[TrainPlan.Cabin1];
        for (var i = 0; i < 20; i++)
        {
            Assert.Equal(0, Heard("tray_return", () => world.Go(Ana, far.CentreX, far.CentreZ)));
            Assert.Equal(0, Heard("tray_pick", () => world.GoToCounter(Ana)));
        }
        Assert.Equal(1, Heard("tray_return", () => Assert.True(world.Do(Ana, Ask.ReturnTray))));
    }

    /// <summary>The host says who hears a latch, and the window how loud: both must measure to the same place, or somebody inside the five metres hears nothing.</summary>
    [Fact]
    public void A_latch_is_heard_within_five_metres_of_the_bag_and_only_as_it_opens()
    {
        var (near, far) = (0, 0);
        for (var seed = 1; seed < 40; seed++)
        {
            var world = new World(4, new[] { Bottle, Inkwell, Bucket, Chicken }, seed);
            world.Wait(10000);
            var (x, z) = world.BagPlace(Ana);
            for (var away = -7f; away <= 7f; away += 0.5f)
                foreach (var at in new[] { 1f, 2.6f, 4.5f })
                {
                    // Nobody stands outside the train.
                    if (TrainPlan.RoomAt(x + away, at) < 0) continue;
                    world.Go(Rui, x + (away < 0f ? 0.9f : -0.9f), z - 0.85f);
                    world.Go(Bia, x + away, at);
                    var metres = MathF.Sqrt(away * away + (at - z) * (at - z));
                    var before = world.Table.View(Bia);
                    if (!world.Do(Rui, Ask.OpenBag, Ana)) continue;
                    var latch = Cues.Between(before, PlayerView.FromBytes(world.Table.View(Bia).ToBytes()), Bia).Count(c => c.Sound == "bag_latch");
                    Assert.Equal(metres <= 5f ? 1 : 0, latch);
                    if (latch == 1) Assert.True(Mix.ToLinear(Mix.Distance(metres, SoundList.ByName["bag_latch"].Reach)) > 0.3f);
                    if (metres <= 5f) near++; else far++;
                    // Walks away and comes back while it stays open.
                    foreach (var to in new[] { x + away + 12f, x + 1f, x + away - 12f, x - 1f })
                    {
                        before = world.Table.View(Bia);
                        world.Go(Bia, to, 1f);
                        Assert.DoesNotContain(Cues.Between(before, world.Table.View(Bia), Bia), c => c.Sound is "bag_latch" or "bag_close");
                    }
                    world.Go(Bia, x + away, at);
                    before = world.Table.View(Bia);
                    Assert.True(world.Do(Rui, Ask.CloseBag));
                    Assert.Equal(metres <= 5f ? 1 : 0, Cues.Between(before, PlayerView.FromBytes(world.Table.View(Bia).ToBytes()), Bia).Count(c => c.Sound == "bag_close"));
                }
        }
        Assert.True(near > 300 && far > 300, $"{near} near and {far} far");
    }

    /// <summary>The lamps blink two seconds before the tunnel, and whoever looks at a bag hears it.</summary>
    [Fact]
    public void The_tunnel_is_heard_coming_once()
    {
        var world = new World(4, new[] { Bottle, Inkwell, Bucket, Chicken }, 7);
        var (near, whistles) = (new List<int>(), new List<int>());
        var before = world.Table.View(Bia);
        while (world.Table.View(Bia).Phase != Phase.Braked)
        {
            world.Wait(33);
            var now = world.Table.View(Bia);
            foreach (var cue in Cues.Between(before, now, Bia)) { if (cue.Sound == "train_tunnel_near") near.Add(world.Now); if (cue.Sound == "train_whistle") whistles.Add(world.Now); }
            before = now;
        }
        Assert.Single(near);
        Assert.InRange(whistles.Single() - near[0], 1900, 2100);
    }

    /// <summary>The verdict and the start of the next trial come in the same view. The stamp must be over before the gavel.</summary>
    [Fact]
    public void The_next_trial_waits_for_the_sound_of_the_verdict()
    {
        PlayerView At(int trial, Stage stage, int verdicts)
        {
            var view = new PlayerView { Phase = Phase.Braked, Deal = 1, Trial = trial, Trials = 2, Stage = stage, TrialKind = Bottle };
            for (var i = 0; i < verdicts; i++) view.Verdicts.Add(new PlayerView.Verdict { Convicted = PlayerView.None });
            return view;
        }
        var cues = Cues.Between(At(0, Stage.Voting, 0), At(1, Stage.Discussion, 1), Bia);
        Assert.Equal(0f, cues.Single(c => c.Sound == "trial_tie").After);
        foreach (var sound in new[] { "inspector_lantern", "trial_open", "item_down_small" }) Assert.True(cues.Single(c => c.Sound == sound).After >= 0.8f);
        Assert.Equal(0f, Cues.Between(At(0, Stage.Opening, 0), At(0, Stage.Discussion, 0), Bia).Single(c => c.Sound == "trial_open").After);
    }

    /// <summary>docs/SONS.md, "O que nenhum som pode denunciar", 1: the same acts with each of the twelve items sound the same to whoever is there, near or with the bag open.</summary>
    [Fact]
    public void Hiding_sounds_the_same_whatever_the_item()
    {
        // What the traits do by themselves, by rules 25 and 38, and what is in plain sight.
        var known = new[] { "item_cuckoo", "item_alarm", "item_chicken", "item_frog", "item_bucket", "bag_alive", "item_flies_loop" };
        var all = new HashSet<string>();
        for (var kind = 0; kind < 12; kind++)
        {
            var others = Enumerable.Range(0, 12).Where(k => k != kind && k != Cheese && k != Chicken).Take(3).ToArray();
            var world = new World(4, new[] { kind, others[0], others[1], others[2] }, 11);
            world.Wait(10000);
            world.Go(3, TrainPlan.Counter.X, TrainPlan.Counter.Z + 1.4f);
            var heard = new List<string>();
            void Act(Action act)
            {
                var before = new[] { Rui, Bia, 3 }.Select(i => world.Table.View(i)).ToList();
                act();
                foreach (var (i, was) in new[] { Rui, Bia, 3 }.Zip(before)) heard.Add(i + ":" + string.Join(",", Cues.Between(was, world.Table.View(i), i).Select(c => c.Sound).Except(known)));
            }
            Act(() => { world.GoToCounter(Ana); Assert.True(world.Do(Ana, Ask.TakeTray)); });
            world.Open(Rui, Ana);
            Act(() => { world.GoToBag(Bia, Ana); world.Open(Ana, Ana); });
            Act(() => Assert.True(world.Do(Ana, Ask.Take, kind)));
            Act(() => Assert.True(world.Do(Ana, Ask.CloseBag)));
            // A large one goes under the lid by itself and stays there, by the rules. Everybody sees the size anyway.
            var small = ItemKinds.All[kind].Size == ItemSize.Small;
            Act(() => Assert.Equal(small, world.Do(Ana, Ask.Cover)));
            Act(() => world.Wait(1500));
            Act(() => Assert.Equal(small, world.Do(Ana, Ask.Uncover)));
            Act(() => { world.Wait(1500); Assert.True(world.Do(Ana, Ask.Give, Bia)); });
            Act(() => Assert.True(world.Do(Bia, Ask.Accept, Ana)));
            Act(() => { Assert.True(world.Do(Bia, Ask.OpenBag, Ana)); world.Wait(2100); });
            Act(() => Assert.True(world.Do(Bia, Ask.Put)));
            // Whoever carries it also hears the coat, and only they.
            all.Add((small ? "small " : "large ") + string.Join(" | ", heard).Replace("item_pocket", "").Replace(",", ""));
        }
        Assert.True(all.Count == 2, string.Join("\n", all));
    }
}
