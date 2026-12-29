using System.IO.Compression;
using System.Text.Json;
using NotMyBag.Rules;

namespace NotMyBag.Rules.Tests;

/// <summary>
/// The service rules against docs/pesquisa/24-prova-do-servico: 1 000 rounds on which two separate implementations
/// of docs/MECANICAS.md agreed. The format is described in formato.md, in the same folder.
/// </summary>
public class ServiceTests
{
    private const int Counter = 6;

    [Fact]
    public void Every_reference_round_gives_the_expected_result()
    {
        var failures = new List<string>();
        var round = 0;
        foreach (var (scene, want) in Lines("casos").Zip(Lines("respostas")))
        {
            using var a = JsonDocument.Parse(scene);
            using var b = JsonDocument.Parse(want);
            var got = Play(a.RootElement);
            foreach (var part in b.RootElement.EnumerateObject())
                if (JsonSerializer.Serialize(part.Value) != got[part.Name]) failures.Add($"round {round}, {part.Name}: expected {Short(JsonSerializer.Serialize(part.Value))}, got {Short(got[part.Name])}");
            round++;
        }
        Assert.Equal(1000, round);
        Assert.True(failures.Count == 0, $"{failures.Count} differences\n{string.Join("\n", failures.Take(8))}");
    }

    private static string Short(string s) => s.Length <= 400 ? s : s[..400];

    private static IEnumerable<string> Lines(string name)
    {
        using var file = new StreamReader(new GZipStream(File.OpenRead(RepoFiles.Path($"docs/pesquisa/24-prova-do-servico/{name}.jsonl.gz")), CompressionMode.Decompress));
        while (file.ReadLine() is { } line) if (line.Length > 0) yield return line;
    }

