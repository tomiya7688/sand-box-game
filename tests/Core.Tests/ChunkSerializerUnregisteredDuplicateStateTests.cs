using System.Text;
using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #142: 未登録の ID のセルで捨てられた動きの状態も、重複判定に含める。
// 登録済みの位置の重複は破損（Corrupt）として扱うので、未登録の位置の重複も同じく破損とする。
public class ChunkSerializerUnregisteredDuplicateStateTests
{
    [Fact]
    public void DuplicateStateAtUnregisteredCell_IsCorruptOnLoad()
    {
        var reg = new BlockRegistry(); // "t:missing" は未登録
        var pos = new ChunkPos(0, 0);
        // 辞書: 0 = base:air、1 = t:missing（未登録）。セル 0 だけ辞書 1 を使う。
        var bytes = BuildVersion2(pos, new[] { "base:air", "t:missing" }, cell0Index: 1, w => WriteStates(w, 2));

        var result = new ChunkSerializer().Deserialize(bytes, pos, reg);

        Assert.True(result.Corrupt);
        Assert.Null(result.Chunk);
    }

    // 対照: 未登録のセルに動きの状態が 1 件だけなら、捨てても破損ではない（テストが常に破損になっていないことを確かめる）
    [Fact]
    public void SingleStateAtUnregisteredCell_IsDroppedWithoutCorrupt()
    {
        var reg = new BlockRegistry();
        var pos = new ChunkPos(0, 0);
        var bytes = BuildVersion2(pos, new[] { "base:air", "t:missing" }, cell0Index: 1, w => WriteStates(w, 1));

        var result = new ChunkSerializer().Deserialize(bytes, pos, reg);

        Assert.False(result.Corrupt);
    }

    // 同じ添字の動きの状態を count 件書く（状態の節、向きの節は無いバージョン 2）
    private static void WriteStates(BinaryWriter w, int count)
    {
        w.Write(count);
        for (int k = 0; k < count; k++)
        {
            w.Write(0);          // 添字
            w.Write("idle");     // 状態名（長さ付き文字列）
            w.Write(0);          // TicksInState
            w.Write((byte)0);    // InteractPending
            w.Write((byte)0);    // ReceivedSignal
        }
    }

    private static byte[] BuildVersion2(ChunkPos pos, string[] names, ushort cell0Index, Action<BinaryWriter> writeStates)
    {
        using var ms = new MemoryStream();
        using (var w = new BinaryWriter(ms, Encoding.UTF8, leaveOpen: true))
        {
            w.Write("SBCH"u8.ToArray());
            w.Write((byte)2);
            w.Write(pos.CX);
            w.Write(pos.CZ);
            w.Write(names.Length);
            foreach (var n in names) w.Write(n);
        }
        using (var gz = new System.IO.Compression.GZipStream(ms, System.IO.Compression.CompressionLevel.Optimal, leaveOpen: true))
        using (var w = new BinaryWriter(gz))
        {
            for (int i = 0; i < Chunk.SizeXZ * Chunk.Height * Chunk.SizeXZ; i++)
                w.Write(i == 0 ? cell0Index : (ushort)0);
            writeStates(w);
        }
        return ms.ToArray();
    }
}
