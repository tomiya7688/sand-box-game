using System.Collections.Generic;
using System.Linq;
using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class CutViewTests
{
    [Fact]
    public void Default_IsOff_AndHidesNothing()
    {
        var cut = new CutView();
        Assert.False(cut.Enabled);
        Assert.Null(cut.Level);
        Assert.Equal(0, cut.Version);
    }

    [Fact]
    public void Toggle_OnAtEyeLayer_ThenOff()
    {
        var cut = new CutView();

        Assert.True(cut.Toggle(64));
        Assert.Equal(64, cut.Level);
        Assert.Equal(1, cut.Version);

        Assert.False(cut.Toggle(64));
        Assert.Null(cut.Level);
        Assert.Equal(2, cut.Version);
    }

    [Fact]
    public void Move_ChangesLevelOnlyWhenOn_AndClampsToTheWorld()
    {
        var cut = new CutView();
        cut.Move(+1);
        Assert.Null(cut.Level);
        Assert.Equal(0, cut.Version);

        cut.Toggle(Chunk.Height - 1);
        var before = cut.Version;
        cut.Move(+1);                       // 最上段より上へは行かない
        Assert.Equal(Chunk.Height - 1, cut.Level);
        Assert.Equal(before, cut.Version);  // 変わらなければ版も変えない（再描画の無駄を防ぐ）

        cut.Move(-3);
        Assert.Equal(Chunk.Height - 4, cut.Level);

        cut.Toggle(0);      // 表示中なので解除される
        Assert.False(cut.Enabled);
        cut.Toggle(0);      // 改めて 0 の段で表示する
        cut.Move(+1);
        cut.Move(-5);
        Assert.Equal(0, cut.Level);
    }

    [Fact]
    public void Toggle_WithOutOfRangeEye_IsClamped()
    {
        var cut = new CutView();
        cut.Toggle(-20);
        Assert.Equal(0, cut.Level);
        cut.Toggle(0);
        cut.Toggle(10_000);
        Assert.Equal(Chunk.Height - 1, cut.Level);
    }

    [Fact]
    public void HiddenCells_WhenOff_AreOnlyTheInnerSet()
    {
        var inner = new HashSet<WorldPos> { new(1, 200, 1) };
        var cut = new CutView();
        var cells = new CutHiddenCells(cut, inner);

        Assert.True(cells.Contains(new WorldPos(1, 200, 1)));
        Assert.False(cells.Contains(new WorldPos(0, 250, 0)));
        Assert.Single(cells);
    }

    [Fact]
    public void HiddenCells_WhenOn_HidesEverythingAboveTheLevel()
    {
        var cut = new CutView();
        cut.Toggle(5);
        var inner = new HashSet<WorldPos> { new(3, 2, 3) };
        var cells = new CutHiddenCells(cut, inner);

        Assert.False(cells.Contains(new WorldPos(0, 5, 0)));  // 段そのものは見える
        Assert.False(cells.Contains(new WorldPos(0, 0, 0)));
        Assert.True(cells.Contains(new WorldPos(0, 6, 0)));   // 一段上は隠す
        Assert.True(cells.Contains(new WorldPos(-40, 200, 7)));
        Assert.True(cells.Contains(new WorldPos(3, 2, 3)));   // 内側の集合は従来どおり隠す
    }

    [Fact]
    public void HiddenCells_FollowLevelChangesWithoutNewWrapper()
    {
        var cut = new CutView();
        var cells = new CutHiddenCells(cut, new HashSet<WorldPos>());
        Assert.False(cells.Contains(new WorldPos(0, 9, 0)));

        cut.Toggle(8);
        Assert.True(cells.Contains(new WorldPos(0, 9, 0)));

        cut.Move(+1);
        Assert.False(cells.Contains(new WorldPos(0, 9, 0)));
    }

    [Fact]
    public void HiddenCells_EnumerationIsTheInnerSetOnly()
    {
        // 断面は Contains だけで効く。列挙と Count は内側の集合のまま（メッシャーは Contains しか使わない）
        var cut = new CutView();
        cut.Toggle(3);
        var inner = new HashSet<WorldPos> { new(0, 1, 0) };
        var cells = new CutHiddenCells(cut, inner);

        Assert.Equal(new[] { new WorldPos(0, 1, 0) }, cells.ToList());
        Assert.Single(cells);
    }
}
