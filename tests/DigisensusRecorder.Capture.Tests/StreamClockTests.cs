using DigisensusRecorder.Capture;

namespace DigisensusRecorder.Capture.Tests;

public class StreamClockTests
{
    private const int Rate = 48_000;

    private static TimeSpan At(double milliseconds) => TimeSpan.FromMilliseconds(milliseconds);

    [Fact]
    public void ABurstOfChunksArrivingTogetherIsLaidEndToEnd()
    {
        var clock = new StreamClock(Rate);
        var first = clock.Stamp(960, At(1000));
        var second = clock.Stamp(960, At(1000));
        var third = clock.Stamp(960, At(1000));

        Assert.Equal(At(980), first);
        Assert.Equal(At(1000), second);
        Assert.Equal(At(1020), third);
    }

    [Fact]
    public void BurstsOfABigDevicePeriodStayContinuous()
    {
        var clock = new StreamClock(Rate);
        var expected = At(1000 - 40 - 20);
        for (var burst = 0; burst < 20; burst++)
        {
            var arrival = At(1000 + burst * 160 + (burst % 3 - 1) * 40);
            for (var chunk = 0; chunk < 8; chunk++)
            {
                Assert.Equal(expected, clock.Stamp(960, arrival));
                expected += At(20);
            }
        }
    }

    [Fact]
    public void ARealPauseMovesTheClockForward()
    {
        var clock = new StreamClock(Rate);
        clock.Stamp(960, At(1000));
        var afterPause = clock.Stamp(960, At(5000));

        Assert.Equal(At(4980), afterPause);
    }
}
