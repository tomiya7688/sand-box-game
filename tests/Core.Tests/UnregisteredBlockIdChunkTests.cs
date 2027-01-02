using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #65: 未登録のブロック ID（mod を外した後など）を含むチャンクの現在の挙動を固定する。
// 挙動を変える修正が入ったら、ここのテストが落ちて気づけるようにする。
public class UnregisteredBlockIdChunkTests
{
    private static readonly ChunkPos Pos = new(1, -1);

    [Fact]
    public void RegisteredId_RoundTrips_SameIdInEveryCell()
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("base:stone", true, default));
        var chunk = new Chunk(Pos);
        chunk.Set(0, 0, 0, stone);
        chunk.Set(Chunk.SizeXZ - 1, Chunk.Height - 1, Chunk.SizeXZ - 1, stone);

        var ser = new ChunkSerializer();
        var result = ser.Deserialize(ser.Serialize(chunk, reg), Pos, reg);

        Assert.False(result.Corrupt);
        Assert.NotNull(result.Chunk);
        Assert.Equal(stone, result.Chunk!.Get(0, 0, 0));
        Assert.Equal(stone, result.Chunk.Get(Chunk.SizeXZ - 1, Chunk.Height - 1, Chunk.SizeXZ - 1));
        Assert.Equal(0, result.Chunk.Get(1, 0, 0));
    }

    // 現在の挙動: 保存時に ChunkSerializer.Serialize が ArgumentOutOfRangeException を投げる（ChunkSerializer.cs:46）。
    // 黙って air として書かれないことも、ここで同時に固定する。
    [Fact]
    public void UnregisteredId_CurrentBehaviour_SerializeThrowsArgumentOutOfRange()
    {
        var reg = new BlockRegistry(); // 登録済みは air（ID 0）だけ
        var chunk = new Chunk(Pos);
        chunk.Set(3, 4, 5, 5); // ID 5 は誰も登録していない

        var ex = Assert.Throws<ArgumentOutOfRangeException>(() => new ChunkSerializer().Serialize(chunk, reg));

        Assert.Equal("chunk", ex.ParamName);
        Assert.Contains("未登録のブロック ID です: 5", ex.Message);
    }

    // 現在の挙動: 読み込み時に未登録の名前は Air（ID 0）として読み込まれ、警告が 1 件出る（ChunkSerializer.cs:213-229）。
    // 例外にはならず、元の名前は Chunk.UnknownNames に残る。
    [Fact]
    public void UnregisteredId_CurrentBehaviour_LoadByUnknownName_LoadsAsAirWithWarning()
    {
        var writer = new BlockRegistry();
        var missing = writer.Register(new BlockDefinition("t:missing", true, default));
        var chunk = new Chunk(Pos);
        chunk.Set(2, 3, 4, missing);
        var bytes = new ChunkSerializer().Serialize(chunk, writer);

        var readerWithoutMod = new BlockRegistry(); // t:missing を知らない
        var result = new ChunkSerializer().Deserialize(bytes, Pos, readerWithoutMod);

        Assert.False(result.Corrupt);
        Assert.NotNull(result.Chunk);
        Assert.Equal(0, result.Chunk!.Get(2, 3, 4));
        Assert.Single(result.Warnings);
        Assert.Contains("t:missing", result.Warnings[0]);
        Assert.Equal("t:missing", result.Chunk.UnknownNames[(3 * Chunk.SizeXZ + 4) * Chunk.SizeXZ + 2]);
    }

    // 「黙って air になっていない」ことの確認: 未登録の名前で読んだチャンクを、元の mod がある状態で保存し直すと
    // 元の ID が戻る（データは捨てられていない）。
    [Fact]
    public void UnregisteredId_CurrentBehaviour_ResaveKeepsOriginalName_NotSilentAir()
    {
        var writer = new BlockRegistry();
        var missing = writer.Register(new BlockDefinition("t:missing", true, default));
        var chunk = new Chunk(Pos);
        chunk.Set(2, 3, 4, missing);
        var first = new ChunkSerializer().Serialize(chunk, writer);

        var readerWithoutMod = new BlockRegistry();
        var loaded = new ChunkSerializer().Deserialize(first, Pos, readerWithoutMod).Chunk!;
        var resaved = new ChunkSerializer().Serialize(loaded, readerWithoutMod);

        var back = new ChunkSerializer().Deserialize(resaved, Pos, writer);
        Assert.False(back.Corrupt);
        Assert.Equal(missing, back.Chunk!.Get(2, 3, 4));
        Assert.Empty(back.Warnings);
    }
}
