using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #244: 向きを持つ形のブロックの向きが、読み込み・編集・保存・再読み込みを通して残ることを確かめる。
// 形が向き無しに変わった場合（mod の変更）は、このテストでは扱わない。
public class SaveDirectionRegressionTests
{
    private const string BlockName = "test:stairs";

    private static BlockShape FacingShape() =>
        new BlockShape("stairs", true, new Box(new Vec3(0, 0, 0), new Vec3(1, 1, 1)), Array.Empty<ShapeArm>());

    private static ushort RegisterStairs(BlockRegistry reg, BlockShape shape) =>
        reg.Register(new BlockDefinition(BlockName, false, new Color32(130, 110, 80), BlockName,
            Shape: shape, Movable: false));

    [Fact]
    public void Facing_SurvivesSaveLoadEditSaveLoad_WhenShapeHasFacing()
    {
        // 1. 向きを持つ形のブロックを East で保存する
        var regFacing = new BlockRegistry();
        var stairsId = RegisterStairs(regFacing, FacingShape());
        var chunk = new Chunk(new ChunkPos(0, 0));
        chunk.Set(1, 1, 1, stairsId);
        chunk.SetFacing(1, 1, 1, Facing.East);
        var ser = new ChunkSerializer();
        var saved = ser.Serialize(chunk, regFacing);

        // 2. 別のレジストリ（同じ向きを持つ形）で読み込み、1 回編集して保存する
        var regSecond = new BlockRegistry();
        var secondId = RegisterStairs(regSecond, FacingShape());
        Assert.Equal(stairsId, secondId);
        var loaded = ser.Deserialize(saved, new ChunkPos(0, 0), regSecond);
        Assert.False(loaded.Corrupt);
        Assert.NotNull(loaded.Chunk);
        loaded.Chunk!.Set(2, 1, 2, stairsId); // 編集（別の位置に同じ形を置く）
        var resaved = ser.Serialize(loaded.Chunk, regSecond);

        // 3. 再読み込みすると、向きは East のまま残っているはず
        var reloaded = ser.Deserialize(resaved, new ChunkPos(0, 0), regFacing);
        Assert.False(reloaded.Corrupt);
        Assert.NotNull(reloaded.Chunk);
        Assert.Equal(Facing.East, reloaded.Chunk!.GetFacing(1, 1, 1));
    }
}
