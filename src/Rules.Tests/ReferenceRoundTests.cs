using System.Text.Json;
using NotMyBag.Rules;

namespace NotMyBag.Rules.Tests;

/// <summary>
/// Replays the reference rounds in docs/pesquisa/13-prova/casos.jsonl. Three independent implementations
/// of docs/MECANICAS.md agreed on them. The format is described in FORMATO.md, in the same folder.
/// </summary>
public class ReferenceRoundTests
{
    private static readonly string[] Loud = { "shout", "laugh", "whistle", "knock" };

    [Fact]
    public void Every_reference_round_gives_the_expected_result()
    {
        var failures = new List<string>();
        var count = 0;
        foreach (var line in File.ReadLines(RepoFiles.Path("docs/pesquisa/13-prova/casos.jsonl")))
        {
            using var json = JsonDocument.Parse(line);
            var differences = Play(json.RootElement.GetProperty("cenario"), json.RootElement.GetProperty("esperado"));
            if (differences.Count > 0) failures.Add($"round {count}: {string.Join("; ", differences)}");
            count++;
        }
        Assert.Equal(1000, count);
        Assert.True(failures.Count == 0, $"{failures.Count} rounds differ\n{string.Join("\n", failures.Take(5))}");
    }

    private static List<string> Play(JsonElement s, JsonElement expected)
    {
        // They are from before an item at home was worth less.
        var config = new RulesConfig { HiddenOwnBag = -1 };
        var players = Strings(s.GetProperty("players"));
        var rooms = players.Select(p => s.GetProperty("rooms").GetProperty(p).GetString()!).ToList();
        var roomNames = new List<string> { "C1", "C2", "C3", "BG", "RES", "COR" };
        var items = players.Select(p =>
        {
            var o = s.GetProperty("objects").GetProperty(p);
            var id = o.GetProperty("id").GetString()!;
            return new ItemSetup(id, o.GetProperty("size").GetString() == "G" ? ItemSize.Large : ItemSize.Small,
                Trait(o.GetProperty("trait").GetString()!), s.GetProperty("order").GetProperty(id).GetDouble());
        }).ToList();
        var clock = s.GetProperty("clock");
        var draws = s.GetProperty("draws");
        var setup = new RoundSetup(rooms.Select(r => roomNames.IndexOf(r)).ToList(), items,
            Ms(clock.GetProperty("notice")), Ms(clock.GetProperty("tunnel")), Ms(clock.GetProperty("brake")),
            s.GetProperty("station").GetInt32() == s.GetProperty("stations").GetInt32(), s.GetProperty("noise_rule").GetBoolean(),
            draws.GetProperty("notice").GetDouble(), draws.GetProperty("brake").EnumerateArray().Select(x => x.GetDouble()).ToList());
        var round = new Round(setup, config);
        int Player(string name) => players.IndexOf(name);
        int Item(string id) => items.FindIndex(i => i.Id == id);

        foreach (var e in s.GetProperty("events").EnumerateArray())
        {
            var t = Ms(e.GetProperty("t"));
            string Text(string key) => e.GetProperty(key).GetString()!;
            switch (Text("type"))
            {
                case "open": round.Open(Player(Text("p")), Player(Text("bag")), t); break;
                case "close": round.Close(Player(Text("p")), t); break;
                case "take": round.Take(Player(Text("p")), Item(Text("obj")), t); break;
                case "put": round.Put(Player(Text("p")), t); break;
                case "pass": round.Pass(Player(Text("p")), Player(Text("to")), e.GetProperty("accept").GetBoolean(), t); break;
                case "noise": if (Loud.Contains(Text("kind"))) round.Noise(Player(Text("p")), roomNames.IndexOf(Text("room")), t); break;
                case "ring": round.Ring(Item(Text("obj")), roomNames.IndexOf(Text("room")), t); break;
                case "leave": round.Leave(Player(Text("p")), t); break;
                default: throw new InvalidDataException(Text("type"));
            }
        }

        var inspection = round.Inspect();
        var ballots = inspection.Trials.Select(item => (IReadOnlyList<int>)players.Select(p =>
            s.GetProperty("votes").TryGetProperty(items[item].Id, out var v) && v.TryGetProperty(p, out var x) && x.ValueKind == JsonValueKind.String
                ? Player(x.GetString()!) : Court.NoVote).ToList()).ToList();
        var result = Court.Judge(setup, config, round, inspection, ballots);

        var differences = new List<string>();
        void Check(string what, string want, string got)
        {
            if (want != got) differences.Add($"{what}: expected {want}, got {got}");
        }
        string Name(int player) => player < 0 ? "" : players[player];
        string Points(IReadOnlyDictionary<int, int> points) => Join(points.Select(p => $"{roomNames[p.Key]}={p.Value}").OrderBy(x => x, StringComparer.Ordinal));
        string Place(int item) => round.HolderOf(item) >= 0 ? "held:" + Name(round.HolderOf(item)) : "bag:" + Name(round.BagOf(item));

        Check("spent", Map(expected, "spent"), Join(players.Select((p, i) => $"{p}={round.NoiseSpent(i)}")));
        Check("points_before", Map(expected, "points_before"), Points(round.PointsBeforeNotice));
        Check("points_after", Map(expected, "points_after"), Points(round.PointsAfterNotice));
        Check("notice_bag", expected.GetProperty("notice_bag").GetString()!, Name(round.NoticeBag));
        Check("opened", Join(Strings(expected.GetProperty("opened"))), Join(inspection.OpenedBags.Select(Name)));
        Check("final", Map(expected, "final"), Join(items.Select((o, i) => $"{o.Id}={Place(i)}").OrderBy(x => x, StringComparer.Ordinal)));
        Check("trials", Join(expected.GetProperty("trials").EnumerateArray().Select(t =>
                $"{t.GetProperty("obj").GetString()}/{t.GetProperty("against").GetString()}/{t.GetProperty("convicted").GetString()}")),
            Join(inspection.Trials.Select((item, i) => $"{items[item].Id}/{Place(item).Split(':')[1]}/{Name(result.Convicted[i])}")));
        Check("untried", Join(Strings(expected.GetProperty("untried"))), Join(inspection.Untried.Select(i => items[i].Id).OrderBy(x => x, StringComparer.Ordinal)));
        Check("stained", Join(Strings(expected.GetProperty("stained"))), Join(players.Where((_, i) => round.IsStained(i))));
        Check("coins", Map(expected, "coins"), Join(players.Select((p, i) => $"{p}={result.Coins[i]}")));
        return differences;
    }

    private static ItemTrait Trait(string name) => name switch
    {
        "sujo" => ItemTrait.Dirty, "barulhento" => ItemTrait.Noisy, "cheiroso" => ItemTrait.Smelly,
        "vivo" => ItemTrait.Alive, "normal" => ItemTrait.Normal, _ => throw new InvalidDataException(name)
    };

    private static int Ms(JsonElement seconds) => (int)Math.Round(seconds.GetDouble() * 1000);
    private static List<string> Strings(JsonElement array) => array.EnumerateArray().Select(x => x.GetString()!).ToList();
    private static string Join(IEnumerable<string> parts) => string.Join(",", parts);
    private static string Map(JsonElement parent, string key) =>
        Join(parent.GetProperty(key).EnumerateObject().Select(p => $"{p.Name}={p.Value}").OrderBy(x => x, StringComparer.Ordinal));
}
