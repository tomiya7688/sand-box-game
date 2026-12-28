using System.IO.Compression;
using System.Text;
using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #73 項目 3: 動きの状態の InteractPending の位置に 0 と 1 以外の値があれば、破損として拒否する。
public class ChunkSerializerPendingByteTests
{
    [Fact]
    public void PendingByteOtherThanZeroOrOne_IsCorruptOnLoad()
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("t:stone", true, default));
        var chunk = new Chunk(new ChunkPos(0, 0));
        chunk.Set(0, 0, 0, stone);
        chunk.BehaviorStates[0] = new BlockBehaviorState("idle", 0, true, 0);

        var ser = new ChunkSerializer();
        var bytes = PatchPendingByte(ser.Serialize(chunk, reg), 2);
        var result = ser.Deserialize(bytes, new ChunkPos(0, 0), reg);

        Assert.True(result.Corrupt);
    }

    // 保存データの末尾（版 4）は「pending（1 バイト）・signal（1 バイト）・看板の文字の長さ（1 バイト、0）・向きの件数（4 バイト、0）」。
    // 向きは無いので pending は末尾から 7 バイト目。
    private static byte[] PatchPendingByte(byte[] data, byte value)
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
        Assert.Equal(1, body[^7]); // 前提: 位置が合っている（この状態は pending = true。保存は 1 で書く。#456）
        body[^7] = value;

        using var comp = new MemoryStream();
        using (var gz = new GZipStream(comp, CompressionLevel.Optimal, leaveOpen: true))
            gz.Write(body);

        var result = new byte[headerLen + comp.Length];
        Array.Copy(data, result, headerLen);
        Array.Copy(comp.ToArray(), 0, result, headerLen, comp.Length);
        return result;
    }
}
