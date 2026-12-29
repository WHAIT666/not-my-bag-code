using NotMyBag.Client;

namespace Rules.Tests;

public class WeatherTests
{
    [Fact]
    public void NeverTheSameTwiceInARowAndAllFiveInEveryMatch()
    {
        var firsts = new int[5];
        for (var night = 0; night < 20000; night++)
        {
            var match = Enumerable.Range(1, 15).Select(station => WeatherDraw.For(night, station)).ToList();
            for (var i = 1; i < match.Count; i++) Assert.NotEqual(match[i - 1], match[i]);
            Assert.Equal(5, match.Take(5).Distinct().Count());
            Assert.Equal(match[3], WeatherDraw.For(night, 4));
            firsts[(int)match[0]]++;
        }
        Assert.All(firsts, count => Assert.InRange(count, 3600, 4400));
        Assert.Equal(Weather.Clear, WeatherDraw.For(123, 0));
    }

    // Two opposite changes of a tenth or more are a flash. docs/DESENHO.md allows three in a second.
    [Theory]
    [InlineData(false, 0.95f, 1.01f)]
    [InlineData(true, 0.30f, 0.34f)]
    public void NoMoreThanThreeFlashesInASecond(bool fewer, float least, float most)
    {
        for (var night = 0; night < 40; night++)
        {
            var flashes = new List<float>();
            float turn = 0f, brightest = 0f;
            var rising = true;
            for (var i = 0; i < 240 * 120; i++)
            {
                var now = WeatherDraw.Flash(night, i / 240f, fewer);
                brightest = Math.Max(brightest, now);
                Assert.InRange(now, 0f, 1f);
                if (rising ? now > turn : now < turn) turn = now;
                else if (Math.Abs(now - turn) >= 0.1f)
                {
                    if (rising) flashes.Add(i / 240f);
                    (rising, turn) = (!rising, now);
                }
            }
            Assert.InRange(brightest, least, most);
            Assert.InRange(flashes.Count, 10, fewer ? 14 : 28);
            // Far fewer than allowed: two pulses, and then at least three seconds of dark.
            Assert.All(flashes, at => Assert.InRange(flashes.Count(other => other >= at && other < at + 1f), 1, fewer ? 1 : 2));
        }
    }
}
