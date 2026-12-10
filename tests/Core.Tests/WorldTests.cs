using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class WorldTests
{
    private static (World world, ushort stone) Make()
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("base:stone", true, default));
        return (new World(reg), stone);
    }

    [Fact]
    public void SetBlock_OnBorder_MarksNeighborMeshDirty()
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("base:stone", true, default));
        var world = new World(reg);
        world.AddChunk(new Chunk(new ChunkPos(0, 0)));
        world.AddChunk(new Chunk(new ChunkPos(-1, 0)));
        world.GetChunk(new ChunkPos(-1, 0))!.MeshDirty = false;

        world.SetBlock(new WorldPos(0, 10, 5), stone); // 境界 x=0 は隣の chunk(-1,0) にも影響
        Assert.True(world.GetChunk(new ChunkPos(-1, 0))!.MeshDirty);
    }

    [Theory]
    [InlineData(15, 5, 1, 0)]
    [InlineData(5, 0, 0, -1)]
    [InlineData(5, 15, 0, 1)]
    public void SetBlock_OnOtherBorders_MarksNeighborMeshDirty(int lx, int lz, int dx, int dz)
    {
        var (world, stone) = Make();
        world.AddChunk(new Chunk(new ChunkPos(0, 0)));
        world.AddChunk(new Chunk(new ChunkPos(dx, dz)));
        world.GetChunk(new ChunkPos(dx, dz))!.MeshDirty = false;
        world.SetBlock(new WorldPos(lx, 10, lz), stone);
        Assert.True(world.GetChunk(new ChunkPos(dx, dz))!.MeshDirty);
    }

    [Fact]
    public void SetBlock_Interior_DoesNotDirtyNeighbor()
    {
        var (world, stone) = Make();
        world.AddChunk(new Chunk(new ChunkPos(0, 0)));
        world.AddChunk(new Chunk(new ChunkPos(1, 0)));
        world.GetChunk(new ChunkPos(1, 0))!.MeshDirty = false;
        world.SetBlock(new WorldPos(8, 10, 8), stone);
        Assert.False(world.GetChunk(new ChunkPos(1, 0))!.MeshDirty);
    }

    [Fact]
    public void SetBlock_BorderWithUnloadedNeighbor_DoesNotThrow()
    {
        var (world, stone) = Make();
        world.AddChunk(new Chunk(new ChunkPos(0, 0)));
        world.SetBlock(new WorldPos(0, 10, 0), stone);
        Assert.Equal(stone, world.GetBlock(new WorldPos(0, 10, 0)));
    }

    [Fact]
    public void SetBlock_MarksOwnChunkDirty()
    {
        var (world, stone) = Make();
        var c = new Chunk(new ChunkPos(0, 0));
        world.AddChunk(c);
        c.MeshDirty = false;
        c.SaveDirty = false;
        world.SetBlock(new WorldPos(8, 10, 8), stone);
        Assert.True(c.MeshDirty);
        Assert.True(c.SaveDirty);
    }

    [Fact]
    public void GetSetBlock_NegativeCoordinates_RoundTrip()
    {
        var (world, stone) = Make();
        world.AddChunk(new Chunk(new ChunkPos(-1, -1)));
        var p = new WorldPos(-1, 3, -16);
        world.SetBlock(p, stone);
        Assert.Equal(stone, world.GetBlock(p));
        Assert.Equal(stone, world.GetChunk(new ChunkPos(-1, -1))!.Get(15, 3, 0));
    }

    [Fact]
    public void Chunk_DistinctCellsDoNotCollide()
    {
        var c = new Chunk(new ChunkPos(0, 0));
        c.Set(1, 2, 3, 7);
        c.Set(3, 2, 1, 8);
        c.Set(1, 3, 2, 9);
        Assert.Equal((ushort)7, c.Get(1, 2, 3));
        Assert.Equal((ushort)8, c.Get(3, 2, 1));
        Assert.Equal((ushort)9, c.Get(1, 3, 2));
    }

    [Fact]
    public void GetBlock_UnloadedChunk_ReturnsAir()
    {
        var world = new World(new BlockRegistry());
        Assert.Equal((ushort)0, world.GetBlock(new WorldPos(100, 10, 100)));
    }

    [Fact]
    public void RemoveChunk_RemovesAndReportsResult()
    {
        var (world, _) = Make();
        world.AddChunk(new Chunk(new ChunkPos(0, 0)));
        Assert.True(world.RemoveChunk(new ChunkPos(0, 0)));
        Assert.False(world.RemoveChunk(new ChunkPos(0, 0)));
        Assert.Null(world.GetChunk(new ChunkPos(0, 0)));
    }

    [Fact]
    public void SetBlock_OutOfHeight_Throws()
    {
        var world = new World(new BlockRegistry());
        world.AddChunk(new Chunk(new ChunkPos(0, 0)));
        Assert.Throws<ArgumentOutOfRangeException>(() => world.SetBlock(new WorldPos(0, 256, 0), 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => world.SetBlock(new WorldPos(0, -1, 0), 1));
    }
}
