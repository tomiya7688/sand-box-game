using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class StructureDiffTests
{
    private static StructureTemplate Make(StructureSize size, params StructureCell[] cells)
    {
        var ok = StructureTemplate.TryCreate(null, size, cells, null, out var t, out var error);
        Assert.True(ok, error);
        return t!;
    }

    [Fact]
    public void 同じ構造物なら差分は0件()
    {
        var a = Make(new StructureSize(3, 1, 3),
            new StructureCell(0, 0, 0, "base:stone", null),
            new StructureCell(1, 0, 2, "base:stone", null));
        var b = Make(new StructureSize(3, 1, 3),
            new StructureCell(0, 0, 0, "base:stone", null),
            new StructureCell(1, 0, 2, "base:stone", null));

        var diff = StructureDiffer.Diff(a, b);

        Assert.Empty(diff);
    }

    [Fact]
    public void 一箇所のブロックが変わると差分は1件でFromToが正しい()
    {
        var a = Make(new StructureSize(3, 1, 3),
            new StructureCell(0, 0, 0, "base:stone", null),
            new StructureCell(1, 0, 2, "base:stone", null));
        var b = Make(new StructureSize(3, 1, 3),
            new StructureCell(0, 0, 0, "base:stone", null),
            new StructureCell(1, 0, 2, "base:dirt", null));

        var diff = StructureDiffer.Diff(a, b);

        var entry = Assert.Single(diff);
        Assert.Equal(new StructureDiffEntry(1, 0, 2, "base:stone", null, "base:dirt", null), entry);
    }

    [Fact]
    public void 向きだけが変わると差分になる()
    {
        var a = Make(new StructureSize(2, 1, 1),
            new StructureCell(0, 0, 0, "base:stair", Facing.North));
        var b = Make(new StructureSize(2, 1, 1),
            new StructureCell(0, 0, 0, "base:stair", Facing.East));

        var diff = StructureDiffer.Diff(a, b);

        var entry = Assert.Single(diff);
        Assert.Equal(new StructureDiffEntry(0, 0, 0, "base:stair", Facing.North, "base:stair", Facing.East), entry);
    }

    [Fact]
    public void 大きさが違うテンプレートは片方だけにあるセルを差分として返す()
    {
        var a = Make(new StructureSize(1, 1, 1),
            new StructureCell(0, 0, 0, "base:stone", null));
        var b = Make(new StructureSize(4, 1, 1),
            new StructureCell(3, 0, 0, "base:stone", null));

        var diff = StructureDiffer.Diff(a, b);

        Assert.Equal(2, diff.Count);
        Assert.Equal(new StructureDiffEntry(0, 0, 0, "base:stone", null, null, null), diff[0]);
        Assert.Equal(new StructureDiffEntry(3, 0, 0, null, null, "base:stone", null), diff[1]);
    }
}
