using SandBox.Core;
using Xunit;

namespace Core.Tests;

// 添字の境界の内側（BlockCount - 1、向きは有効な最大）が、保存と読み込みの両方で Corrupt にならないことを確かめる。
public class ChunkSerializerBoundaryTests
{
    private const int BlockCount = Chunk.SizeXZ * Chunk.Height * Chunk.SizeXZ;

    // 添字 BlockCount - 1 の座標（最後の y・z・x）。Index = (y * SizeXZ + lz) * SizeXZ + lx
    private const int LastLx = Chunk.SizeXZ - 1;
    private const int LastY = Chunk.Height - 1;
    private const int LastLz = Chunk.SizeXZ - 1;

    [Fact]
    public void BoundaryIndex_BehaviorState_RoundTripsWithoutCorrupt()
    {
        var reg = new BlockRegistry();
        var chunk = new Chunk(new ChunkPos(0, 0));
        var state = new BlockBehaviorState("idle", 5, true, 7);
        chunk.BehaviorStates[BlockCount - 1] = state;

        var ser = new ChunkSerializer();
        var data = ser.Serialize(chunk, reg);
        var result = ser.Deserialize(data, new ChunkPos(0, 0), reg);

        Assert.False(result.Corrupt);
        Assert.NotNull(result.Chunk);
        Assert.True(result.Chunk!.BehaviorStates.TryGetValue(BlockCount - 1, out var loaded));
        // Issue #441: 保留の操作は読み込みで消す（操作者は保存しないため）
        Assert.Equal(state with { InteractPending = false }, loaded);
    }

    [Fact]
    public void BoundaryIndex_Facing_RoundTripsWithoutCorrupt()
    {
        var reg = new BlockRegistry();
        // 向きを保存するには Shape.HasFacing が要る
        var facingShape = new BlockShape("piston", true, new Box(new Vec3(0, 0, 0), new Vec3(1, 1, 1)), Array.Empty<ShapeArm>());
        var facingId = reg.Register(new BlockDefinition("test:facing", false, new Color32(130, 110, 80), "test:facing",
            Shape: facingShape, Movable: false));

        var chunk = new Chunk(new ChunkPos(0, 0));
        chunk.Set(LastLx, LastY, LastLz, facingId);
        var maxFacing = Enum.GetValues<Facing>().Max();
        chunk.SetFacing(LastLx, LastY, LastLz, maxFacing);

        var ser = new ChunkSerializer();
        var data = ser.Serialize(chunk, reg);
        var result = ser.Deserialize(data, new ChunkPos(0, 0), reg);

        Assert.False(result.Corrupt);
        Assert.NotNull(result.Chunk);
        Assert.True(result.Chunk!.Facings.TryGetValue(BlockCount - 1, out var loadedFacing));
        Assert.Equal(maxFacing, loadedFacing);
    }
}
