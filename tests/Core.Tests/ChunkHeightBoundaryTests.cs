using SandBox.Core;
using Xunit;

namespace Core.Tests;

// 高さの範囲外（Y = -1 と Y = Chunk.Height）と、ローカル X の範囲外（lx = 16）の振る舞いを直接固定する。
// World.GetBlock は範囲外の Y で 0（Air）を返し、Chunk.Get / Set は範囲外で ArgumentOutOfRangeException を投げる。
public class ChunkHeightBoundaryTests
{
    [Fact]
    public void GetBlock_YBelowHeight_ReturnsAir()
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("base:stone", true, default));
        var world = new World(reg);
        var chunk = new Chunk(new ChunkPos(0, 0));
        world.AddChunk(chunk);
        chunk.Set(0, 0, 0, stone);

        Assert.Equal((ushort)0, world.GetBlock(new WorldPos(0, -1, 0)));
    }

    [Fact]
    public void GetBlock_YAtOrAboveHeight_ReturnsAir()
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("base:stone", true, default));
        var world = new World(reg);
        var chunk = new Chunk(new ChunkPos(0, 0));
        world.AddChunk(chunk);
        chunk.Set(0, Chunk.Height - 1, 0, stone);

        Assert.Equal(stone, world.GetBlock(new WorldPos(0, Chunk.Height - 1, 0)));
        Assert.Equal((ushort)0, world.GetBlock(new WorldPos(0, Chunk.Height, 0)));
    }

    [Fact]
    public void Chunk_Get_YOutOfHeight_Throws()
    {
        var chunk = new Chunk(new ChunkPos(0, 0));

        Assert.Throws<ArgumentOutOfRangeException>(() => chunk.Get(0, Chunk.Height, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => chunk.Get(0, -1, 0));
    }

    [Fact]
    public void Chunk_Set_YOutOfHeight_Throws()
    {
        var chunk = new Chunk(new ChunkPos(0, 0));

        Assert.Throws<ArgumentOutOfRangeException>(() => chunk.Set(0, Chunk.Height, 0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => chunk.Set(0, -1, 0, 1));
    }

    [Fact]
    public void Chunk_Get_LocalXSixteen_Throws()
    {
        var chunk = new Chunk(new ChunkPos(0, 0));

        Assert.Throws<ArgumentOutOfRangeException>(() => chunk.Get(16, 10, 0));
    }
}
