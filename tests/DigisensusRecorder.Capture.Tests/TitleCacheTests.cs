namespace DigisensusRecorder.Capture.Tests;

public class TitleCacheTests
{
    private static readonly TimeSpan Patience = TimeSpan.FromMilliseconds(150);
    private static readonly TimeSpan Fresh = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan LongEnough = TimeSpan.FromSeconds(5);

    [Fact]
    public void AQuickAnswerIsGivenAtOnceAndKept()
    {
        var asked = 0;
        var cache = new TitleCache(binary =>
        {
            asked++;
            return [$"Meet - {binary}"];
        }, LongEnough, Fresh);

        Assert.Equal(["Meet - chrome"], cache.Of("chrome"));
        Assert.Equal(["Meet - chrome"], cache.Of("Chrome"));
        Assert.Equal(["Meet - firefox"], cache.Of("firefox"));
        Assert.Equal(2, asked);
    }

    [Fact]
    public void ASlowAnswerDoesNotHoldTheCallerAndIsThereLater()
    {
        using var release = new ManualResetEventSlim();
        using var answered = new ManualResetEventSlim();
        var asked = 0;
        var cache = new TitleCache(_ =>
        {
            Interlocked.Increment(ref asked);
            release.Wait(LongEnough);
            answered.Set();
            return ["Meet"];
        }, Patience, Fresh);
        var waited = System.Diagnostics.Stopwatch.StartNew();

        Assert.Empty(cache.Of("chrome"));
        Assert.Empty(cache.Of("chrome"));
        Assert.True(waited.Elapsed < LongEnough / 2);
        Assert.InRange(asked, 0, 1);

        release.Set();
        Assert.True(answered.Wait(LongEnough));
        Assert.True(SpinWait.SpinUntil(() => cache.Of("chrome").Count == 1, LongEnough));
        Assert.Equal(1, asked);
    }

    [Fact]
    public void AnOldAnswerIsAskedForAgain()
    {
        var asked = 0;
        var cache = new TitleCache(_ => [$"Title {++asked}"], LongEnough, TimeSpan.Zero);

        Assert.Equal(["Title 1"], cache.Of("chrome"));
        Assert.Equal(["Title 2"], cache.Of("chrome"));
    }

    [Fact]
    public void WhileANewAnswerIsLateTheLastOneStands()
    {
        using var release = new ManualResetEventSlim();
        var asked = 0;
        var cache = new TitleCache(_ =>
        {
            if (Interlocked.Increment(ref asked) > 1) release.Wait(LongEnough);
            return [$"Title {asked}"];
        }, Patience, TimeSpan.FromMilliseconds(400));

        Assert.True(SpinWait.SpinUntil(() => cache.Of("chrome").Count == 1, LongEnough));
        Assert.Equal(["Title 1"], cache.Of("chrome"));
        Thread.Sleep(500);
        Assert.Equal(["Title 1"], cache.Of("chrome"));
        release.Set();
    }

    [Fact]
    public void ALookupThatFailsGivesNoTitles()
    {
        var cache = new TitleCache(_ => throw new InvalidOperationException("no display"), LongEnough, Fresh);

        Assert.Empty(cache.Of("chrome"));
    }
}
