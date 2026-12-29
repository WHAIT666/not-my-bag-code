using NotMyBag.Rules.Tests;
using NotMyBag.Client;

namespace Rules.Tests;

public class LandscapeTests
{
    // How far each model reaches towards the train, from art/paisagem.py. -checkOutside measures the real ones.
    private static float Reach(in Placed one) => one.Scale * one.Thing switch
    {
        Thing.TelegraphPole or Thing.TelegraphWires => 0.95f, Thing.Fence => 0.1f, Thing.Hedge => 0.7f, Thing.BridgeTruss => 0.21f, Thing.BridgeDeck => 1.3f, Thing.Platform => 0.06f, Thing.Signal => 1.4f, Thing.Bush => 1.65f,
        Thing.TreeBroad => 3.4f, Thing.TreeBareA or Thing.TreeBareB => 4.5f, Thing.Church => 9f, Thing.HouseA or Thing.HouseB or Thing.HouseC => 7f,
        Thing.Canopy or Thing.StationHouse => -1.2f, Thing.StationName => 0.1f, Thing.StationTrolley => 1.1f, Thing.StationBench => 0.6f, _ => 2.6f
    };

    private static float Away(in Placed one) => one.Z > TrainPlan.Width / 2 ? one.Z - TrainPlan.Width : -one.Z;

    private static List<Placed> Journey(int night, int station, float metres = 2400f)
    {
        var all = new List<Placed>();
        var land = new Landscape(night, station);
        for (var i = -3; i * Landscape.Stretch < metres; i++) land.Fill(i, all);
        return all;
    }

    [Fact]
    public void NothingGoesThroughTheTrain()
    {
        for (var night = 0; night < 60; night++)
            foreach (var one in Journey(night, 1 + night % 5).Concat(Landscape.Station()))
            {
                var away = Away(one);
                Assert.True(away - Reach(one) >= TrainLayout.WallThickness + Landscape.Clearance - 0.15f, $"{one.Thing} at {away:F2} m in night {night}");
            }
    }

    [Fact]
    public void EveryPcSeesTheSameAndEachStationIsAnotherLand()
    {
        Assert.Equal(Journey(12, 3), Journey(12, 3));
        Assert.NotEqual(Journey(12, 3), Journey(12, 4));
        Assert.NotEqual(Journey(12, 3), Journey(13, 3));
        // A stretch does not depend on which was asked for before.
        var (whole, part) = (Journey(12, 3), new List<Placed>());
        new Landscape(12, 3).Fill(7, part);
        Assert.Equal(whole.Where(p => part.Contains(p)), part);
    }

    [Fact]
    public void TheLandNeverRepeats()
    {
        var all = Journey(5, 2, 8000f).Where(p => p.Thing is not (Thing.TelegraphPole or Thing.TelegraphWires)).ToList();
        var stretches = all.GroupBy(p => Math.Floor(p.X / Landscape.Stretch)).Select(g => string.Join(" ", g.Select(p => $"{p.Thing}{p.X - g.Key * Landscape.Stretch:F0}{p.Z:F0}"))).ToList();
        Assert.Equal(stretches.Count, stretches.Distinct().Count());
    }

    // Before the earliest tunnel the train has gone more than 750 m.
    [Fact]
    public void EveryJourneyShowsAVillageAndABridge()
    {
        for (var night = 0; night < 60; night++)
        {
            var seen = Journey(night, 2, 960f);
            Assert.Contains(seen, p => p.Thing == Thing.Church && p.X is > 150f and < 800f);
            Assert.Equal(22, seen.Count(p => p.Thing == Thing.BridgeTruss && p.X is > 150f and < 800f));
        }
    }

    [Fact]
    public void NothingStandsInTheRiver()
    {
        for (var night = 0; night < 60; night++)
        {
            var land = new Landscape(night, 1);
            foreach (var one in Journey(night, 1))
                if (one.Thing is not (Thing.BridgeTruss or Thing.BridgeDeck or Thing.TelegraphWires)) Assert.False(land.IsWater(one.X, one.Z), $"{one.Thing} in the water");
        }
    }

    // The speeds are those of Outside, which needs the Unity engine.
    [Fact]
    public void NoStationStandsInTheWater()
    {
        const float speed = 16f, speeding = 2f, stop = 75f;
        var rules = new NotMyBag.Rules.RulesConfig();
        float Gone(int ms) => speed * (ms / 1000f - speed / speeding / 2f) + stop + TrainPlan.Length / 2;
        var (first, last) = (Gone(rules.TunnelFromMs + rules.TunnelMs + rules.BrakeAfterTunnelMs), Gone(rules.JourneyMs));
        for (var night = 0; night < 200; night++)
            for (var x = first - Landscape.StationHalf; x <= last + Landscape.StationHalf; x += 3f)
                foreach (var z in new[] { -15f, 0f, 20f }) Assert.False(new Landscape(night, 3).IsWater(x, z, 5f), $"water at {x} in night {night}");
    }

    // Half of what goes by, but never the station, the bridge, the poles or the church.
    [Fact]
    public void TheLowestQualityLeavesOutHalf()
    {
        var all = Journey(9, 1);
        Assert.InRange(all.Count(p => p.IsExtra) / (float)all.Count, 0.38f, 0.52f);
        Assert.DoesNotContain(all, p => p.IsExtra && p.Thing is Thing.BridgeTruss or Thing.BridgeDeck or Thing.TelegraphPole or Thing.Church);
        Assert.DoesNotContain(Landscape.Station(), p => p.IsExtra);
    }

    [Fact]
    public void TheTrainArrivesWhereTheNextStationBegins()
    {
        for (var station = 1; station < 5; station++) Assert.NotEqual(Landscape.NameOf(7, station), Landscape.NameOf(7, station - 1));
        Assert.InRange(Landscape.NameOf(32767, 99), 0, Landscape.Names - 1);
        // The screens say what the plates say: art/paisagem.py draws them.
        var plates = File.ReadAllLines(RepoFiles.Path("art/paisagem.py")).Single(l => l.StartsWith("NAMES = "));
        Assert.Equal(plates.Split('\'').Where((_, i) => i % 2 == 1), Landscape.StationNames.Select(n => n.ToUpperInvariant()));
        Assert.Equal(Landscape.Names, Landscape.StationNames.Length);
        // The last window of the trial camera sees a name.
        var middle = TrainPlan.Rooms[TrainPlan.Restaurant].CentreX - TrainPlan.Length / 2;
        Assert.Contains(Landscape.Station(), p => p.Thing == Thing.StationName && p.Z > 0 && Math.Abs(p.X - middle) < 1f);
    }
}
