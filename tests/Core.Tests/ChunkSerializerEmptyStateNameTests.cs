using System.IO.Compression;
using System.Text;
using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #445: 動きの状態の名前が長さ 0 なら、破損として拒否する。
public class ChunkSerializerEmptyStateNameTests
{
    [Fact]
    public void ZeroLengthStateName_IsCorruptOnLoad()
    {
        var reg = new BlockRegistry();
        var chunk = new Chunk(new ChunkPos(0, 0));
        chunk.BehaviorStates[0] = new BlockBehaviorState("a", 0, false, 0);

        var ser = new ChunkSerializer();
        var result = ser.Deserialize(EmptyStateName(ser.Serialize(chunk, reg)), new ChunkPos(0, 0), reg);

        Assert.True(result.Corrupt);
    }

    // 保存データの末尾（版 4）は「ticks（4 バイト）・pending（1 バイト）・signal（1 バイト）・看板の文字の長さ（1 バイト、0）・向きの件数（4 バイト、0）」。
    // 状態名 "a" が 1 件で向きが無いので、名前の長さは末尾から 13 バイト目、名前は 12 バイト目。
    private static byte[] EmptyStateName(byte[] data)
    {
        int headerLen;
        using (var ms = new MemoryStream(data))
        using (var r = new BinaryReader(ms, Encoding.UTF8, leaveOpen: true))
        {
            r.ReadBytes(4);
            r.ReadByte();
            r.ReadInt32();
            r.ReadInt32();
            int names = r.ReadInt32();
            for (int k = 0; k < names; k++) r.ReadString();
            headerLen = (int)ms.Position;
        }

        byte[] body;
        using (var src = new MemoryStream(data, headerLen, data.Length - headerLen))
        using (var gz = new GZipStream(src, CompressionMode.Decompress))
        using (var outMs = new MemoryStream())
        {
            gz.CopyTo(outMs);
            body = outMs.ToArray();
        }
        int at = body.Length - 13;
        Assert.Equal(new byte[] { 1, (byte)'a' }, body[at..(at + 2)]); // 前提: 位置が合っている
        body = [.. body[..at], 0, .. body[(at + 2)..]];

        using var comp = new MemoryStream();
        using (var gz = new GZipStream(comp, CompressionLevel.Optimal, leaveOpen: true))
            gz.Write(body);

        var result = new byte[headerLen + comp.Length];
        Array.Copy(data, result, headerLen);
        Array.Copy(comp.ToArray(), 0, result, headerLen, comp.Length);
        return result;
    }
}
