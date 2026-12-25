using SandBox.Core;

namespace Core.Tests;

/// <summary>base:stairs の角の追加 arms が south 側だけにあり、north 側の角は背面の arm に含まれることを確かめる。</summary>
public class BaseStairsCornerTests
{
    private static string RealModsRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "project.godot"))) dir = dir.Parent;
        Assert.NotNull(dir);
        return Path.Combine(dir!.FullName, "mods");
    }

    private static BlockShape StairsShape()
    {
        var report = new LoadReport();
        var blocks = new BlockRegistry();
        new ModLoader(blocks, new ItemRegistry(), report, new BehaviorRegistry(), new AnimationRegistry()).LoadMods(RealModsRoot());
        Assert.Empty(report.Warnings);
        return blocks.Get(blocks.IdOf("base:stairs")).Shape!;
    }

    private static ShapeArm CornerArm(BlockShape shape, Direction dir, Facing facing)
    {
        var matches = shape.Arms.Where(a => a.When is { } w
            && w.NeighborGroup == "stairs" && w.Dir == dir && w.NeighborFacing == facing).ToList();
        Assert.Single(matches);
        return matches[0];
    }

    [Theory]
    [InlineData(Facing.East)]
    [InlineData(Facing.West)]
    public void NorthCorner_HasNoArmBecauseBackArmCoversIt(Facing facing)
    {
        var shape = StairsShape();

        // north の角は背面（条件なしの arm）に含まれるので、north 側の追加 arm は無い。
        Assert.DoesNotContain(shape.Arms, a => a.When is { } w
            && w.NeighborGroup == "stairs" && w.Dir == Direction.North && w.NeighborFacing == facing);

        var back = Assert.Single(shape.Arms, a => a.When is null).Part;
        var south = CornerArm(shape, Direction.South, facing).Part;

        // south の角を z 方向に反転した箱（north の角の位置）が、背面の中に収まる。
        Assert.True(back.Min.X <= south.Min.X && south.Max.X <= back.Max.X);
        Assert.True(back.Min.Y <= south.Min.Y && south.Max.Y <= back.Max.Y);
        Assert.True(back.Min.Z <= 1f - south.Max.Z && 1f - south.Min.Z <= back.Max.Z);
    }
}
