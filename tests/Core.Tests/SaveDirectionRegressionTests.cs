using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #244: 向きを持つ形のブロックの向きが、HasFacing の無い形で読み込んで編集・保存したあとに
// 失われ、再読込で North に戻ることを再現する（修正は未実施。この時点では失敗するのが正しい）。
public class SaveDirectionRegressionTests
{
    private const string BlockName = "test:stairs";

    private static BlockShape FacingShape() =>
        new BlockShape("stairs", true, new Box(new Vec3(0, 0, 0), new Vec3(1, 1, 1)), Array.Empty<ShapeArm>());

    private static BlockShape PlainShape() =>
        new BlockShape("stairs", false, new Box(new Vec3(0, 0, 0), new Vec3(1, 1, 1)), Array.Empty<ShapeArm>());

    private static ushort RegisterStairs(BlockRegistry reg, BlockShape shape) =>
        reg.Register(new BlockDefinition(BlockName, false, new Color32(130, 110, 80), BlockName,
            Shape: shape, Movable: false));

    [Fact]
    public void Facing_SurvivesSaveLoadEditSaveLoad_WhenShapeTemporarilyHasNoFacing()
    {
        // 1. 向きを持つ形のブロックを East で保存する
        var regFacing = new BlockRegistry();
        var stairsId = RegisterStairs(regFacing, FacingShape());
        var chunk = new Chunk(new ChunkPos(0, 0));
        chunk.Set(1, 1, 1, stairsId);
        chunk.SetFacing(1, 1, 1, Facing.East);
        var ser = new ChunkSerializer();
        var saved = ser.Serialize(chunk, regFacing);

        // 2. mod の変更で同じ形が HasFacing の無い形になった状態で読み込み、1 回編集して保存する
        var regPlain = new BlockRegistry();
        var plainId = RegisterStairs(regPlain, PlainShape());
        Assert.Equal(stairsId, plainId);
        var loaded = ser.Deserialize(saved, new ChunkPos(0, 0), regPlain);
        Assert.False(loaded.Corrupt);
        Assert.NotNull(loaded.Chunk);
        loaded.Chunk!.Set(2, 1, 2, stairsId); // 編集（別の位置に同じ形を置く）
        var resaved = ser.Serialize(loaded.Chunk, regPlain);

        // 3. 形が向きを持つ状態に戻して再読込すると、向きは East のまま残っているはず
        var reloaded = ser.Deserialize(resaved, new ChunkPos(0, 0), regFacing);
        Assert.False(reloaded.Corrupt);
        Assert.NotNull(reloaded.Chunk);
        Assert.Equal(Facing.East, reloaded.Chunk!.GetFacing(1, 1, 1));
    }
}
