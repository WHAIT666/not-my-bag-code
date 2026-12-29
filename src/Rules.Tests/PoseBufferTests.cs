using NotMyBag.Client;

namespace NotMyBag.Rules.Tests;

public class PoseBufferTests
{
    private const float RunSpeed = 5.5f;

    /// <summary>Ten minutes of a player running up and down, seen at 60 pictures a second over a bad connection.</summary>
    /// <returns>Furthest step beyond running speed, and furthest from where the player was that long ago, in metres.</returns>
    private static (float Step, float Error) Watch(double lost, int jitterMs, int seed)
    {
        var random = new Random(seed);
        var buffer = new PoseBuffer();
        var arriving = new PriorityQueue<PoseAt, double>();
        var (sent, step, error) = (0, 0f, 0f);
        float? before = null;
        for (var frame = 0; frame < 600 * 60; frame++)
        {
            var now = frame / 60.0;
            for (; sent / 30.0 <= now; sent++)
            {
                var pose = new PoseAt { Ms = 7_000_000 + (uint)(sent * 1000L / 30), X = Runner(sent / 30.0) };
                if (random.NextDouble() >= lost) arriving.Enqueue(pose, sent / 30.0 + 0.075 + random.Next(jitterMs + 1) / 1000.0);
            }
            while (arriving.TryPeek(out var pose, out var due) && due <= now)
            {
                arriving.Dequeue();
                buffer.Add(pose, now);
            }
            if (!buffer.TryShow(now, 1 / 60f, out var shown)) continue;
            if (before != null && now > 2)
            {
                step = Math.Max(step, Math.Abs(shown.X - before.Value) - RunSpeed / 60f);
                error = Math.Max(error, Math.Abs(shown.X - Runner(now - 0.075 - jitterMs / 2000.0 - PoseBuffer.DelaySeconds)));
            }
            before = shown.X;
        }
        return (step, error);
    }

    private static float Runner(double seconds)
    {
        var at = seconds % 4;
        return RunSpeed * (float)(at < 2 ? at : 4 - at);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(0.03, 10)]
    [InlineData(0.06, 10)]      // two players, each with a bad connection to the host
    [InlineData(0.15, 40)]      // much worse than the plan asks for
    public void Others_move_without_jumps(double lost, int jitterMs)
    {
        for (var seed = 1; seed <= 5; seed++)
        {
            var (step, error) = Watch(lost, jitterMs, seed);
            Assert.True(step < 0.05f, $"a step was {step:F2} m too long");
            Assert.True(error < 1.2f, $"shown {error:F2} m from the right place");
        }
    }

    [Fact]
    public void Turns_the_short_way_round()
    {
        var buffer = new PoseBuffer();
        for (uint i = 0; i < 10; i++) buffer.Add(new PoseAt { Ms = 1000 + i * 100, Yaw = i % 2 == 0 ? 350 : 10 }, i * 0.1);
        for (var now = 0.5; now < 0.9; now += 0.01)
        {
            Assert.True(buffer.TryShow(now, 0.01f, out var shown));
            Assert.InRange((shown.Yaw + 180) % 360 - 180, -10.01f, 10.01f);
        }
    }

    [Fact]
    public void A_player_who_is_put_elsewhere_does_not_glide_there()
    {
        var buffer = new PoseBuffer();
        for (uint i = 0; i < 40; i++) buffer.Add(new PoseAt { Ms = i * 33, X = i < 20 ? 0 : 10 }, i * 0.033);
        Assert.True(buffer.TryShow(0.5, 0.016f, out var early));
        Assert.True(buffer.TryShow(1.3, 0.016f, out var late));
        Assert.Equal(0, early.X);
        Assert.Equal(10, late.X, 0.01f);
    }
}
