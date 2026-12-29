using System.Reflection;
using NotMyBag.Client;
using NotMyBag.Host;
using NotMyBag.Match;

namespace NotMyBag.Rules.Tests;

/// <summary>A table where the test chooses the item of each seat, for any number of people and all twelve items. The first draws are those that shuffle the items, so it makes them up.</summary>
internal sealed class World
{
    public readonly Table Table;
    public readonly int People;
    public int Now;
    public readonly (float X, float Z)[] Where = Enumerable.Repeat((5f, 2.8f), Table.MaxSeats + 1).ToArray();

    public World(int people, int[] kinds, int seed, RulesConfig? config = null, Special special = Special.None, bool watcher = false, bool timed = true, int fastest = 0, bool named = false)
    {
        People = people;
        config ??= new RulesConfig();
        config.FastestMmPerSecond = fastest;
        var rest = new Random(seed);
        var crafted = new Queue<double>();
        if (timed && config.SpecialsFromStation == 1) crafted.Enqueue(((int)special - 1 + 0.5) / 3.0);
        var n = config.ItemKinds;
        var target = kinds.Concat(Enumerable.Range(0, n).Except(kinds)).ToArray();
        var list = Enumerable.Range(0, n).ToList();
        for (var i = n - 1; i > 0; i--)
        {
            var j = list.IndexOf(target[i]);
            crafted.Enqueue((j + 0.5) / (i + 1));
            (list[i], list[j]) = (list[j], list[i]);
        }
        Table = new Table(config, () => crafted.Count > 0 ? crafted.Dequeue() : rest.NextDouble());
        if (watcher) Table.Sit(Limits.WatcherSeat, 5f, 1f);
        for (var i = 0; i < people; i++) Table.Sit(i, 5f, 2.8f, named ? "steam-" + i : "");
        if (timed) Table.StartMatch(0); else Table.Deal(0);
        for (var i = 0; i < kinds.Length; i++) Assert.Equal(kinds[i], Table.View(i).MyItem);
        if (timed && config.SpecialsFromStation == 1) Assert.Equal(special, Table.View(0).Special);
    }

    public bool Do(int who, Ask ask, int index = 0) => Table.Do(who, ask, index, Where[who].X, Where[who].Z, Now);

    public void Go(int who, float x, float z)
    {
        Where[who] = (x, z);
        Table.MoveTo(who, x, z, Now);
    }

    public (float X, float Z) BagPlace(int bag)
    {
        var b = Table.View(0).Bags[bag];
        return TrainPlan.BagPlace(b.Room, b.Place);
    }

    public void GoToBag(int who, int bag)
    {
        var (x, z) = BagPlace(bag);
        Go(who, x, z - 0.7f);
    }

    public void GoToCounter(int who) => Go(who, TrainPlan.Counter.X, TrainPlan.Counter.Z + 0.3f);

    public void Wait(int ms)
    {
        Now += ms;
        Table.Tick(Now);
    }

    public void WaitFor(Func<PlayerView, bool> moment, int step = 100)
    {
        for (var steps = 0; !moment(Table.View(0)); steps++)
        {
            Assert.True(steps < 6000, "it never came");
            Wait(step);
        }
    }

    public void Open(int who, int bag)
    {
        GoToBag(who, bag);
        Assert.True(Do(who, Ask.OpenBag, bag));
        Wait(2000);
        Assert.True(Table.View(who).IsBagOpen);
    }

    public void Move(int who, int kind, int from, int to)
    {
        Open(who, from);
        Assert.True(Do(who, Ask.Take, kind));
        Open(who, to);
        Assert.True(Do(who, Ask.Put));
        Assert.True(Do(who, Ask.CloseBag));
    }

    /// <summary>Closes every door of a room, by the hand of this player.</summary>
    public void Shut(int who, int room)
    {
        for (var d = 0; d < TrainPlan.Doorways.Count; d++)
        {
            var door = TrainPlan.Doorways[d];
            if (!door.HasDoor || (door.A != room && door.B != room) || (Table.View(0).ClosedDoors >> d & 1) != 0) continue;
            Go(who, door.X, door.Z);
            Assert.True(Do(who, Ask.Door, d));
        }
    }

    public T Secret<T>(string field) => (T)typeof(Table).GetField(field, BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(Table)!;

    /// <summary>When the tunnel of this station ends, in the time of the test.</summary>
    public int TunnelEnd => Secret<int>("_startMs") + Secret<RoundSetup>("_setup").TunnelMs + Secret<RulesConfig>("_now").TunnelMs;
    public int Brake => Secret<int>("_startMs") + Secret<RoundSetup>("_setup").BrakeMs;

    /// <summary>Everything a view says, in words, to show where two of them differ.</summary>
    public static string Describe(PlayerView view)
    {
        var parts = new List<string>();
        foreach (var field in typeof(PlayerView).GetFields(BindingFlags.Public | BindingFlags.Instance).OrderBy(f => f.Name))
        {
            var value = field.GetValue(view);
            if (value is System.Collections.IEnumerable many && value is not string)
            {
                var items = new List<string>();
                foreach (var one in many) items.Add(One(one));
                parts.Add($"{field.Name}=[{string.Join(" | ", items)}]");
            }
            else parts.Add($"{field.Name}={value}");
        }
        return string.Join("; ", parts);
    }

    private static string One(object? one)
    {
        if (one == null || one.GetType().IsPrimitive) return one?.ToString() ?? "";
        return string.Join(",", one.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance).Select(f => $"{f.Name}:{f.GetValue(one)}"));
    }

    /// <summary>The fields in which two views differ.</summary>
    public static string Difference(PlayerView a, PlayerView b)
    {
        var (x, y) = (Describe(a).Split("; "), Describe(b).Split("; "));
        return string.Join("  ///  ", Enumerable.Range(0, x.Length).Where(i => x[i] != y[i]).Select(i => $"{x[i]}  <>  {y[i]}"));
    }
}

/// <summary>Whole matches with the head of a stand-in in every seat.</summary>
internal sealed class Crowd
{
    public readonly Table Table;
    public readonly Passenger[] Minds;
    public int Now;

    public Crowd(int people, int seed, RulesConfig config)
    {
        Table = new Table(config, new Random(seed).NextDouble);
        for (var i = 0; i < people; i++) Table.Sit(i, 5f, 2.8f);
        Minds = Enumerable.Range(0, people).Select(i => new Passenger(i, new Random(seed * 131 + i * 7 + 1).NextDouble)).ToArray();
        Table.StartMatch(0);
    }

    public void Step(int ms)
    {
        Now += ms;
        Table.Tick(Now);
        for (var seat = 0; seat < Minds.Length; seat++)
        {
            var mind = Minds[seat];
            var s = seat;
            var others = Minds.Where(m => m != mind).Select(m => (m.X, m.Z)).ToList();
            mind.Step(Now, Table.View(seat), others, (ask, index) => { Table.MoveTo(s, mind.X, mind.Z, Now); return Table.Do(s, ask, index, mind.X, mind.Z, Now); });
            Table.MoveTo(seat, mind.X, mind.Z, Now);
        }
    }
}
