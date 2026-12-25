using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class FloorBreakRuleTests
{
    [Fact]
    public void CanBreak_FloorY_ReturnsFalse()
    {
        // 世界の底（y=0）は、どのブロックでも壊せない（#410）
        Assert.False(BlockBreakRules.CanBreak(0));
    }

    [Fact]
    public void CanBreak_AboveFloor_ReturnsTrue()
    {
        Assert.True(BlockBreakRules.CanBreak(1));
    }
}
