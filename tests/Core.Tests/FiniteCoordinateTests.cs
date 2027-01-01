using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class FiniteCoordinateTests
{
    [Fact]
    public void Keep_NaN_ReturnsLastFinite()
    {
        Assert.Equal(12.5, FiniteCoordinate.Keep(double.NaN, 12.5));
    }

    [Fact]
    public void Keep_PositiveInfinity_ReturnsLastFinite()
    {
        Assert.Equal(-3.25, FiniteCoordinate.Keep(double.PositiveInfinity, -3.25));
    }

    [Fact]
    public void Keep_NegativeInfinity_ReturnsLastFinite()
    {
        Assert.Equal(7.0, FiniteCoordinate.Keep(double.NegativeInfinity, 7.0));
    }

    [Fact]
    public void Keep_NormalValue_ReturnsValueAsIs()
    {
        Assert.Equal(4.75, FiniteCoordinate.Keep(4.75, 1.0));
    }

    // #191: 自動保存の経過時間に NaN が一度入っても、以後の保存が止まらないこと（Main の保存タイマーと同じ式）
    [Fact]
    public void AddElapsed_NaN_keeps_timer_so_later_time_still_reaches_the_interval()
    {
        double timer = FiniteCoordinate.AddElapsed(0.0, double.NaN);
        timer = FiniteCoordinate.AddElapsed(timer, 31.0);
        Assert.True(timer >= 30.0);
    }

    [Fact]
    public void AddElapsed_Infinity_keeps_timer()
    {
        Assert.Equal(5.0, FiniteCoordinate.AddElapsed(5.0, double.PositiveInfinity));
    }

    // #192: 負の経過時間で保存タイマーが戻り、次の保存が大幅に遅れないこと
    [Fact]
    public void AddElapsed_negative_delta_does_not_move_timer_back()
    {
        Assert.Equal(5.0, FiniteCoordinate.AddElapsed(5.0, -1e9));
    }

    [Fact]
    public void AddElapsed_adds_positive_delta()
    {
        Assert.Equal(6.5, FiniteCoordinate.AddElapsed(5.0, 1.5));
    }
}
