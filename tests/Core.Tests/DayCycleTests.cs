using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>
/// 昼夜: 1 日は DayLength（24000）。夜は 12000 以上 24000 未満。入力は 0..23999 に丸めてから判定する。
/// 仕様: docs/superpowers/specs/2026-12-28-player-survival-numbers-design.md 第 5 節。
/// </summary>
public class DayCycleTests
{
    [Fact]
    public void IsNight_Boundary()
    {
        Assert.False(DayCycle.IsNight(11999));
        Assert.True(DayCycle.IsNight(12000));
        Assert.True(DayCycle.IsNight(23999));
        Assert.False(DayCycle.IsNight(0));
        Assert.False(DayCycle.IsNight(24000)); // 0 に丸められる
    }
}
