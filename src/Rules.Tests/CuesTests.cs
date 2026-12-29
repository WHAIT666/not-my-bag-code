using NotMyBag.Client;
using NotMyBag.Host;
using NotMyBag.Match;
using NotMyBag.Audio;

namespace NotMyBag.Rules.Tests;

public partial class TableTests
{
    // These come from walking, menus, weather, chance, or a door that meets somebody, and not from the view.
    private static readonly string[] NotFromTheView =
    {
        "step_wood", "step_carpet", "door_bump", "bag_locked", "serve_crates",
        "ui_move", "ui_select", "ui_back", "ui_error", "ui_copied", "room_join", "room_leave", "weather_rain_loop", "weather_wind_loop", "weather_thunder", "music_menu", "music_lobby"
    };

    private static readonly string[] Characters = { "widow", "salesman", "maestro", "nurse" };

    /// <summary>Six people play at random for many stations. Every sound that a view can ask for must come up, and exist.</summary>
    [Fact]
    public void Every_sound_of_the_match_is_asked_for_and_is_in_the_list()
    {
        var heard = new System.Collections.Concurrent.ConcurrentDictionary<string, bool>();
        Parallel.For(1, 33, seed =>
        {
            var game = new Game(Array.Empty<int>(), 4, true, seed, 12);
            void Listen(int i)
            {
                foreach (var held in Cues.Going(game.Table.View(i), i, s => TrainPlan.RoomAt(game.Where[s].X, game.Where[s].Z))) heard[held.Cue.Sound] = true;
            }
            var random = new Random(seed);
            var before = Enumerable.Range(0, 4).Select(i => game.Table.View(i)).ToList();
            while (game.Table.View(0).Phase != Phase.Final && game.Now < 900000)
            {
                var who = random.Next(4);
                var view = game.Table.View(who);
                var index = random.Next(6);
                if (view.Stage == Stage.Voting) game.Do(who, Ask.Vote, index);
                if (random.Next(3) == 0) game.Do(who, Ask.Say, Saying.Pack((Phrase)random.Next(8)));
                if (random.Next(3) == 0) game.Do(who, Ask.Say, random.Next(3) switch { 0 => Saying.Pack(Phrase.SawInRoom, index, index), 1 => Saying.Pack(Phrase.WasServing, room: index), _ => Saying.Pack((Phrase)(1 + random.Next(9)), index) });
                if (view.Phase == Phase.Journey)
                    switch (random.Next(9))
                    {
                        case 0: game.GoToBag(who, index % 4); game.Do(who, Ask.OpenBag, index % 4); break;
                        case 1: if (view.Contents.Count > 0) game.Do(who, Ask.Take, view.Contents[0]); break;
                        case 2: game.Do(who, Ask.Put); break;
                        case 3: if (Enumerable.Range(0, 4).Any(i => game.Table.View(i).MyTray == Tray.Empty)) who = Enumerable.Range(0, 4).First(i => game.Table.View(i).MyTray == Tray.Empty); GoToCounter(game, who); game.Do(who, view.MyTray == Tray.Soup && index < 2 ? Ask.ReturnTray : Ask.TakeTray); break;
                        case 4: game.Do(who, view.MyTray == Tray.Item ? Ask.Uncover : Ask.Cover); break;
                        case 5: game.Do(who, Ask.Noise, 1 + index % 3); break;
                        case 6:
                            var ring = view.Rings.FindIndex(r => r.Now == BellNow.Ringing);
                            if (ring >= 0 && view.Rings[ring].Kind == BellKind.Soup) who = Enumerable.Range(0, 4).OrderByDescending(i => game.Table.View(i).MyTray).First(i => game.Table.View(i).MyTray != Tray.Empty);
                            for (var i = 0; ring >= 0 && i < (view.Rings[ring].Kind == BellKind.Together ? 4 : 1); i++) { GoToServe(game, (who + i) % 4, view.Rings[ring]); game.Do((who + i) % 4, Ask.Serve); }
                            break;
                        case 7: var d = random.Next(TrainPlan.Doorways.Count); game.Go(who, TrainPlan.Doorways[d].X, TrainPlan.Doorways[d].Z); game.Do(who, Ask.Door, d); break;
                        case 8:
                            var to = (who + 1) % 4;
                            game.Go(to, game.Where[who].X, game.Where[who].Z);
                            if (game.Do(who, Ask.Give, to) && index > 0) game.Do(to, Ask.Accept, who);
                            break;
                    }
                for (var step = 0; step < 2; step++)
                {
                    game.Wait(350);
                    for (var i = 0; i < 4; i++)
                    {
                        var now = game.Table.View(i);
                        foreach (var cue in Cues.Between(before[i], now, i)) heard[cue.Sound] = true;
                        Listen(i);
                        before[i] = now;
                    }
                }
            }
            Listen(0);
        });
        var names = heard.Keys.SelectMany(n => n.Contains("{0}") ? Characters.Select(c => string.Format(n, c)) : new[] { n }).ToHashSet();
        Assert.Empty(names.Except(SoundList.ByName.Keys));
        Assert.Empty(SoundList.ByName.Keys.Except(names).Except(NotFromTheView).Order());
        Assert.Empty(NotFromTheView.Intersect(names));
    }

    [Fact]
    public void Taking_something_out_is_heard_only_by_those_who_have_the_bag_open()
    {
        var game = new Game(new[] { Cheese, Bottle }, 4, true);
        game.WaitFor(v => v.Phase == Phase.Journey);
        game.Open(Rui, Ana);
        game.Open(Ana, Ana);
        var before = Enumerable.Range(0, 4).Select(i => game.Table.View(i)).ToList();
        Assert.True(game.Do(Ana, Ask.Take, Cheese));
        var heard = Enumerable.Range(0, 4).Select(i => Cues.Between(before[i], game.Table.View(i), i).Select(c => c.Sound).ToList()).ToList();
        Assert.Equal(new[] { "bag_take", "item_pocket" }, heard[Ana]);
        Assert.Equal(new[] { "bag_take" }, heard[Rui]);
        Assert.Empty(heard[Bia]);
        Assert.Empty(heard[3]);
    }

    [Fact]
    public void An_empty_tray_fills_at_the_counter()
    {
        var game = new Game(new[] { Bottle, Cheese }, 4, true);
        game.WaitFor(v => v.Phase == Phase.Journey);
        GoToCounter(game, Ana);
        Assert.True(game.Do(Ana, Ask.TakeTray));
        game.Open(Ana, Ana);
        Assert.True(game.Do(Ana, Ask.Take, Bottle));
        Assert.True(game.Do(Ana, Ask.Cover));
        Assert.True(game.Do(Ana, Ask.Uncover));
        GoToCounter(game, Ana);
        var before = game.Table.View(Ana);
        Assert.Equal(Tray.Empty, before.MyTray);
        Assert.True(game.Do(Ana, Ask.TakeTray));
        Assert.Contains("tray_fill", Cues.Between(before, game.Table.View(Ana), Ana).Select(c => c.Sound));
    }

    [Fact]
    public void The_same_view_makes_no_sound()
    {
        var game = new Game(new[] { Cheese, Bottle }, 4, true);
        for (var i = 0; i < 200; i++)
        {
            game.Wait(500);
            Assert.Empty(Cues.Between(game.Table.View(Ana), PlayerView.FromBytes(game.Table.View(Ana).ToBytes()), Ana));
        }
    }
}
