using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>
/// 落下ダメージの規則（Issue #479）。落下距離（ブロック単位）から決まる純粋な関数。
/// 出典は docs/superpowers/specs/2026-12-28-player-survival-numbers-design.md 第 4 節:
/// ダメージ = max(0, floor(落下距離) - 3)。無傷は 3 ブロックまで。
/// </summary>
public class FallDamageTests
{
    [Theory]
    [InlineData(0.0, 0)]
    [InlineData(1.0, 0)]
    [InlineData(3.0, 0)]
    [InlineData(3.99, 0)]
    [InlineData(4.0, 1)]
    [InlineData(5.0, 2)]
    [InlineData(23.0, 20)]
    [InlineData(24.0, 21)]
    public void ForHeight_NoDamageAtOrBelowThreeBlocks_ThenOnePerBlock(double blocks, int expected)
    {
        Assert.Equal(expected, FallDamage.ForHeight(blocks));
    }

    [Theory]
    [InlineData(-1.0)]
    [InlineData(double.NaN)]
    public void ForHeight_NegativeOrNaN_IsZero(double blocks)
    {
        Assert.Equal(0, FallDamage.ForHeight(blocks));
    }

    [Fact]
    public void ForHeight_ThresholdIsThreeBlocks()
    {
        Assert.Equal(3, FallDamage.Threshold);
    }
}
