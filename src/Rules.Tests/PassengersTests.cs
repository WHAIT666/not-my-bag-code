using NotMyBag.Client;
using NotMyBag.Host;
using NotMyBag.Match;

namespace NotMyBag.Rules.Tests;

/// <summary>One person alone with three stand-ins: they must give that person something to see, to serve against and to argue about.</summary>
public class PassengersTests
{
    [Fact]
    public void Stand_ins_walk_hide_serve_and_vote()
    {
        int stations = 0, moves = 0, served = 0, bells = 0, votes = 0, trials = 0, right = 0;
        float walked = 0;
        int still = 0, crowded = 0;
        var gate = new object();
        Parallel.For(1, 13, seed =>
        {
            var table = new Table(new RulesConfig(), new Random(seed).NextDouble);
            table.Sit(0, 5f, 1f);
            table.StartMatch(0);
            var last = new Dictionary<int, (int X, int Z)>();
            var counted = false;
            for (var ms = 0; table.View(0).Phase != Phase.Final; ms += 33)
            {
                table.Tick(ms);
                var view = table.View(0);
                foreach (var p in view.Passengers)
                {
                    Assert.True(TrainPlan.RoomAt(p.X / 100f, p.Z / 100f) >= 0, "a stand-in left the train");
                    if (view.Phase == Phase.Journey)
                        Assert.All(Furnishing.Solid, b => Assert.True(Paths.Away(b, p.X / 100f, p.Z / 100f) > 0.15f, $"a stand-in walks through a piece at {p.X} {p.Z}"));
                    if (last.TryGetValue(p.Seat, out var was) && view.Phase == Phase.Journey)
                    {
                        var step = MathF.Sqrt((p.X - was.X) * (p.X - was.X) + (p.Z - was.Z) * (p.Z - was.Z)) / 100f;
                        Assert.True(step < 0.25f, $"a jump of {step} m");
                        lock (gate) walked += step;
                    }
                    if (view.Phase == Phase.Journey && last.TryGetValue(p.Seat, out var at) && at == (p.X, p.Z))
                    {
                        var close = view.Passengers.Any(o => o.Seat != p.Seat && last.TryGetValue(o.Seat, out var was2) && was2 == (o.X, o.Z) && MathF.Abs(o.X - p.X) + MathF.Abs(o.Z - p.Z) < 40);
                        lock (gate) { still++; if (close) crowded++; }
                    }
                    last[p.Seat] = (p.X, p.Z);
                }
                if (view.Phase == Phase.Boarding) { last.Clear(); counted = false; }
                if (view.Stage != Stage.Replay || counted) continue;
                counted = true;
                lock (gate)
                {
                    stations++;
                    moves += view.Moves.Count(m => !m.Out);
                    bells += view.Rings.Count;
                    served += view.Rings.Count(r => r.Now == BellNow.Served);
                    trials += view.Trials;
                    votes += view.Votes.Count;
                    right += view.Votes.Count(v => view.Truths.Any(t => t.Kind == v.Kind && t.Owner == v.For));
                }
            }
        });
        var report = $"{stations} stations: {moves / (float)stations:F1} items hidden, {served} of {bells} bells served, {votes} votes in {trials} trials, {right * 100 / votes}% right, {walked / stations:F0} m walked";
        Assert.Equal(60, stations);
        Assert.True(moves > stations && moves < 5 * stations, report);
        Assert.True(served > bells * 0.4 && served < bells, report);
        Assert.Equal(trials * 3, votes);
        // Better than chance, and far from sure.
        Assert.True(right > votes * 0.25 && right < votes * 0.75, report);
        Assert.True(walked > 80 * stations, report);
        // Standing inside one another is for moments, not a habit.
        Assert.True(crowded < still * 0.02, $"{crowded} of {still} moments standing inside somebody");
    }
}
