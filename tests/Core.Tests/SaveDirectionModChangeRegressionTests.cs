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

        // 3. 形が向き有りに戻った状態で再読み込みすると、向きは East のまま残っているはず
        var reloaded = ser.Deserialize(resaved, new ChunkPos(0, 0), regFacing);
        Assert.False(reloaded.Corrupt);
        Assert.NotNull(reloaded.Chunk);
        Assert.Equal(Facing.East, reloaded.Chunk!.GetFacing(1, 1, 1));
    }

    [Fact]
    public void GetFacing_IsNull_ForShapeWithoutFacing_AfterSaveLoad_AndMoveCanBeUndone()
    {
        var regFacing = new BlockRegistry();
        var stairsId = RegisterStairs(regFacing, Shape(hasFacing: true));
        var chunk = new Chunk(new ChunkPos(0, 0));
        chunk.Set(1, 1, 1, stairsId);
        chunk.SetFacing(1, 1, 1, Facing.East);
        var ser = new ChunkSerializer();
        var saved = ser.Serialize(chunk, regFacing);

        var regNoFacing = new BlockRegistry();
        RegisterStairs(regNoFacing, Shape(hasFacing: false));
        var loaded = ser.Deserialize(saved, new ChunkPos(0, 0), regNoFacing).Chunk!;
        var world = new World(regNoFacing);
        world.AddChunk(loaded);
        var from = new WorldPos(1, 1, 1);
        var to = new WorldPos(2, 1, 1);

        Assert.Null(world.GetFacing(from));
        Assert.Equal(Facing.East, loaded.GetFacing(1, 1, 1)); // 保存用の向きは残る

        // 向きを残したまま動かしても、取り消しは拒否されない
        var journal = new UndoJournal();
        world.Journal = journal;
        journal.BeginUnit("move");
        world.MoveBlocks(new[] { (from, to) });
        journal.EndUnit();
        Assert.Null(world.GetFacing(to));
        Assert.Equal(Facing.East, loaded.GetFacing(2, 1, 1));
        Assert.Equal(UndoStatus.Undone, journal.Undo(world).Status);
        Assert.Equal(stairsId, world.GetBlock(from));
    }

    [Fact]
    public void StoredFacing_SurvivesBreakThenUndo_ForShapeWithoutFacing_ThenSaveAgain()
    {
        // 向きを持つ形で East を保存し、向き無しの形で読み込む
        var regFacing = new BlockRegistry();
        var stairsId = RegisterStairs(regFacing, Shape(hasFacing: true));
        var chunk = new Chunk(new ChunkPos(0, 0));
        chunk.Set(1, 1, 1, stairsId);
        chunk.SetFacing(1, 1, 1, Facing.East);
        var ser = new ChunkSerializer();
        var saved = ser.Serialize(chunk, regFacing);

        var regNoFacing = new BlockRegistry();
        RegisterStairs(regNoFacing, Shape(hasFacing: false));
        var loaded = ser.Deserialize(saved, new ChunkPos(0, 0), regNoFacing).Chunk!;
        var world = new World(regNoFacing);
        world.AddChunk(loaded);
        var pos = new WorldPos(1, 1, 1);

        // 壊して（空気にして）から取り消す
        var journal = new UndoJournal();
        world.Journal = journal;
        journal.BeginUnit("break");
        world.SetBlock(pos, 0);
        journal.EndUnit();
        Assert.Equal(UndoStatus.Undone, journal.Undo(world).Status);
        Assert.Equal(stairsId, world.GetBlock(pos));

        // 取り消し後に保存し直し、向き有りの形で再読み込みすると East が残っているはず
        var resaved = ser.Serialize(loaded, regNoFacing);
        var reloaded = ser.Deserialize(resaved, new ChunkPos(0, 0), regFacing);
        Assert.False(reloaded.Corrupt);
        Assert.NotNull(reloaded.Chunk);
        Assert.Equal(Facing.East, reloaded.Chunk!.GetFacing(1, 1, 1));
    }
}
