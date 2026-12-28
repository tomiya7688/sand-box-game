using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>
/// Issue #517: ProtectFloor 有効時、同じバッチ内の移動で床の石が押し出されないことを確かめる。
/// 床の判定は、バッチの途中（模擬した状態）で行う。
/// </summary>
public class MoveBlocksFloorBatchTests
{
    private static readonly Color32 Gray = new(128, 128, 128);

    [Fact]
    public void MoveBlocks_BatchEmptiesFloorCellFilledEarlier_ThrowsAndChangesNothing()
    {
        var registry = new BlockRegistry();
        ushort stone = registry.Register(new BlockDefinition("test:stone", true, Gray));
        var world = new World(registry);
        world.AddChunk(new Chunk(new ChunkPos(0, 0)));
        world.ProtectFloor = true;

        var above = new WorldPos(0, 1, 0);
        var floor = new WorldPos(0, 0, 0);
        var higher = new WorldPos(0, 2, 0);
        world.SetBlock(above, stone);

        // 1 手目で床の空きマスに石が入り、2 手目でその床の石を動かす。
        // 2 手目は模擬した状態では床の固定マスなので、拒否される（何も変わらない）。
        Assert.Throws<InvalidOperationException>(() =>
            world.MoveBlocks(new List<(WorldPos From, WorldPos To)> { (above, floor), (floor, higher) }));

        Assert.Equal(stone, world.GetBlock(above));
        Assert.Equal(0, world.GetBlock(floor));
        Assert.Equal(0, world.GetBlock(higher));
    }
}
