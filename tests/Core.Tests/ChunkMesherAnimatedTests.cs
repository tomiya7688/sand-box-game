using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class ChunkMesherAnimatedTests
{
    [Fact]
    public void AnimatedBlock_EmitsNoFaces_OtherBlocksStillDo()
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("base:stone", true, default));
        var door = reg.Register(new BlockDefinition("base:door", true, default));
        var world = new World(reg);
        var chunk = new Chunk(new ChunkPos(0, 0));
        chunk.Set(5, 5, 5, door);
        chunk.Set(9, 5, 5, stone);
        world.AddChunk(chunk);

        var animated = new HashSet<ushort> { door };
        var mesh = new ChunkMesher().Build(world, new ChunkPos(0, 0), reg, animated);
        Assert.Equal(6 * 4, mesh.Vertices.Count); // 石の 6 面だけ
    }

    [Fact]
    public void OnlyAnimatedBlock_EmitsZeroFaces()
    {
        var reg = new BlockRegistry();
        var door = reg.Register(new BlockDefinition("base:door", true, default));
        var world = new World(reg);
        var chunk = new Chunk(new ChunkPos(0, 0));
        chunk.Set(5, 5, 5, door);
        world.AddChunk(chunk);

        var mesh = new ChunkMesher().Build(world, new ChunkPos(0, 0), reg, new HashSet<ushort> { door });
        Assert.Empty(mesh.Vertices);
        Assert.Empty(mesh.Indices);
    }

    [Fact]
    public void AnimatedNeighbor_DoesNotHideFacesOfStaticBlock()
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("base:stone", true, default));
        var door = reg.Register(new BlockDefinition("base:door", true, default));
        var world = new World(reg);
        var chunk = new Chunk(new ChunkPos(0, 0));
        chunk.Set(5, 5, 5, stone);
        chunk.Set(6, 5, 5, door);
        world.AddChunk(chunk);

        var mesh = new ChunkMesher().Build(world, new ChunkPos(0, 0), reg, new HashSet<ushort> { door });
        Assert.Equal(6 * 4, mesh.Vertices.Count); // 動くブロックは壁にならない
    }
}
