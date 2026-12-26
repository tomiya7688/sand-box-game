using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #244: mod の変更で形が向き無し（HasFacing = false）になったあとの保存で、
// 捨てた向きが次の保存で消えてはならない。形が向き有りに戻ったときに向きが残っているはず。
public class SaveDirectionModChangeRegressionTests
{
    private const string BlockName = "test:stairs";

    private static BlockShape Shape(bool hasFacing) =>
        new BlockShape("stairs", hasFacing, new Box(new Vec3(0, 0, 0), new Vec3(1, 1, 1)), Array.Empty<ShapeArm>());

    private static ushort RegisterStairs(BlockRegistry reg, BlockShape shape) =>
        reg.Register(new BlockDefinition(BlockName, false, new Color32(130, 110, 80), BlockName,
            Shape: shape, Movable: false));

    [Fact]
    public void Facing_SurvivesModChangeToShapeWithoutFacing_ThenSaveAgain()
    {
        // 1. 向きを持つ形のブロックを East で保存する
        var regFacing = new BlockRegistry();
        var stairsId = RegisterStairs(regFacing, Shape(hasFacing: true));
        var chunk = new Chunk(new ChunkPos(0, 0));
        chunk.Set(1, 1, 1, stairsId);
        chunk.SetFacing(1, 1, 1, Facing.East);
        var ser = new ChunkSerializer();
        var saved = ser.Serialize(chunk, regFacing);

        // 2. mod の変更で形が向き無しになった状態で読み込み、1 回編集して保存する
        var regNoFacing = new BlockRegistry();
        var noFacingId = RegisterStairs(regNoFacing, Shape(hasFacing: false));
        Assert.Equal(stairsId, noFacingId);
        var loaded = ser.Deserialize(saved, new ChunkPos(0, 0), regNoFacing);
        Assert.False(loaded.Corrupt);
        Assert.NotNull(loaded.Chunk);
        loaded.Chunk!.Set(2, 1, 2, stairsId); // 編集（別の位置に同じ形を置く）
        var resaved = ser.Serialize(loaded.Chunk, regNoFacing);

        // 3. 形が向き有りに戻った状態で再読込すると、向きは East のまま残っているはず
        var reloaded = ser.Deserialize(resaved, new ChunkPos(0, 0), regFacing);
        Assert.False(reloaded.Corrupt);
        Assert.NotNull(reloaded.Chunk);
        Assert.Equal(Facing.East, reloaded.Chunk!.GetFacing(1, 1, 1));
    }
}
