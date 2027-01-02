using System.IO.Compression;
using SandBox.Core;
using Xunit;

namespace Core.Tests;

// 保存・読み込みの境界の不具合を再現する（既存テストに無い入力だけ）。
public class SaveBugHuntTests
{
    private const int BlockCount = Chunk.SizeXZ * Chunk.Height * Chunk.SizeXZ;

    // 辞書に未登録のブロック名があるが、どのセルも使っていない場合、Air として読み込んだものは無い。
    // それなのに「Air として読み込みました」という警告が出る（誤った警告）。
    [Fact]
    public void UnusedUnknownDictionaryName_DoesNotWarnAsLoadedAsAir()
    {
        var reg = new BlockRegistry();
        var raw = BuildV3(new ChunkPos(0, 0), new[] { "base:air", "test:gone" });
        var result = new ChunkSerializer().Deserialize(raw, new ChunkPos(0, 0), reg);
        Assert.False(result.Corrupt);
        Assert.Empty(result.Warnings);
    }

    // 形式: "SBCH", version(3), CX, CZ, 名前の件数, 名前..., gzip( ushort[BlockCount] 全て 0, 動きの状態の件数 0, 向きの件数 0 )
    private static byte[] BuildV3(ChunkPos pos, string[] names)
    {
        using var ms = new MemoryStream();
        using (var w = new BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            w.Write("SBCH"u8.ToArray());
            w.Write((byte)3);
            w.Write(pos.CX);
            w.Write(pos.CZ);
            w.Write(names.Length);
            foreach (var n in names) w.Write(n);
        }
        using (var gz = new GZipStream(ms, CompressionLevel.Optimal, leaveOpen: true))
        using (var w = new BinaryWriter(gz))
        {
            for (int i = 0; i < BlockCount; i++) w.Write((ushort)0);
            w.Write(0);
            w.Write(0);
        }
        return ms.ToArray();
    }
}
