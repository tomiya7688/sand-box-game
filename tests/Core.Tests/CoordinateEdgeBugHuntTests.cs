using SandBox.Core;
using Xunit;

namespace Core.Tests;

// ワールド座標の境界値の現在の振る舞いを固定する（バグ探し用。意図された仕様は推測していない）。
// 読んだ結論:
//  - WorldPos.Chunk は >> 4（算術シフト）なので負の座標は床除算、LocalX/LocalZ は & 15 で 0〜15。
//  - World.GetBlock は Y の範囲外と未読み込みチャンクで 0（Air）を返す。
//  - World.SetBlock は Y の範囲外で ArgumentOutOfRangeException、未読み込みチャンクで InvalidOperationException。
//  - ChunkPos.ToWorldOrigin は checked なので、チャンク座標の範囲外のみ OverflowException。
public class CoordinateEdgeBugHuntTests
{
    private static (World world, ushort stone) NewWorld()
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("base:stone", true, default));
        return (new World(reg), stone);
    }

    // ---- 負の X / Z とチャンク境界 ----

    [Fact]
    public void CoordinateEdge_NegativeX_MinusOne_IsLocalFifteenOfChunkMinusOne()
    {
        var p = new WorldPos(-1, 10, 0);

        Assert.Equal(new ChunkPos(-1, 0), p.Chunk);
        Assert.Equal(15, p.LocalX);
    }

    [Fact]
    public void CoordinateEdge_NegativeX_MinusSixteen_IsLocalZeroOfChunkMinusOne()
    {
        var p = new WorldPos(-16, 10, 0);

        Assert.Equal(new ChunkPos(-1, 0), p.Chunk);
        Assert.Equal(0, p.LocalX);
    }

    [Fact]
    public void CoordinateEdge_NegativeX_MinusSeventeen_IsLocalFifteenOfChunkMinusTwo()
    {
        var p = new WorldPos(-17, 10, 0);

        Assert.Equal(new ChunkPos(-2, 0), p.Chunk);
        Assert.Equal(15, p.LocalX);
    }

    [Fact]
    public void CoordinateEdge_NegativeZ_MinusOne_MinusSixteen_MinusSeventeen_MapToChunks()
    {
        Assert.Equal(new ChunkPos(0, -1), new WorldPos(0, 10, -1).Chunk);
        Assert.Equal(15, new WorldPos(0, 10, -1).LocalZ);

        Assert.Equal(new ChunkPos(0, -1), new WorldPos(0, 10, -16).Chunk);
        Assert.Equal(0, new WorldPos(0, 10, -16).LocalZ);

        Assert.Equal(new ChunkPos(0, -2), new WorldPos(0, 10, -17).Chunk);
        Assert.Equal(15, new WorldPos(0, 10, -17).LocalZ);
    }

    [Fact]
    public void CoordinateEdge_NegativeX_SetAndGetAcrossBoundary_RoundTripsInLoadedChunks()
    {
        var (world, stone) = NewWorld();
        world.AddChunk(new Chunk(new ChunkPos(-1, 0)));
        world.AddChunk(new Chunk(new ChunkPos(-2, 0)));

        world.SetBlock(new WorldPos(-1, 5, 0), stone);
        world.SetBlock(new WorldPos(-16, 5, 0), stone);
        world.SetBlock(new WorldPos(-17, 5, 0), stone);

        Assert.Equal(stone, world.GetBlock(new WorldPos(-1, 5, 0)));
        Assert.Equal(stone, world.GetBlock(new WorldPos(-16, 5, 0)));
        Assert.Equal(stone, world.GetBlock(new WorldPos(-17, 5, 0)));
        // 隣のローカル座標に漏れていないこと
        Assert.Equal((ushort)0, world.GetBlock(new WorldPos(-2, 5, 0)));
        Assert.Equal((ushort)0, world.GetBlock(new WorldPos(-15, 5, 0)));
        Assert.Equal(stone, world.GetChunk(new ChunkPos(-1, 0))!.Get(15, 5, 0));
        Assert.Equal(stone, world.GetChunk(new ChunkPos(-1, 0))!.Get(0, 5, 0));
        Assert.Equal(stone, world.GetChunk(new ChunkPos(-2, 0))!.Get(15, 5, 0));
    }

    [Fact]
    public void CoordinateEdge_NegativeZ_SetAndGetAcrossBoundary_RoundTripsInLoadedChunks()
    {
        var (world, stone) = NewWorld();
        world.AddChunk(new Chunk(new ChunkPos(0, -1)));
        world.AddChunk(new Chunk(new ChunkPos(0, -2)));

        world.SetBlock(new WorldPos(0, 5, -1), stone);
        world.SetBlock(new WorldPos(0, 5, -16), stone);
        world.SetBlock(new WorldPos(0, 5, -17), stone);

        Assert.Equal(stone, world.GetBlock(new WorldPos(0, 5, -1)));
        Assert.Equal(stone, world.GetBlock(new WorldPos(0, 5, -16)));
        Assert.Equal(stone, world.GetBlock(new WorldPos(0, 5, -17)));
        Assert.Equal((ushort)0, world.GetBlock(new WorldPos(0, 5, -15)));
        Assert.Equal(stone, world.GetChunk(new ChunkPos(0, -1))!.Get(0, 5, 15));
        Assert.Equal(stone, world.GetChunk(new ChunkPos(0, -2))!.Get(0, 5, 15));
    }

    [Fact]
    public void CoordinateEdge_NegativeX_UnloadedChunk_GetReturnsAir_SetThrowsInvalidOperation()
    {
        var (world, stone) = NewWorld();
        world.AddChunk(new Chunk(new ChunkPos(-1, 0)));

        // チャンク -2 は未読み込み。GetBlock は 0、SetBlock は例外。
        Assert.Equal((ushort)0, world.GetBlock(new WorldPos(-17, 5, 0)));
        Assert.Throws<InvalidOperationException>(() => world.SetBlock(new WorldPos(-17, 5, 0), stone));
    }

    // ---- int.MinValue / int.MaxValue ----

    [Fact]
    public void CoordinateEdge_IntMinValue_ChunkIsMinimumChunkWithLocalZero()
    {
        var p = new WorldPos(int.MinValue, 0, int.MinValue);

        Assert.Equal(new ChunkPos(int.MinValue >> 4, int.MinValue >> 4), p.Chunk);
        Assert.Equal(-134217728, p.Chunk.CX);
        Assert.Equal(0, p.LocalX);
        Assert.Equal(0, p.LocalZ);
    }

    [Fact]
    public void CoordinateEdge_IntMaxValue_ChunkIsMaximumChunkWithLocalFifteen()
    {
        var p = new WorldPos(int.MaxValue, 0, int.MaxValue);

        Assert.Equal(new ChunkPos(int.MaxValue >> 4, int.MaxValue >> 4), p.Chunk);
        Assert.Equal(134217727, p.Chunk.CX);
        Assert.Equal(15, p.LocalX);
        Assert.Equal(15, p.LocalZ);
    }

    [Fact]
    public void CoordinateEdge_IntMinValue_GetBlock_UnloadedReturnsAir_NoThrow()
    {
        var (world, _) = NewWorld();

        Assert.Equal((ushort)0, world.GetBlock(new WorldPos(int.MinValue, 5, int.MinValue)));
        Assert.Equal((ushort)0, world.GetBlock(new WorldPos(int.MaxValue, 5, int.MaxValue)));
    }

    [Fact]
    public void CoordinateEdge_IntMinValue_SetBlock_UnloadedThrowsInvalidOperation()
    {
        var (world, stone) = NewWorld();

        Assert.Throws<InvalidOperationException>(() => world.SetBlock(new WorldPos(int.MinValue, 5, int.MinValue), stone));
        Assert.Throws<InvalidOperationException>(() => world.SetBlock(new WorldPos(int.MaxValue, 5, int.MaxValue), stone));
    }

    [Fact]
    public void CoordinateEdge_IntMinValue_LoadedChunk_SetAndGetWork()
    {
        var (world, stone) = NewWorld();
        world.AddChunk(new Chunk(new ChunkPos(int.MinValue >> 4, int.MinValue >> 4)));

        world.SetBlock(new WorldPos(int.MinValue, 5, int.MinValue), stone);

        Assert.Equal(stone, world.GetBlock(new WorldPos(int.MinValue, 5, int.MinValue)));
        Assert.Equal(stone, world.GetChunk(new ChunkPos(int.MinValue >> 4, int.MinValue >> 4))!.Get(0, 5, 0));
    }

    [Fact]
    public void CoordinateEdge_IntMaxValue_LoadedChunk_SetAndGetWork()
    {
        var (world, stone) = NewWorld();
        world.AddChunk(new Chunk(new ChunkPos(int.MaxValue >> 4, int.MaxValue >> 4)));

        world.SetBlock(new WorldPos(int.MaxValue, 5, int.MaxValue), stone);

        Assert.Equal(stone, world.GetBlock(new WorldPos(int.MaxValue, 5, int.MaxValue)));
        Assert.Equal(stone, world.GetChunk(new ChunkPos(int.MaxValue >> 4, int.MaxValue >> 4))!.Get(15, 5, 15));
    }

    [Fact]
    public void CoordinateEdge_ChunkOriginAtIntMinValueRange_ToWorldOriginDoesNotThrow()
    {
        // 最小のチャンクの原点は int.MinValue ちょうどに収まる。
        var origin = new ChunkPos(int.MinValue >> 4, int.MinValue >> 4).ToWorldOrigin();

        Assert.Equal(int.MinValue, origin.X);
        Assert.Equal(int.MinValue, origin.Z);
    }

    [Fact]
    public void CoordinateEdge_ChunkOriginAtIntMaxValueRange_ToWorldOriginDoesNotThrow()
    {
        // 最大のチャンクの原点は int.MaxValue - 15 に収まる（+1 チャンクだけが越える）。
        var origin = new ChunkPos(int.MaxValue >> 4, int.MaxValue >> 4).ToWorldOrigin();

        Assert.Equal((int.MaxValue >> 4) * 16, origin.X);
        Assert.Equal((int.MaxValue >> 4) * 16, origin.Z);
    }

    // ---- Y の範囲外（-1 と 256） ----

    [Fact]
    public void CoordinateEdge_YMinusOne_GetBlockAndGetFacing_ReturnAirAndNull()
    {
        var (world, stone) = NewWorld();
        var chunk = new Chunk(new ChunkPos(0, 0));
        world.AddChunk(chunk);
        chunk.Set(0, 0, 0, stone);

        Assert.Equal((ushort)0, world.GetBlock(new WorldPos(0, -1, 0)));
        Assert.Null(world.GetFacing(new WorldPos(0, -1, 0)));
    }

    [Fact]
    public void CoordinateEdge_YMinusOne_SetBlock_ThrowsArgumentOutOfRange()
    {
        var (world, stone) = NewWorld();
        world.AddChunk(new Chunk(new ChunkPos(0, 0)));

        Assert.Throws<ArgumentOutOfRangeException>(() => world.SetBlock(new WorldPos(0, -1, 0), stone));
    }

    [Fact]
    public void CoordinateEdge_Y256_GetBlockAndGetFacing_ReturnAirAndNull()
    {
        var (world, stone) = NewWorld();
        var chunk = new Chunk(new ChunkPos(0, 0));
        world.AddChunk(chunk);
        chunk.Set(0, 255, 0, stone);

        Assert.Equal((ushort)0, world.GetBlock(new WorldPos(0, Chunk.Height, 0)));
        Assert.Null(world.GetFacing(new WorldPos(0, Chunk.Height, 0)));
    }

    [Fact]
    public void CoordinateEdge_Y256_SetBlock_ThrowsArgumentOutOfRange()
    {
        var (world, stone) = NewWorld();
        world.AddChunk(new Chunk(new ChunkPos(0, 0)));

        Assert.Throws<ArgumentOutOfRangeException>(() => world.SetBlock(new WorldPos(0, Chunk.Height, 0), stone));
    }

    [Fact]
    public void CoordinateEdge_YOutOfRange_MarkCellMeshDirty_IsNoOp()
    {
        var (world, _) = NewWorld();
        var chunk = new Chunk(new ChunkPos(0, 0));
        world.AddChunk(chunk);
        chunk.MeshDirty = false;

        world.MarkCellMeshDirty(new WorldPos(0, -1, 0));
        world.MarkCellMeshDirty(new WorldPos(0, Chunk.Height, 0));

        Assert.False(chunk.MeshDirty);
    }

    [Fact]
    public void CoordinateEdge_YOutOfRange_MoveBlocks_ThrowsArgumentOutOfRange()
    {
        var (world, stone) = NewWorld();
        var chunk = new Chunk(new ChunkPos(0, 0));
        world.AddChunk(chunk);
        chunk.Set(0, 5, 0, stone);

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            world.MoveBlocks(new[] { (new WorldPos(0, 5, 0), new WorldPos(0, -1, 0)) }));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            world.MoveBlocks(new[] { (new WorldPos(0, 5, 0), new WorldPos(0, Chunk.Height, 0)) }));
        // 何も変わっていないこと（検証で拒否）
        Assert.Equal(stone, chunk.Get(0, 5, 0));
    }

    // ---- チャンク内インデックス: 15 と 16 ----

    [Fact]
    public void CoordinateEdge_WorldFifteenAndSixteen_MapToChunkZeroAndOne_ForXAndZ()
    {
        Assert.Equal(new ChunkPos(0, 0), new WorldPos(15, 0, 15).Chunk);
        Assert.Equal(15, new WorldPos(15, 0, 15).LocalX);
        Assert.Equal(15, new WorldPos(15, 0, 15).LocalZ);

        Assert.Equal(new ChunkPos(1, 1), new WorldPos(16, 0, 16).Chunk);
        Assert.Equal(0, new WorldPos(16, 0, 16).LocalX);
        Assert.Equal(0, new WorldPos(16, 0, 16).LocalZ);
    }

    [Fact]
    public void CoordinateEdge_WorldFifteenAndSixteen_SetAndGetLandInSeparateChunks()
    {
        var (world, stone) = NewWorld();
        world.AddChunk(new Chunk(new ChunkPos(0, 0)));
        world.AddChunk(new Chunk(new ChunkPos(1, 0)));

        world.SetBlock(new WorldPos(15, 3, 0), stone);
        world.SetBlock(new WorldPos(16, 3, 0), stone);

        Assert.Equal(stone, world.GetChunk(new ChunkPos(0, 0))!.Get(15, 3, 0));
        Assert.Equal(stone, world.GetChunk(new ChunkPos(1, 0))!.Get(0, 3, 0));
        Assert.Equal(stone, world.GetBlock(new WorldPos(15, 3, 0)));
        Assert.Equal(stone, world.GetBlock(new WorldPos(16, 3, 0)));
        Assert.Equal((ushort)0, world.GetChunk(new ChunkPos(0, 0))!.Get(0, 3, 0));
    }

    [Fact]
    public void CoordinateEdge_WorldSixteen_WithOnlyChunkZeroLoaded_GetReturnsAirAndSetThrows()
    {
        var (world, stone) = NewWorld();
        world.AddChunk(new Chunk(new ChunkPos(0, 0)));

        Assert.Equal((ushort)0, world.GetBlock(new WorldPos(16, 3, 0)));
        Assert.Throws<InvalidOperationException>(() => world.SetBlock(new WorldPos(16, 3, 0), stone));
    }
}
