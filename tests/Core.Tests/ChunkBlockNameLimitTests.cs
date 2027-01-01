using System.Text;
using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #273: ブロック名の辞書にも、状態名と同じように長さの上限を置く。
public class ChunkBlockNameLimitTests
{
    private const int Max = 1024;

    private static (Chunk, BlockRegistry) ChunkOf(string name)
    {
        var reg = new BlockRegistry();
        var id = reg.Register(new BlockDefinition(name, true, default));
        var chunk = new Chunk(new ChunkPos(0, 0));
        chunk.Set(0, 0, 0, id);
        return (chunk, reg);
    }

    private static string NameOfBytes(int length) => "base:" + new string('a', length - 5);

    [Fact]
    public void NameAtLimit_RoundTrips()
    {
        var (chunk, reg) = ChunkOf(NameOfBytes(Max));
        var serializer = new ChunkSerializer();

        var result = serializer.Deserialize(serializer.Serialize(chunk, reg), chunk.Pos, reg);

        Assert.False(result.Corrupt);
    }

    [Fact]
    public void NameOverLimit_IsNotWritten()
    {
        var (chunk, reg) = ChunkOf(NameOfBytes(Max + 1));

        Assert.Throws<ChunkNotSavableException>(() => new ChunkSerializer().Serialize(chunk, reg));
    }

    // 長さぶんのバイトがファイルにあっても、上限を超える名前は読まない
    [Fact]
    public void NameOverLimitInFile_IsCorrupt()
    {
        var (chunk, reg) = ChunkOf("base:x");
        var bytes = new ChunkSerializer().Serialize(chunk, reg);
        // 固定部 13 バイト + 個数 4 バイトの後が、最初の名前の長さ（この 1 件だけ）
        const int nameStart = 17;
        Assert.Equal(6, bytes[nameStart]);
        using var ms = new MemoryStream();
        using (var w = new BinaryWriter(ms, Encoding.UTF8, leaveOpen: true))
        {
            w.Write(bytes, 0, nameStart);
            w.Write(NameOfBytes(Max + 1));
            w.Write(bytes, nameStart + 7, bytes.Length - nameStart - 7);
        }

        var result = new ChunkSerializer().Deserialize(ms.ToArray(), chunk.Pos, reg);

        Assert.True(result.Corrupt);
    }
}
