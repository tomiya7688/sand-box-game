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
    public void StructurePreview_IsHiddenOnInteractTarget()
    {
        // 操作できるブロックの上では、右クリックは操作になるので構造物の予告を出さない（#482）。
        Assert.False(RightClickRule.ShowsStructurePreview(hasTarget: true, acceptsInteract: true));
    }

    [Fact]
    public void StructurePreview_IsShownOnPlainTarget()
    {
        Assert.True(RightClickRule.ShowsStructurePreview(hasTarget: true, acceptsInteract: false));
    }

    [Fact]
    public void NoTarget_Places()
    {
        // 視線の先に何も当たらないときは設置する（操作できるブロックは無い）。
        Assert.Equal(RightClickAction.Place, RightClickRule.Decide(hasTarget: false, acceptsInteract: false));
    }

    [Fact]
    public void Sneaking_OnInteractBlock_Places()
    {
        // しゃがみ中（Shift）は、操作できるブロックの上でも設置する（Minecraft と同じ。#482）
        Assert.Equal(RightClickAction.Place, RightClickRule.Decide(hasTarget: true, acceptsInteract: true, sneaking: true));
    }

    [Fact]
    public void Sneaking_OnInteractBlock_ShowsPreview()
    {
        Assert.True(RightClickRule.ShowsStructurePreview(hasTarget: true, acceptsInteract: true, sneaking: true));
    }

    [Fact]
    public void NotSneaking_OnInteractBlock_StillInteracts()
    {
        Assert.Equal(RightClickAction.Interact, RightClickRule.Decide(hasTarget: true, acceptsInteract: true, sneaking: false));
    }
}
