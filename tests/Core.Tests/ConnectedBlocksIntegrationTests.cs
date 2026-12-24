using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>実 mods/ を読み、塀の接続が World → ShapeResolver → ChunkMesher まで通ることを確かめる。</summary>
public class ConnectedBlocksIntegrationTests
{
    private static readonly Box C = new(new Vec3(0.375f, 0, 0.375f), new Vec3(0.625f, 1, 0.625f));
    // 横木は各方向 2 本（y 0.375〜0.5625 と 0.75〜0.9375）
    private static readonly Box E1 = new(new Vec3(0.625f, 0.375f, 0.4375f), new Vec3(1, 0.5625f, 0.5625f));
    private static readonly Box E2 = new(new Vec3(0.625f, 0.75f, 0.4375f), new Vec3(1, 0.9375f, 0.5625f));
    private static readonly Box W1 = new(new Vec3(0, 0.375f, 0.4375f), new Vec3(0.375f, 0.5625f, 0.5625f));
    private static readonly Box W2 = new(new Vec3(0, 0.75f, 0.4375f), new Vec3(0.375f, 0.9375f, 0.5625f));

    private static string RealModsRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "project.godot"))) dir = dir.Parent;
        Assert.NotNull(dir);
        return Path.Combine(dir!.FullName, "mods");
    }

    [Fact]
    public void FenceLine_ConnectsAndDisconnects()
    {
        var report = new LoadReport();
        var blocks = new BlockRegistry();
        new ModLoader(blocks, new ItemRegistry(), report, new BehaviorRegistry(), new AnimationRegistry()).LoadMods(RealModsRoot());
        Assert.Empty(report.Warnings);

        var fence = blocks.IdOf("base:fence");
        var world = new World(blocks);
        var chunk = new Chunk(new ChunkPos(0, 0));
        world.AddChunk(chunk);
        var left = new WorldPos(4, 5, 5);
        var mid = new WorldPos(5, 5, 5);
        var right = new WorldPos(6, 5, 5);
        world.SetBlock(left, fence);
        world.SetBlock(mid, fence);
        world.SetBlock(right, fence);

        Assert.Equal(new[] { C, E1, E2, W1, W2 }, ShapeResolver.Resolve(world, mid, blocks));
        Assert.Equal(new[] { C, E1, E2 }, ShapeResolver.Resolve(world, left, blocks));
        Assert.Equal(264, new ChunkMesher().Build(world, new ChunkPos(0, 0), blocks).Vertices.Count);

        chunk.MeshDirty = false;
        world.SetBlock(mid, (ushort)0);

        Assert.True(chunk.MeshDirty);
        Assert.Equal(new[] { C }, ShapeResolver.Resolve(world, left, blocks));
        Assert.Equal(new[] { C }, ShapeResolver.Resolve(world, right, blocks));
        Assert.Equal(48, new ChunkMesher().Build(world, new ChunkPos(0, 0), blocks).Vertices.Count);
    }
}
