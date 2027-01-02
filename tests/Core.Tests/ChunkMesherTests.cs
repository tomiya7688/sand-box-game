using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class ChunkMesherTests
{
    [Fact]
    public void SingleBlock_EmitsSixFaces()
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("base:stone", true, new Color32(1, 2, 3)));
        var world = new World(reg);
        var chunk = new Chunk(new ChunkPos(0, 0));
        chunk.Set(5, 5, 5, stone);
        world.AddChunk(chunk);

        var mesh = new ChunkMesher().Build(world, new ChunkPos(0, 0), reg);
        Assert.Equal(6 * 4, mesh.Vertices.Count);
        Assert.Equal(6 * 6, mesh.Indices.Count);
        Assert.Equal(mesh.Vertices.Count, mesh.Colors.Count);
        Assert.All(mesh.Colors, c => Assert.Equal(new Color32(1, 2, 3), c));
    }

    [Fact]
    public void TwoAdjacentOpaqueBlocks_HideSharedFaces()
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("base:stone", true, default));
        var world = new World(reg);
        var chunk = new Chunk(new ChunkPos(0, 0));
        chunk.Set(5, 5, 5, stone);
        chunk.Set(6, 5, 5, stone);
        world.AddChunk(chunk);

        var mesh = new ChunkMesher().Build(world, new ChunkPos(0, 0), reg);
        Assert.Equal(10 * 4, mesh.Vertices.Count); // 6 + 6 - 2 面
    }

    [Fact]
    public void BorderFace_WithUnloadedNeighbor_IsDrawn()
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("base:stone", true, default));
        var world = new World(reg);
        var chunk = new Chunk(new ChunkPos(0, 0));
        chunk.Set(0, 5, 5, stone); // x=0 の面は隣 (-1,0) が未読み込みなので描く
        world.AddChunk(chunk);

        var mesh = new ChunkMesher().Build(world, new ChunkPos(0, 0), reg);
        Assert.Equal(6 * 4, mesh.Vertices.Count);
    }

    [Fact]
    public void BorderFace_WithLoadedOpaqueNeighbor_IsCulled()
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("base:stone", true, default));
        var world = new World(reg);
        var a = new Chunk(new ChunkPos(0, 0));
        var b = new Chunk(new ChunkPos(-1, 0));
        a.Set(0, 5, 5, stone);
        b.Set(15, 5, 5, stone);
        world.AddChunk(a);
        world.AddChunk(b);

        var mesh = new ChunkMesher().Build(world, new ChunkPos(0, 0), reg);
        Assert.Equal(5 * 4, mesh.Vertices.Count);
    }
}
