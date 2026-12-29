using System.Text.Json;
using System.Text.RegularExpressions;
using NotMyBag.Client;
using NotMyBag.Match;
using NotMyBag.Text;
using Hit = System.Text.RegularExpressions.Match;

namespace NotMyBag.Rules.Tests;

/// <summary>Holds content/texts and the code of the game to each other.</summary>
public class TextTests
{
    private const string Note = "nota";

    private static readonly Dictionary<string, Dictionary<string, string>> Phrases = ReadAll();
    private static readonly string[] Files = Directory.GetFiles(RepoFiles.Path("content/texts"), "*.json");

    private static Dictionary<string, Dictionary<string, string>> ReadAll()
    {
        var all = new Dictionary<string, Dictionary<string, string>>();
        foreach (var file in Directory.GetFiles(RepoFiles.Path("content/texts"), "*.json"))
        {
            using var json = JsonDocument.Parse(File.ReadAllText(file));
            foreach (var key in json.RootElement.EnumerateObject()) all.Add(key.Name, key.Value.EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetString()!));
        }
        return all;
    }

    [Fact]
    public void Every_key_has_every_language_with_the_same_values()
    {
        Assert.True(Phrases.Count > 100);
        Assert.Empty(Problems(Phrases));
    }

    [Fact]
    public void Every_key_starts_with_the_name_of_its_file()
    {
        foreach (var file in Files)
        {
            using var json = JsonDocument.Parse(File.ReadAllText(file));
            Assert.All(json.RootElement.EnumerateObject(), key => Assert.Matches($"^{Path.GetFileNameWithoutExtension(file)}\\.[a-z0-9_]+$", key.Name));
        }
    }

    [Fact]
    public void The_code_only_uses_keys_that_exist_and_gives_their_values()
    {
        var problems = new List<string>();
        var calls = 0;
        // TextsCheck goes through every key, whatever it is.
        foreach (var file in Directory.GetFiles(RepoFiles.Path("unity/Assets/Game"), "*.cs", SearchOption.AllDirectories).Where(f => Path.GetFileName(f) != "TextsCheck.cs"))
            calls += Check(Path.GetFileName(file), File.ReadAllText(file), problems);
        Assert.Empty(problems);
        Assert.True(calls > 80, $"only {calls} calls found");
    }

    [Fact]
    public void Items_and_rooms_have_a_name()
    {
        foreach (var key in ItemKinds.All.Select(i => i.Key).Concat(ItemKinds.All.Select(i => i.Title)).Concat(TrainPlan.Rooms.SelectMany(r => new[] { r.Name, r.At }))) Assert.Contains(key, Phrases);
    }

    [Theory]
    [InlineData("""{ "a.b": { "en": "x", "pt-PT": "x" } }""", "a.b: no pt-BR")]
    [InlineData("""{ "a.b": { "en": "x", "pt-PT": " ", "pt-BR": "x" } }""", "a.b: no pt-PT")]
    [InlineData("""{ "a.b": { "en": "{n} x", "pt-PT": "{n} x", "pt-BR": "x" } }""", "a.b: pt-BR has other values")]
    [InlineData("""{ "a.b": { "en": "{n} x", "pt-PT": "{n x", "pt-BR": "{n} x" } }""", "a.b: pt-PT has a loose brace")]
    [InlineData("""{ "a.b": { "en": "{n|x}", "pt-PT": "{n}", "pt-BR": "{n}" } }""", "a.b: en has a loose brace")]
    [InlineData("""{ "a.b": { "en": "x", "pt-PT": "x", "pt-BR": "x", "fr": "x" } }""", "a.b: fr is not a language of the game")]
    public void A_mistake_in_a_file_is_found(string json, string problem) =>
        Assert.Contains(problem, Problems(JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, string>>>(json)!));

    [Theory]
    [InlineData("""Say.Of("viagem.tunel")""", "x.cs: there is no \"viagem.tunel\"")]
    [InlineData("""Say.Of(a ? "viagem.tunnel" : "viagm.sealed", ("bag", b))""", "x.cs: there is no \"viagm.sealed\"")]
    [InlineData("""Key = "geral.item_cow";""", "x.cs: there is no \"geral.item_cow\"")]
    [InlineData("""Say.Of("viagem.give", ("item", Name(a, "b)")))""", "x.cs: viagem.give needs {person}")]
    [InlineData("""Say.Of("viagem.tunnel", ("item", x))""", "x.cs: nothing uses {item}")]
    [InlineData("""Say.Of("viagem." + x)""", "x.cs: write the key in full: \"viagem.\" + x")]
    [InlineData("""Say.Of(key)""", "x.cs: write the key in full: key")]
    public void A_mistake_in_the_code_is_found(string code, string problem)
    {
        var problems = new List<string>();
        Check("x.cs", code, problems);
        Assert.Contains(problem, problems);
    }

    [Fact]
    public void The_reader_of_the_game_reads_the_same()
    {
        Load();
        // Another test here adds phrases of its own, which start with "test.".
        Assert.Equal(Phrases.Keys.Order(), Say.Keys.Where(k => !k.StartsWith("test.")).Order());
        foreach (var (key, languages) in Phrases)
            foreach (var language in Say.Languages) Assert.Equal(languages[language], In(language, () => Say.Of(key)));
    }

    [Fact]
    public void Names_plurals_and_capitals()
    {
        Say.Load("""{ "test.a": { "en": "{^who}: {coins} {coins|coin|coins} for {who}", "pt-PT": "{coins} {coins|moeda|moedas}: {^who}", "pt-BR": "x" }, "test.b": { "en": "only here" } }""");
        string Of(string who, int coins) => Say.Of("test.a", ("who", who), ("coins", coins));
        Assert.Equal("Rui: 1 coin for rui", In("en", () => Of("rui", 1)));
        Assert.Equal("0 moedas: Élia", In("pt-PT", () => Of("élia", 0)));
        Assert.Equal("-1 moeda: 小明", In("pt-PT", () => Of("小明", -1)));
        // Names come from other people. They must not be read as part of the phrase.
        Assert.Equal("{coins}: 2 coins for {coins}", In("en", () => Of("{coins}", 2)));
        Assert.Equal(": 2 coins for ", In("en", () => Of("", 2)));
        // While the screen is drawn, nothing here may fail.
        Assert.Equal("only here", In("pt-PT", () => Say.Of("test.b")));
        Assert.Equal("test.none", Say.Of("test.none", ("a", 1)));
        Assert.Equal("{^who}: 3 coins for {who}", In("en", () => Say.Of("test.a", ("coins", 3))));
    }

    [Fact]
    public void A_change_of_language_is_announced_once()
    {
        Load();
        var changes = 0;
        void Count() => changes++;
        Say.Changed += Count;
        Say.Language = "pt-BR";
        Say.Language = "pt-BR";
        Say.Language = "klingon";
        Assert.Equal("pt-BR", Say.Language);
        Say.Language = "en";
        Say.Changed -= Count;
        Assert.Equal(2, changes);
    }

    [Theory]
    [InlineData(null, null, "pt-PT", "pt-PT")]
    [InlineData(null, null, "pt-BR", "pt-BR")]
    [InlineData(null, null, "pt-AO", "pt-PT")]
    [InlineData(null, null, "de-DE", "en")]
    [InlineData(null, null, "", "en")]
    [InlineData(null, "portuguese", "en-US", "pt-PT")]
    [InlineData(null, "brazilian", "pt-PT", "pt-BR")]
    [InlineData(null, "english", "pt-PT", "en")]
    [InlineData(null, "schinese", "pt-PT", "en")]
    [InlineData("pt-PT", "english", "en-US", "pt-PT")]
    [InlineData("klingon", "brazilian", "en-US", "pt-BR")]
    [InlineData("", "", "pt-PT", "pt-PT")]
    public void The_first_language(string? chosen, string? steam, string system, string expected) => Assert.Equal(expected, Say.First(chosen, steam, system));

    [Theory]
    [InlineData("""{"a":[1,-2.5e1,true,null,"\u00e9\n\"\\"],"b":{}}""")]
    [InlineData(""" [ ] """)]
    [InlineData("\"\"")]
    public void Json_like_the_one_of_dotnet(string text) => Assert.Equal(JsonSerializer.Serialize(JsonDocument.Parse(text)), JsonSerializer.Serialize(Json.Read(text)).Replace("-25", "-2.5e1"));

    [Fact]
    public void Broken_json_is_always_a_format_exception()
    {
        const string good = """{"a":[1,true,"\u00e9"],"b":{"c":"d"}}""";
        for (var length = 0; length < good.Length; length++) Assert.Throws<FormatException>(() => Json.Read(good[..length]));
        foreach (var bad in new[] { "{,}", "[1,]", "{\"a\":1,\"a\":2}", "{} {}", "NaN", "\0", "{}\0", "\"\\x\"", "\"\\u12", new string('[', 100_000) }) Assert.Throws<FormatException>(() => Json.Read(bad));
    }

    private static void Load()
    {
        foreach (var file in Files) Say.Load(File.ReadAllText(file));
    }

    private static string In(string language, Func<string> phrase)
    {
        Say.Language = language;
        var said = phrase();
        Say.Language = Say.English;
        return said;
    }

    private static readonly Regex Value = new(@"\{\^?([a-z]+)(\|[^{}|]*\|[^{}|]*)?\}");

    private static IEnumerable<string> ValuesOf(string phrase) => Value.Matches(phrase).Select(m => m.Groups[1].Value).Distinct().Order();

    private static List<string> Problems(Dictionary<string, Dictionary<string, string>> phrases)
    {
        var problems = new List<string>();
        foreach (var (key, languages) in phrases)
        {
            foreach (var language in Say.Languages)
            {
                if (!languages.TryGetValue(language, out var phrase) || string.IsNullOrWhiteSpace(phrase))
                {
                    problems.Add($"{key}: no {language}");
                    continue;
                }
                if (Value.Replace(phrase, "").IndexOfAny(['{', '}']) >= 0) problems.Add($"{key}: {language} has a loose brace");
                if (languages.TryGetValue(Say.English, out var english) && !ValuesOf(phrase).SequenceEqual(ValuesOf(english))) problems.Add($"{key}: {language} has other values");
            }
            foreach (var other in languages.Keys.Except(Say.Languages).Where(l => l != Note)) problems.Add($"{key}: {other} is not a language of the game");
        }
        return problems;
    }

    /// <summary>Looks at every call to Say.Of, and at every other string that looks like a key.</summary>
    /// <returns>How many calls it found.</returns>
    private static int Check(string file, string code, List<string> problems)
    {
        var screens = string.Join("|", Files.Select(Path.GetFileNameWithoutExtension));
        foreach (Hit key in Regex.Matches(code, $"\"((?:{screens})\\.[a-z0-9_]+)\""))
            // The start of a family of keys, such as those of the items, which have a test of their own.
            if (!Phrases.ContainsKey(key.Groups[1].Value) && !key.Groups[1].Value.EndsWith('_')) problems.Add($"{file}: there is no \"{key.Groups[1].Value}\"");

        var calls = 0;
        foreach (Hit call in Regex.Matches(code, @"\bSay\.Of\("))
        {
            calls++;
            var arguments = Arguments(code, call.Index + call.Length);
            var keys = Regex.Matches(arguments[0], "\"([^\"]*)\"").Select(m => m.Groups[1].Value).ToList();
            // Items and rooms hold their key, and have a test of their own.
            if (keys.Count == 0 && (arguments[0].EndsWith(".Key") || arguments[0].EndsWith(".Title") || arguments[0].EndsWith("].Name") || arguments[0].EndsWith("].At"))) continue;
            if (keys.Count == 0 || keys.Any(k => k.EndsWith('.') || k.EndsWith('_')))
            {
                problems.Add($"{file}: write the key in full: {arguments[0]}");
                continue;
            }
            var given = arguments.Skip(1).Select(a => Regex.Match(a, "^\\(\"([a-z]+)\",").Groups[1].Value).ToList();
            var needed = keys.Where(Phrases.ContainsKey).ToDictionary(k => k, k => ValuesOf(Phrases[k][Say.English]).ToList());
            foreach (var key in keys.Where(k => !Phrases.ContainsKey(k))) problems.Add($"{file}: there is no \"{key}\"");
            foreach (var (key, values) in needed) foreach (var value in values.Except(given)) problems.Add($"{file}: {key} needs {{{value}}}");
            foreach (var value in given.Except(needed.Values.SelectMany(v => v))) problems.Add($"{file}: nothing uses {{{value}}}");
        }
        return calls;
    }

    private static List<string> Arguments(string code, int at)
    {
        var arguments = new List<string>();
        var (from, depth, quoted) = (at, 0, false);
        for (; ; at++)
        {
            if (code[at] == '"' && code[at - 1] != '\\') quoted = !quoted;
            if (quoted) continue;
            if (depth == 0 && (code[at] is ',' or ')'))
            {
                arguments.Add(code[from..at].Trim());
                if (code[at] == ')') return arguments;
                from = at + 1;
            }
            else if (code[at] is '(' or '[') depth++;
            else if (code[at] is ')' or ']') depth--;
        }
    }
}
