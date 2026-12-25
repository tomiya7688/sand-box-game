using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #443: チャンクの辞書にある名前が不正な UTF-8 のとき、BinaryReader.ReadString は U+FFFD に置き換えて
// 黙って読んでしまう。置き換えた名前で再保存されると元の名前が失われるため、破損として扱う（Corrupt）。
public class ChunkInvalidUtf8NameTests
{
    private const string Name = "test:bad";

    [Fact]
    public void Deserialize_NameWithInvalidUtf8Bytes_ReportsCorrupt_NotSilentlyReplaced()
    {
        var saveReg = new BlockRegistry();
        var shape = new BlockShape("piston", true, new Box(new Vec3(0, 0, 0), new Vec3(1, 1, 1)), Array.Empty<ShapeArm>());
        ushort id = saveReg.Register(new BlockDefinition(Name, false, new Color32(130, 110, 80), Name,
            Shape: shape, Movable: false));
        var chunk = new Chunk(new ChunkPos(0, 0));
        chunk.Set(1, 2, 3, id);
        var data = new ChunkSerializer().Serialize(chunk, saveReg);

        // 辞書の名前（非圧縮のヘッダ部分）の 1 バイトを、不正な UTF-8 のバイト 0xFF に置き換える（長さは変わらない）
        var nameBytes = System.Text.Encoding.ASCII.GetBytes(Name);
        int offset = FindSubsequence(data, nameBytes);
        Assert.True(offset >= 0, "保存データに辞書の名前が見つからない");
        data[offset + "test:".Length] = 0xFF;

        var result = new ChunkSerializer().Deserialize(data, new ChunkPos(0, 0), new BlockRegistry());

        Assert.True(result.Corrupt, "不正な UTF-8 の名前は U+FFFD に置き換えず、破損として報告すること");
    }

    private static int FindSubsequence(byte[] haystack, byte[] needle)
    {
        for (int i = 0; i + needle.Length <= haystack.Length; i++)
        {
            if (haystack.AsSpan(i, needle.Length).SequenceEqual(needle)) return i;
        }
        return -1;
    }
}
