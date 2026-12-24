using SandBox.Core;

namespace Core.Tests;

/// <summary>base:stairs の角の追加 arms が、south 側と north 側で鏡写し（z 方向に反転）になっていることを確かめる。</summary>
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
    public void NorthCorner_IsMirrorOfSouthCorner(Facing facing)
    {
        var shape = StairsShape();

        var south = CornerArm(shape, Direction.South, facing).Part;
        var north = CornerArm(shape, Direction.North, facing).Part;

        // z 方向に反転: south の z [a, b] は north の z [1 - b, 1 - a]。x と y は同じ。
        var mirrored = new Box(
            new Vec3(south.Min.X, south.Min.Y, 1f - south.Max.Z),
            new Vec3(south.Max.X, south.Max.Y, 1f - south.Min.Z));
        Assert.Equal(mirrored, north);
    }
}