    private static Dictionary<string, string> Play(JsonElement s)
    {
        // They are from when a person could win two tips in a station.
        var config = new RulesConfig { TipsPerStation = 2 };
        var n = s.GetProperty("n").GetInt32();
        var homes = Ints(s.GetProperty("casa"));
        var items = s.GetProperty("grande").EnumerateArray().Select((g, i) => new ItemSetup(i.ToString(), g.GetBoolean() ? ItemSize.Large : ItemSize.Small, ItemTrait.Normal, 0)).ToList();
        // The draw that makes the inspector choose the bag of the case, whatever the points. Weights are 2 + points of the room.
        var notice = s.GetProperty("mala_aviso").GetInt32();
        Service? service = null;
        double NoticeDraw()
        {
            var weights = homes.Select(room => 2 + service!.Round.PointsBeforeNotice.GetValueOrDefault(room)).ToList();
            return (weights.Take(notice).Sum() + 0.5) / weights.Sum();
        }
        var brake = s.GetProperty("travagem").GetInt32();
        var noticeMs = s.GetProperty("aviso").GetInt32();
        var bells = s.GetProperty("campainhas").EnumerateArray().Select(b => new Bell(AfterTunnel(b.GetProperty("t").GetInt32()), b.GetProperty("sala").GetInt32(),
            b.GetProperty("tipo").GetString() switch { "sopa" => BellKind.Soup, "janela" => BellKind.Window, _ => BellKind.Together })).ToList();
        int AfterTunnel(int t) => t >= s.GetProperty("tunel").GetInt32() && t < s.GetProperty("tunel").GetInt32() + config.TunnelMs ? s.GetProperty("tunel").GetInt32() + config.TunnelMs : t;

        // The draw is fixed at boarding, so the round is played twice: first to learn the points, then with the right draw.
        var draw = 0.0;
        List<bool> accepted = new();
        for (var pass = 0; pass < 2; pass++)
        {
            var setup = new RoundSetup(homes, items, noticeMs, s.GetProperty("tunel").GetInt32(), brake, s.GetProperty("ultima").GetBoolean(), s.GetProperty("regra_barulho").GetBoolean(), draw, new double[n]);
            service = new Service(setup, config, new Round(setup, config), bells);
            accepted = new List<bool>();
            var rooms = homes.ToArray();
            foreach (var e in s.GetProperty("acoes").EnumerateArray())
            {
                var t = e.GetProperty("t").GetInt32();
                var j = e.GetProperty("j").GetInt32();
                int Number(string key) => e.GetProperty(key).GetInt32();
                var ok = false;
                switch (e.GetProperty("a").GetString())
                {
                    case "ir": ok = service.Walk(j, t); if (ok) rooms[j] = Number("sala"); break;
                    case "abrir": ok = homes[Number("mala")] == rooms[j] && service.Open(j, Number("mala"), t); break;
                    case "fechar": ok = service.Close(j, t); break;
                    case "tirar": ok = service.Take(j, Number("obj"), t); break;
                    case "meter": ok = service.Put(j, t); break;
                    case "tabuleiro": ok = rooms[j] == Counter && service.TakeTray(j, t); break;
                    case "devolver": ok = rooms[j] == Counter && service.ReturnTray(j, t); break;
                    case "tapar": ok = service.Cover(j, t); break;
                    case "destapar": ok = service.Uncover(j, t); break;
                    case "servir": ok = service.Serve(j, rooms[j], t); break;
                    case "levantar": ok = rooms[j] == rooms[Number("alvo")] && service.Lift(j, Number("alvo"), t); break;
                    case "gritar": service.Noise(j, rooms[j], t); ok = !service.Round.IsBraked && !service.Round.HasLeft(j); break;
                    case "sair": ok = service.Leave(j, t); break;
                }
                accepted.Add(ok);
            }
            service.Advance(brake);
            draw = NoticeDraw();
        }
        Assert.Equal(notice, service!.Round.NoticeBag);

        var r = service.Round;
        int?[] Moments(Service.BellState b) => new int?[] { b.ComplaintMs == int.MaxValue ? null : b.Bell.RingMs, b.ServedMs < 0 ? null : b.ServedMs, b.ComplainedMs < 0 ? null : b.ComplainedMs };
        string Place(int item)
        {
            if (r.HolderOf(item) is var p && p < 0) return $"mala {r.BagOf(item)}";
            return service.TrayOf(p) == Tray.Item ? $"tampa {p}" : items[item].Size == ItemSize.Large || service.IsShown(p) ? $"mao {p}" : $"casaco {p}";
        }
        var players = Enumerable.Range(0, n).ToList();
        return new Dictionary<string, string>
        {
            ["aceites"] = JsonSerializer.Serialize(accepted),
            ["campainhas"] = JsonSerializer.Serialize(service.AllBells.Select(b => new { toca = Moments(b)[0], servida = Moments(b)[1], por = b.ServedBy, queixa = Moments(b)[2] })),
            ["gorjetas"] = JsonSerializer.Serialize(players.Select(service.Tips)),
            ["barulho_aviso"] = JsonSerializer.Serialize(Enumerable.Range(0, 6).Select(room => r.PointsBeforeNotice.GetValueOrDefault(room))),
            ["barulho_travagem"] = JsonSerializer.Serialize(Enumerable.Range(0, 6).Select(room => r.PointsAfterNotice.GetValueOrDefault(room))),
            ["onde"] = JsonSerializer.Serialize(players.Select(Place)),
            ["tabuleiro"] = JsonSerializer.Serialize(players.Select(p => service.TrayOf(p) switch { Tray.Soup => "sopa", Tray.Item => "objeto", Tray.Empty => "vazio", _ => "nada" })),
            ["apanhados"] = JsonSerializer.Serialize(players.Where(p => r.CarriedBy(p) >= 0))
        };
    }

    private static List<int> Ints(JsonElement array) => array.EnumerateArray().Select(x => x.GetInt32()).ToList();

