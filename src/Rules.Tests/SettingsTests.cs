using System.Globalization;
using System.Reflection;
using System.Text.Json;
using NotMyBag.Client;
using NotMyBag.Text;

namespace NotMyBag.Rules.Tests;

public class SettingsTests
{
    private static SettingsFile Read(string text) => SettingsFile.Read(text, out _);

    /// <summary>Every setting away from its first value.</summary>
    private static SettingsFile Changed()
    {
        var s = new SettingsFile
        {
            Language = "pt-BR", Quality = PictureQuality.Low, FullScreen = false, ScreenWidth = 1280, ScreenHeight = 720, FieldOfView = 85,
            MainVolume = 90, TrainVolume = 80, EffectsVolume = 70, MusicVolume = 0, VoiceVolume = 60,
            Microphone = "Microfone (C922 \"Pro\" \\ Ação)", UsesMicrophone = false, Talk = Talk.Toggle, Sensitivity = 0.35f, InvertY = true, RunToggles = true, CrouchToggles = true,
            TextSize = TextSize.Huge, Captions = false, Hints = false, FewerFlashes = true, ScreenShake = 25
        };
        s.ShoutThresholds["Microfone (C922 \"Pro\" \\ Ação)"] = -23.456f;
        s.ShoutThresholds["Blue\n麦克风"] = -31.5f;
        s.Echoes["Blue\n麦克风"] = 12.5f;
        s.Keys["Use"] = "<Keyboard>/f";
        return s;
    }

    [Fact]
    public void Everything_comes_back_and_nothing_is_forgotten()
    {
        var (first, changed) = (new SettingsFile(), Changed());
        var back = SettingsFile.Read(changed.Write(), out var problem);
        Assert.Null(problem);
        foreach (var setting in typeof(SettingsFile).GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            // A new setting must be changed above, or this test would not see that Each forgets it.
            Assert.NotEqual(setting.GetValue(first), setting.GetValue(changed));
            Assert.Equal(setting.GetValue(changed), setting.GetValue(back));
        }
    }

