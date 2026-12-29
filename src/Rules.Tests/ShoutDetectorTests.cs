using NotMyBag.Voice;

namespace NotMyBag.Rules.Tests;

public class ShoutDetectorTests
{
    private const int Rate = 48000;

    [Theory]
    [InlineData(48000)]
    [InlineData(44100)]
    [InlineData(16000)]
    public void Same_voice_gives_the_same_score_at_any_sample_rate(int rate)
    {
        Assert.InRange(Highest(rate, Voice(rate, 1f, -20)) - Highest(Rate, Voice(Rate, 1f, -20)), -1f, 1f);
    }

    [Fact]
    public void Only_the_louder_voice_fires_and_only_once()
    {
        var speech = Voice(Rate, 1.5f, -32);
        var shout = Voice(Rate, 1.5f, -18);
        var threshold = Threshold(speech, shout);
        Assert.Equal(0, CountFired(threshold, speech));
        Assert.Equal(1, CountFired(threshold, shout));
        Assert.Equal(2, CountFired(threshold, shout, Silence(1f), shout));
    }

    [Fact]
    public void A_shout_is_noticed_within_250_ms()
    {
        var detector = new ShoutDetector(Rate) { Threshold = Threshold(Voice(Rate, 1f, -32), Voice(Rate, 1f, -18)) };
        var frames = 0;
        foreach (var frame in Frames(Rate, Voice(Rate, 1f, -18)))
        {
            detector.Process(frame);
            frames++;
            if (detector.Fired) break;
        }
        Assert.True(detector.Fired);
        Assert.InRange(frames * ShoutDetector.FrameSeconds, 0f, 0.25f);
    }

    [Fact]
    public void A_bump_on_the_table_does_not_fire()
    {
        var threshold = Threshold(Voice(Rate, 1f, -32), Voice(Rate, 1f, -18));
        Assert.Equal(0, CountFired(threshold, Tone(Rate, 0.3f, 50, -6)));
    }

    [Fact]
    public void Bands_follow_the_frequency_of_the_sound()
    {
        Assert.Equal("Low", Loudest(150));
        Assert.Equal("Mid", Loudest(900));
        Assert.Equal("High", Loudest(2600));
        Assert.Equal("Air", Loudest(9000));
    }

    [Fact]
    public void Calibration_sits_in_the_middle_and_rejects_a_small_gap()
    {
        Assert.True(Calibration.TryFindThreshold(new[] { -30f, -34f, -32f }, new[] { -20f, -18f, -10f }, out var threshold, out var gap));
        Assert.Equal(-25f, threshold, 3);
        Assert.Equal(14f, gap, 3);
        Assert.False(Calibration.TryFindThreshold(new[] { -20f }, new[] { -17f }, out _, out _));
        Assert.False(Calibration.TryFindThreshold(new[] { -17f }, new[] { -20f }, out _, out _));
    }

    private static string Loudest(double hz)
    {
        var detector = new ShoutDetector(Rate);
        FrameLevels last = default;
        foreach (var frame in Frames(Rate, Tone(Rate, 0.3f, hz, -12))) last = detector.Process(frame);
        return new[] { ("Low", last.Low), ("Mid", last.Mid), ("High", last.High), ("Air", last.Air) }.MaxBy(b => b.Item2).Item1;
    }

    private static float Threshold(float[] speech, float[] shout)
    {
        Assert.True(Calibration.TryFindThreshold(new[] { Highest(Rate, speech) }, new[] { Highest(Rate, shout) }, out var threshold, out _));
        return threshold;
    }

    private static int CountFired(float threshold, params float[][] sounds)
    {
        var detector = new ShoutDetector(Rate) { Threshold = threshold };
        var fired = 0;
        foreach (var frame in Frames(Rate, sounds.SelectMany(s => s).ToArray()))
        {
            detector.Process(frame);
            if (detector.Fired) fired++;
        }
        return fired;
    }

    private static float Highest(int rate, float[] sound)
    {
        var detector = new ShoutDetector(rate);
        var highest = FrameLevels.Silence;
        foreach (var frame in Frames(rate, sound))
        {
            detector.Process(frame);
            highest = Math.Max(highest, detector.Score);
        }
        return highest;
    }

    private static IEnumerable<float[]> Frames(int rate, float[] sound) =>
        sound.Chunk((int)(rate * ShoutDetector.FrameSeconds)).Where(f => f.Length == (int)(rate * ShoutDetector.FrameSeconds));

    /// <summary>A 160 Hz voice with harmonics and four syllables a second.</summary>
    private static float[] Voice(int rate, float seconds, double db) => Make(rate, seconds, db, t =>
    {
        double sum = 0;
        for (var h = 1; h <= 25; h++) sum += Math.Sin(2 * Math.PI * 160 * h * t) / h;
        return sum * 0.5 * (0.6 + 0.4 * Math.Sin(2 * Math.PI * 4 * t));
    });

    private static float[] Tone(int rate, float seconds, double hz, double db) => Make(rate, seconds, db, t => Math.Sin(2 * Math.PI * hz * t));
    private static float[] Silence(float seconds) => new float[(int)(Rate * seconds)];

    private static float[] Make(int rate, float seconds, double db, Func<double, double> wave) =>
        Enumerable.Range(0, (int)(rate * seconds)).Select(i => (float)(Math.Pow(10, db / 20) * wave((double)i / rate))).ToArray();
}
