using NotMyBag.Client;
using NotMyBag.Match;

namespace NotMyBag.Rules.Tests;

public class HintsTests
{
    private const float Step = 0.5f;

    private static PlayerView Now(int station, Action<PlayerView>? change = null, Phase phase = Phase.Journey)
    {
        var view = new PlayerView { Phase = phase, Deal = station, Station = station, Stations = 5, MyItem = 0 };
        change?.Invoke(view);
        return view;
    }

    /// <summary>What comes, in order, while this goes on.</summary>
    private static List<Hint> During(Hints hints, PlayerView view, float seconds, bool canRead = true, bool speaks = false)
    {
        var seen = new List<Hint>();
        for (var at = 0f; at < seconds; at += Step)
            if (hints.Step(view, 0, Step, canRead, speaks) is var hint && hint != Hint.None && (seen.Count == 0 || seen[^1] != hint)) seen.Add(hint);
        return seen;
    }

    private static void Rings(PlayerView view) => view.Rings.Add(new PlayerView.Ring { Room = TrainPlan.Cabin1, Now = BellNow.Ringing });
    private static void Hears(PlayerView view) => view.Sounds.Add(new PlayerView.Sound { Id = 1, Kind = NoiseKind.Whistle });

    [Fact]
    public void The_first_station_says_five_things_in_order_and_nothing_else()
    {
        var hints = new Hints();
        Assert.Equal(new[] { Hint.Goal }, During(hints, Now(1, null, Phase.Boarding), 10f));
        // A bell, a noise and the stained hands of the first station wait for the second.
        void Busy(PlayerView v) { Rings(v); Hears(v); v.People.Add(new PlayerView.Person { Stains = Stain.Ink }); }
        Assert.Equal(new[] { Hint.Hide }, During(hints, Now(1, Busy), 12f));
        Assert.Equal(new[] { Hint.Carry }, During(hints, Now(1, v => { Busy(v); v.Carried = 0; }), 9f));
        Assert.Equal(new[] { Hint.Notice }, During(hints, Now(1, v => { Busy(v); v.NoticeBag = 2; }), 9f));
        Assert.Empty(During(hints, Now(1, v => v.IsDark = true), 8f));
        Assert.Empty(During(hints, Now(1, v => v.Stage = Stage.Opening, Phase.Braked), 5f));
        Assert.Equal(new[] { Hint.Ask }, During(hints, Now(1, v => v.Stage = Stage.Discussion, Phase.Braked), 15f));
        Assert.Equal(new[] { Hint.Bell, Hint.Noise, Hint.Dirty }, During(hints, Now(2, Busy), 60f, true, true));
    }

    [Fact]
    public void They_come_once_and_at_most_three_in_a_journey()
    {
        var hints = new Hints();
        void Everything(PlayerView v) { Rings(v); Hears(v); (v.Carried, v.MyTray, v.IsSealed, v.NoticeBag) = (0, Tray.Item, true, 1); }
        Assert.Equal(new[] { Hint.Hide, Hint.Carry, Hint.Bell }, During(hints, Now(2, Everything), 50f));
        Assert.Equal(new[] { Hint.Noise, Hint.Sealed, Hint.Tray }, During(hints, Now(3, Everything), 50f, true, true));
        Assert.Empty(During(hints, Now(4, Everything), 50f));
        // The notice comes all the same, for its seconds do not come back.
        var late = new Hints();
        During(late, Now(2, Everything), 50f);
        Assert.Equal(new[] { Hint.Notice }, During(late, Now(2, v => v.NoticeBag = 1), 20f, true, true));
    }

    [Fact]
    public void Time_only_runs_while_it_can_be_read()
    {
        var hints = new Hints();
        During(hints, Now(1), 2f);
        // Two minutes with a bag open.
        Assert.Equal(new[] { Hint.Hide }, During(hints, Now(1, v => v.Carried = 0), 120f, false));
        Assert.Equal(new[] { Hint.Hide, Hint.Carry }, During(hints, Now(1, v => v.Carried = 0), 12f));
    }

    [Fact]
    public void The_notice_does_not_wait_and_what_nobody_could_read_comes_again()
    {
        var hints = new Hints();
        During(hints, Now(1), 1f);
        Assert.Equal(new[] { Hint.Notice, Hint.Hide }, During(hints, Now(1, v => v.NoticeBag = 0), 12f));
        // Whoever puts the item down at once has not read the one about carrying.
        During(hints, Now(1), 8f);
        Assert.Equal(new[] { Hint.Carry }, During(hints, Now(1, v => v.Carried = 0), 1f));
        Assert.Empty(During(hints, Now(1), 2f));
        Assert.Equal(new[] { Hint.Carry }, During(hints, Now(1, v => v.Carried = 0), 8f));
    }

    [Fact]
    public void Whoever_says_nothing_for_a_minute_is_told_how()
    {
        Assert.Equal(new[] { Hint.Hide, Hint.Talk }, During(new Hints(), Now(1), 80f));
        var speaks = new Hints();
        During(speaks, Now(1), 1f, true, true);
        Assert.Equal(new[] { Hint.Hide }, During(speaks, Now(1), 80f));
    }

    [Fact]
    public void None_for_whoever_watches_and_none_that_lies()
    {
        foreach (var phase in Enum.GetValues<Phase>())
            Assert.Empty(During(new Hints(), Now(1, v => (v.MyItem, v.Stage) = (PlayerView.None, Stage.Discussion), phase), 20f));
        // The quiet rooms are the dangerous ones in that station.
        Assert.DoesNotContain(Hint.Noise, During(new Hints(), Now(2, v => { Hears(v); v.Special = Special.Suspicious; }), 70f));
    }
}
