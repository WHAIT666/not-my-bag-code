using NotMyBag.Audio;
using NotMyBag.Client;
using NotMyBag.Match;
using NotMyBag.Voice;

namespace NotMyBag.Rules.Tests;

public class OptionsTests
{
    [Fact]
    public void Each_volume_moves_its_own_sounds_and_the_main_one_moves_all()
    {
        foreach (var group in Enum.GetValues<Group>())
        {
            Assert.Equal(1f, Volumes.Of(group, new SettingsFile()));
            Assert.Equal(0f, Volumes.Of(group, new SettingsFile { MainVolume = 0 }));
            var silent = new[] { Volumes.Of(group, new SettingsFile { TrainVolume = 0 }), Volumes.Of(group, new SettingsFile { EffectsVolume = 0 }), Volumes.Of(group, new SettingsFile { MusicVolume = 0 }), Volumes.Of(group, new SettingsFile { VoiceVolume = 0 }) };
            Assert.Single(silent, v => v == 0f);
        }
        Assert.Equal(0.25f, Volumes.Of(Group.Bell, new SettingsFile { EffectsVolume = 50 }));
        Volumes.People[2] = 0;
        Assert.Equal((0f, 1f), (Volumes.OfPerson(2), Volumes.OfPerson(3)));
        Volumes.Forget();
        Assert.Equal(1f, Volumes.OfPerson(2));
    }

    /// <summary>The game in the loudspeakers, a quiet player, and then the same player who shouts.</summary>
    [Fact]
    public void The_game_in_the_loudspeakers_is_not_a_shout()
    {
        const int rate = 48000;
        var random = new Random(3);
        float[] Noise(float volume) => Enumerable.Range(0, rate / 50).Select(_ => (float)(random.NextDouble() * 2 - 1) * volume).ToArray();
        float Score(float volume)
        {
            var detector = new ShoutDetector(rate);
            for (var i = 0; i < 25; i++) detector.Process(Noise(volume));
            return detector.Score;
        }
        // The microphone hears a quarter of what the game plays.
        var coupling = Echo.Coupling(Score(0.0005f), Score(0.2f * 0.25f), Score(0.2f));
        Assert.InRange(coupling!.Value, -12.5f, -11.5f);
        var bell = Score(0.5f);
        Assert.True(Echo.IsOurs(Score(0.5f * 0.25f), bell, coupling));
        Assert.False(Echo.IsOurs(Score(0.5f), bell, coupling));
        // The same loudness with nothing in the loudspeakers is a person.
        Assert.False(Echo.IsOurs(Score(0.125f), FrameLevels.Silence, coupling));
        Assert.Null(Echo.Coupling(Score(0.01f), Score(0.011f), Score(0.2f)));
        Assert.False(Echo.IsOurs(Score(0.01f), bell, null));

        var lately = new LoudestLately();
        Assert.Equal(-10f, lately.Add(-10f));
        for (var i = 0; i < 24; i++) Assert.Equal(-10f, lately.Add(-50f));
        Assert.Equal(-50f, lately.Add(-50f));
    }

    [Fact]
    public void An_exchange_of_keys_leaves_no_key_with_two_actions()
    {
        var changed = new Dictionary<string, string>();
        DefaultKeys.Give(Act.Use, "<Keyboard>/f", changed);
        Assert.Equal(("<Keyboard>/f", "<Keyboard>/e"), (DefaultKeys.KeyOf(Act.Use, changed), DefaultKeys.KeyOf(Act.Give, changed)));
        // Every key of the first list is there only once, so that an exchange never leaves two actions on one key.
        Assert.Equal(DefaultKeys.All.Values.Count(k => k.Keys != ""), DefaultKeys.All.Values.Where(k => k.Keys != "").Select(k => k.Keys).Distinct().Count());
    }
}

public class NoticesTests
{
    [Fact]
    public void Every_part_of_the_notices_has_a_name_and_a_text()
    {
        var parts = NotMyBag.Text.Notices.Read(File.ReadAllText(RepoFiles.Path("THIRD-PARTY-NOTICES.txt")));
        Assert.True(parts.Count >= 10);
        Assert.Contains(parts, p => p.Name.StartsWith("FishNet"));
        Assert.Contains(parts, p => p.Name.Contains("Jost") && p.Text.Contains("SIL OPEN FONT LICENSE"));
        Assert.All(parts, p => Assert.NotEmpty(NotMyBag.Text.Notices.Paragraphs(p.Text)));
        // Nothing is lost on the way to the screen.
        Assert.All(parts, p => Assert.Equal(Words(p.Text), Words(string.Join(" ", NotMyBag.Text.Notices.Paragraphs(p.Text)))));

        static IEnumerable<string> Words(string text) => text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Where(w => w.Trim('-', '=').Length > 0);
    }
}