    [Fact]
    public void The_file_is_json_whatever_the_language_of_windows()
    {
        var before = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("pt-PT");
        try
        {
            using var json = JsonDocument.Parse(Changed().Write());
            Assert.Equal(0.35f, json.RootElement.GetProperty("sensitivity").GetSingle());
            Assert.Equal(0.35f, Read(Changed().Write()).Sensitivity);
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }

    [Fact]
    public void A_file_cut_anywhere_or_with_any_letter_changed_still_starts_the_game()
    {
        var good = Changed().Write().TrimEnd();
        for (var at = 0; at < good.Length; at++)
        {
            var cut = SettingsFile.Read(good[..at], out var problem);
            Assert.NotNull(problem);
            Assert.Equal(new SettingsFile().Write(), cut.Write());
            foreach (var other in "\0\"{}[],:x9-") AssertSane(Read(good[..at] + other + good[(at + 1)..]));
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("[1, 2]")]
    [InlineData("\0\0\0\0\0\0")]
    [InlineData("fieldOfView=80")]
    public void A_broken_file_gives_the_settings_of_a_new_game(string text)
    {
        var settings = SettingsFile.Read(text, out var problem);
        Assert.NotNull(problem);
        Assert.Equal(new SettingsFile().Write(), settings.Write());
    }

    [Fact]
    public void An_old_or_a_newer_file_gives_what_it_has()
    {
        var settings = SettingsFile.Read("""{ "fieldOfView": 80, "fromTheFuture": { "a": [1] }, "shoutThresholds": { "Blue": -30 } }""", out var problem);
        Assert.Null(problem);
        Assert.Equal(80, settings.FieldOfView);
        Assert.Equal(-30f, settings.ShoutThresholds["Blue"]);
        Assert.Equal(100, settings.MainVolume);
        Assert.True(settings.Captions);
    }

    [Fact]
    public void One_wrong_value_does_not_lose_the_others()
    {
        var settings = Read("""
            { "fieldOfView": 400, "screenShake": -5, "mainVolume": 1e999, "captions": "yes", "talk": "Shout", "textSize": "7", "quality": 1, "sensitivity": "fast", "language": 3,
              "shoutThresholds": { "A": "loud", "B": -28.5, "C": 900, "D": null }, "keys": { "Use": 5, "Run": "<Keyboard>/r" }, "invertY": true }
            """);
        Assert.Equal((90, 0, 100, true), (settings.FieldOfView, settings.ScreenShake, settings.MainVolume, settings.Captions));
        Assert.Equal((Talk.Hold, TextSize.Normal, PictureQuality.High), (settings.Talk, settings.TextSize, settings.Quality));
        Assert.Equal((1f, "", true), (settings.Sensitivity, settings.Language, settings.InvertY));
        Assert.Equal("B", Assert.Single(settings.ShoutThresholds).Key);
        Assert.Equal("Run", Assert.Single(settings.Keys).Key);
    }

    [Fact]
    public void Writing_brings_values_back_inside_their_limits()
    {
        var settings = new SettingsFile { FieldOfView = 5, Sensitivity = float.NaN, ScreenShake = 1000 };
        settings.ShoutThresholds["A"] = float.NaN;
        var back = SettingsFile.Read(settings.Write(), out var problem);
        Assert.Null(problem);
        Assert.Equal((60, 0.1f, 100), (settings.FieldOfView, settings.Sensitivity, settings.ScreenShake));
        Assert.Equal((60, 0.1f, 100), (back.FieldOfView, back.Sensitivity, back.ScreenShake));
        Assert.Empty(back.ShoutThresholds);
    }

    private static void OnDisk(Action<string> test)
    {
        // As people name their folders.
        var folder = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "Opções 🚂 " + Guid.NewGuid())).FullName;
        try { test(Path.Combine(folder, "settings.json")); }
        finally
        {
            foreach (var file in Directory.GetFiles(folder)) File.SetAttributes(file, FileAttributes.Normal);
            Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void What_is_saved_is_found() => OnDisk(path =>
    {
        var disk = new SettingsDisk(path);
        Assert.Equal(new SettingsFile().Write(), disk.Load().Write());
        for (var i = 0; i < 2; i++) Assert.True(disk.Save(Changed()));
        var again = new SettingsDisk(path);
        Assert.Equal(Changed().Write(), again.Load().Write());
        Assert.Equal((SettingsTrouble.None, SettingsTrouble.None), (disk.Trouble, again.Trouble));
        Assert.Single(Directory.GetFiles(Path.GetDirectoryName(path)!));
    });

    [Theory]
    [InlineData("")]
    [InlineData("{ \"mainVolume\": 37, \"fieldOf")]
    public void A_file_that_makes_no_sense_is_kept_and_told(string text) => OnDisk(path =>
    {
        File.WriteAllText(path, text);
        var disk = new SettingsDisk(path);
        Assert.Equal(100, disk.Load().MainVolume);
        Assert.Equal(SettingsTrouble.Lost, disk.Trouble);
        Assert.True(disk.Save(new SettingsFile()));
        Assert.Equal(text, File.ReadAllText(path + ".broken"));
    });

    [Fact]
    public void A_whole_file_that_was_busy_is_not_written_over() => OnDisk(path =>
    {
        File.WriteAllText(path, Changed().Write());
        var disk = new SettingsDisk(path);
        using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.None)) disk.Load();
        Assert.Equal(SettingsTrouble.Lost, disk.Trouble);
        for (var i = 0; i < 2; i++) Assert.True(disk.Save(new SettingsFile()));
        Assert.Equal(Changed().Write(), File.ReadAllText(path + ".broken"));
    });

    [Fact]
    public void What_cannot_be_saved_is_told() => OnDisk(path =>
    {
        File.WriteAllText(path, Changed().Write());
        File.SetAttributes(path, FileAttributes.ReadOnly);
        var disk = new SettingsDisk(path);
        Assert.Equal(Changed().Write(), disk.Load().Write());
        Assert.Equal(SettingsTrouble.None, disk.Trouble);
        Assert.False(disk.Save(new SettingsFile()));
        Assert.Equal(SettingsTrouble.NotSaved, disk.Trouble);
        Assert.Equal(Changed().Write(), File.ReadAllText(path));
    });

    private static void AssertSane(SettingsFile s)
    {
        Assert.InRange(s.FieldOfView, 60, 90);
        Assert.InRange(s.ScreenShake, 0, 100);
        Assert.InRange(s.Sensitivity, 0.1f, 5f);
        Assert.True(Enum.IsDefined(s.Talk) && Enum.IsDefined(s.Quality) && Enum.IsDefined(s.TextSize));
        Assert.Null(Record.Exception(s.Write));
    }
}
