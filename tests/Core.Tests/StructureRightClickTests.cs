using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class StructureRightClickTests
{
    [Fact]
    public void StructureMode_RightClickOnInteractBlock_ChoosesInteract_NotPlace()
    {
        // 構造物モードでも、視線の先の操作できるブロック（ドア・チェスト）は操作を優先する（#482）。
        // 構造物モードかどうかは規則の入力に入らない（Godot 側は構造物モードのときだけ Decide の結果を見る）。
        Assert.Equal(RightClickAction.Interact, RightClickRule.Decide(hasTarget: true, acceptsInteract: true));
    }

    [Fact]
    public void StructureMode_RightClickOnPlainBlock_ChoosesPlace()
    {
        // 操作できないブロックの上では構造物を置く。
        Assert.Equal(RightClickAction.Place, RightClickRule.Decide(hasTarget: true, acceptsInteract: false));
    }

    [Fact]
    public void StructureMode_RightClickOnInteractBlock_HidesStructurePreview()
    {
        // 操作になる対象の上では、構造物の予告を出さない（置かれないものを予告しない）。
        Assert.False(RightClickRule.ShowsStructurePreview(hasTarget: true, acceptsInteract: true));
    }
}
