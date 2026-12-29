using System.Text.Json;
using NotMyBag.Rules;

namespace NotMyBag.Rules.Tests;

public class RulesConfigTests
{
    [Fact]
    public void Content_file_sets_every_number_and_matches_the_defaults()
    {
        using var file = JsonDocument.Parse(File.ReadAllText(RepoFiles.Path("content/rules.json")));
        var inFile = file.RootElement.EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetInt32());
        var defaults = typeof(RulesConfig).GetProperties()
            .ToDictionary(p => JsonNamingPolicy.CamelCase.ConvertName(p.Name), p => (int)p.GetValue(new RulesConfig())!);
        Assert.Equal(defaults.OrderBy(x => x.Key), inFile.OrderBy(x => x.Key));
    }
}
