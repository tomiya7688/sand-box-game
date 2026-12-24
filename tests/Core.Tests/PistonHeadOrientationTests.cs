using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>Issue #29 の仮説確認: 北向きのピストンの頭の板が、本体に接する南側（z 0.75〜1）にあるか。</summary>
public class PistonHeadOrientationTests
{
    private static string RealModsRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "project.godot"))) dir = dir.Parent;
        Assert.NotNull(dir);
        return Path.Combine(dir!.FullName, "mods");
    }

    [Fact]
    public void PistonHead_FacingNorth_PlateTouchesBodySide()
    {
        var blocks = new BlockRegistry();
        new ModLoader(blocks, new ItemRegistry(), new LoadReport(), new BehaviorRegistry(), new AnimationRegistry()).LoadMods(RealModsRoot());

        var world = new World(blocks);
        world.AddChunk(new Chunk(new ChunkPos(0, 0)));
        var head = new WorldPos(5, 5, 5);
        world.SetBlock(head, blocks.IdOf("base:piston_head"), Facing.North);

        var parts = ShapeResolver.Resolve(world, head, blocks);
        var plate = Assert.Single(parts);

        // 仮説: 板は z∈[0,0.25]（北側）に出る。期待: 本体に接する南側 z∈[0.75,1]。
        Assert.Equal("0.75,1", $"{plate.Min.Z:0.###},{plate.Max.Z:0.###}");
    }
}
