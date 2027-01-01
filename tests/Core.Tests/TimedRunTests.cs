using System.Threading;
using Xunit;

namespace Core.Tests;

// #227: 時間切れの検出（TimedRun）。時間切れの処理は、テストの最後に解放して残留させない。
public class TimedRunTests
{
    [Fact]
    public void Run_ReturnsResult_WhenFinishedInTime()
    {
        Assert.Equal(42, TimedRun.Run(() => 42, 5_000, "test"));
    }

    [Fact]
    public void Run_RethrowsTheOriginalException()
    {
        Assert.Throws<InvalidOperationException>(() =>
            TimedRun.Run<int>(() => throw new InvalidOperationException("boom"), 5_000, "test"));
    }

    [Fact]
    public void Run_Timeout_FailsWithTheHint()
    {
        using var release = new ManualResetEventSlim(false);

        var ex = Assert.Throws<Xunit.Sdk.FailException>(() =>
            TimedRun.Run(() => { release.Wait(); return 0; }, 50, "座標が折り返す"));

        // 残留させないため、待っている処理を解放して抜けさせる
        release.Set();
        Assert.Contains("座標が折り返す", ex.Message);
    }
}