    [Fact]
    public void Drawn_bells_follow_rules_29_to_33()
    {
        var config = new RulesConfig();
        var random = new Random(5);
        for (var i = 0; i < 20000; i++)
        {
            var players = random.Next(3, 7);
            var rooms = Enumerable.Range(0, 6).OrderBy(_ => random.Next()).Take(Math.Min(4, players)).ToList();
            var notice = random.Next(config.NoticeFromMs, config.NoticeToMs + 1);
            var tunnel = random.Next(config.TunnelFromMs, config.TunnelToMs + 1);
            var bells = Bells.Draw(config, players, rooms, notice, tunnel, random.NextDouble);
            Assert.Equal(players <= 4 ? 4 : players, bells.Count);
            Assert.Equal(players <= 4 ? 2 : 3, bells.Count(b => b.Kind == BellKind.Soup));
            Assert.Equal(players < 6 ? 1 : 2, bells.Count(b => b.Kind == BellKind.Window));
            Assert.Single(bells, b => b.Kind == BellKind.Together);
            Assert.All(bells, b => Assert.Contains(b.Room, rooms));
            Assert.All(bells, b => Assert.False(b.RingMs >= tunnel && b.RingMs < tunnel + config.TunnelMs));
            Assert.InRange(bells[0].RingMs, 4000, 8000);
            Assert.Contains(bells, b => b.RingMs == tunnel + config.TunnelMs);
            for (var b = 1; b < bells.Count; b++)
            {
                Assert.True(bells[b].RingMs >= bells[b - 1].RingMs);
                Assert.NotEqual(bells[b - 1].Room, bells[b].Room);
                Assert.DoesNotContain(bells.Take(b), e => e.Room == bells[b].Room && Bells.ComplaintMs(config, e.RingMs, tunnel) >= bells[b].RingMs);
            }
        }
    }

    [Fact]
    public void A_large_item_handed_to_somebody_with_a_tray_goes_under_the_lid()
    {
        var config = new RulesConfig();
        var items = new[] { ItemSize.Large, ItemSize.Small, ItemSize.Small }.Select((size, i) => new ItemSetup(i.ToString(), size, ItemTrait.Normal, 0)).ToList();
        var setup = new RoundSetup(new[] { 0, 1, 2 }, items, 30000, 55000, 80000, false, true, 0, new double[3]);
        var service = new Service(setup, config, new Round(setup, config), new[] { new Bell(4000, 1, BellKind.Soup) });
        Assert.True(service.Open(0, 0, 0));
        Assert.True(service.Take(0, 0, 2000));
        Assert.True(service.TakeTray(1, 2000));
        Assert.True(service.Serve(1, 1, 4000));
        Assert.True(service.Pass(0, 1, true, 4500));
        Assert.Equal(Tray.Item, service.TrayOf(1));
        Assert.Equal(-1, service.Serving(1));
        Assert.False(service.ReturnTray(1, 4600));
        Assert.False(service.Uncover(1, 4600));
        Assert.True(service.Pass(1, 2, true, 4700));
        Assert.Equal(Tray.Empty, service.TrayOf(1));
    }

    // The reference rounds hardly ever do this.
    [Fact]
    public void Opening_a_bag_walking_and_lifting_a_lid_each_stop_a_service_and_a_noise_does_not()
    {
        var config = new RulesConfig();
        var items = Enumerable.Range(0, 3).Select(i => new ItemSetup(i.ToString(), ItemSize.Small, ItemTrait.Normal, 0)).ToList();
        var setup = new RoundSetup(new[] { 0, 1, 2 }, items, 30000, 55000, 80000, false, true, 0, new double[3]);
        foreach (var (stop, stops) in new (Func<Service, bool>, bool)[]
        {
            (s => s.Open(0, 0, 5000), true), (s => s.Walk(0, 5000), true), (s => s.Lift(0, 1, 5000), true), (s => s.Noise(0, 0, 5000), false)
        })
        {
            var service = new Service(setup, config, new Round(setup, config), new[] { new Bell(4000, 0, BellKind.Window) });
            Assert.True(service.TakeTray(1, 1000));
            Assert.True(service.Serve(0, 0, 4000));
            Assert.True(stop(service));
            service.Advance(8000);
            Assert.Equal(stops ? 0 : 1, service.Tips(0));
        }
    }
}
