using System.IO.Compression;
using SandBox.Core;
using Xunit;

namespace Core.Tests;

// 保存形式の境界で見つかった不具合の再現テスト。期待: 破損として拒否するか、例外なく安全に読む（値を黙って変えない）。
public class SaveFormatBoundaryProbeTests
{
    [Fact]
    public void ChunkStateName_WithInvalidUtf8Bytes_ReportsCorrupt_NotSilentlyReplaced()
    {
        var reg = new BlockRegistry();
        var chunk = new Chunk(new ChunkPos(0, 0));
        chunk.BehaviorStates[5] = new BlockBehaviorState("ab", 0, false, 0);
        var data = new ChunkSerializer().Serialize(chunk, reg);

        // 基準: 手を加えない場合は読めること
        Assert.False(new ChunkSerializer().Deserialize(data, new ChunkPos(0, 0), new BlockRegistry()).Corrupt);

        // 動きの状態の名前は gzip の中にあるので、展開して "ab" の 'a' を不正な UTF-8 の 0xFF に置き換え、再圧縮する
        int headerEnd = HeaderEnd(data);
        var body = Decompress(data, headerEnd);
        int off = IndexOf(body, 0x61, 0x62);
        Assert.True(off >= 0, "状態名のバイト列が見つからない");
        body[off] = 0xFF;
        var patched = Recompress(data, headerEnd, body);

        var result = new ChunkSerializer().Deserialize(patched, new ChunkPos(0, 0), new BlockRegistry());

        Assert.True(result.Corrupt, "不正な UTF-8 の状態名は U+FFFD に置き換えず、破損として報告すること");
    }

    [Fact]
    public void WorldInfoSave_GeneratorFingerprintWithLoneSurrogate_FailsWithoutThrowing()
    {
        var dir = Path.Combine(Path.GetTempPath(), "sbprobe-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var path = Path.Combine(dir, "world.json");
            var info = new WorldInfo(1, 0, 0, 0, 0, Generator: "flat", GeneratorFingerprint: "\uD800");

            var result = WorldInfoStore.Save(path, info);

            // 書けないなら失敗として返し、ファイルを作らない。成功として書くなら、読み直しても同じ値であること（黙って U+FFFD に変えない）
            if (result.Ok)
                Assert.Equal("\uD800", WorldInfoStore.Load(path).Info?.GeneratorFingerprint);
            else
                Assert.False(File.Exists(path), "失敗したら world.json を作らないこと");
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void WorldInfoSave_InventoryKeyWithLoneSurrogate_FailsWithoutThrowing()
    {
        var dir = Path.Combine(Path.GetTempPath(), "sbprobe-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var path = Path.Combine(dir, "world.json");
            var inventory = new Dictionary<string, int> { ["\uD800"] = 1 };
            var info = new WorldInfo(1, 0, 0, 0, 0, Generator: "flat", Inventory: inventory);

            var result = WorldInfoStore.Save(path, info);

            // 書けないなら失敗として返し、ファイルを作らない。成功として書くなら、読み直しても同じキーであること（黙って U+FFFD に変えない）
            if (result.Ok)
                Assert.True(WorldInfoStore.Load(path).Info?.Inventory?.ContainsKey("\uD800"), "インベントリのキーが黙って別の文字に変わっている");
            else
                Assert.False(File.Exists(path), "失敗したら world.json を作らないこと");
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void ChunkWithBytesAfterGzipBody_IsRejectedAsCorrupt()
    {
        var reg = new BlockRegistry();
        var data = new ChunkSerializer().Serialize(new Chunk(new ChunkPos(0, 0)), reg);
        Assert.False(new ChunkSerializer().Deserialize(data, new ChunkPos(0, 0), new BlockRegistry()).Corrupt);

        var extra = data.Concat(new byte[] { 0x00, 0x01, 0x02, 0x03 }).ToArray();

        var result = new ChunkSerializer().Deserialize(extra, new ChunkPos(0, 0), new BlockRegistry());

        Assert.True(result.Corrupt, "gzip の後ろに余計なバイトが続くファイルは破損とみなすこと");
    }

    // 固定部（マジック 4 + 版 1 + CX 4 + CZ 4）の後の辞書の節の終わり位置。辞書は 7 ビット長の文字列の並び。
    private static int HeaderEnd(byte[] d)
    {
        int p = 4 + 1 + 4 + 4;
        int count = BitConverter.ToInt32(d, p);
        p += 4;
        for (int i = 0; i < count; i++)
        {
            int len = 0, shift = 0;
            byte b;
            do { b = d[p++]; len |= (b & 0x7F) << shift; shift += 7; } while ((b & 0x80) != 0);
            p += len;
        }
        return p;
    }

    private static byte[] Decompress(byte[] data, int offset)
    {
        using var ms = new MemoryStream(data, offset, data.Length - offset);
        using var gz = new GZipStream(ms, CompressionMode.Decompress);
        using var outMs = new MemoryStream();
        gz.CopyTo(outMs);
        return outMs.ToArray();
    }

    private static byte[] Recompress(byte[] data, int headerEnd, byte[] body)
    {
        using var outMs = new MemoryStream();
        outMs.Write(data, 0, headerEnd);
        using (var gz = new GZipStream(outMs, CompressionLevel.Optimal, leaveOpen: true))
        {
            gz.Write(body, 0, body.Length);
        }
        return outMs.ToArray();
    }

    private static int IndexOf(byte[] haystack, byte a, byte b)
    {
        for (int i = 0; i + 1 < haystack.Length; i++)
        {
            if (haystack[i] == a && haystack[i + 1] == b) return i;
        }
        return -1;
    }
}
