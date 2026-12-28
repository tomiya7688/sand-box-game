using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class RightClickRuleTests
{
    [Fact]
    public void InteractBlockUnderCursor_Interacts()
    {
        // 操作できるブロックの上の右クリックは、設置より操作を優先する（#482）。
        Assert.Equal(RightClickAction.Interact, RightClickRule.Decide(hasTarget: true, acceptsInteract: true));
    }

    [Fact]
    public void NonInteractBlockUnderCursor_Places()
    {
        Assert.Equal(RightClickAction.Place, RightClickRule.Decide(hasTarget: true, acceptsInteract: false));
    }

    [Fact]
    public void NoTarget_Places()
    {
        // 視線の先に何も当たらないときは設置する（操作できるブロックは無い）。
        Assert.Equal(RightClickAction.Place, RightClickRule.Decide(hasTarget: false, acceptsInteract: false));
    }
}
