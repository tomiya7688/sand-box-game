using System.IO.Compression;
using System.Text;
using SandBox.Core;
using Xunit;

namespace Core.Tests;

// 動きの状態の TicksInState が負の値なら、破損として拒否する（保存側は負の値を書かない）。
public class ChunkSerializerNegativeTicksTests
{
    [Fact]
    public void NegativeTicksInState_IsCorruptOnLoad()
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("t:stone", true, default));
        var chunk = new Chunk(new ChunkPos(0, 0));
        chunk.Set(0, 0, 0, stone);
        chunk.BehaviorStates[0] = new BlockBehaviorState("idle", 0, false, 0);

        var ser = new ChunkSerializer();
        var bytes = PatchTicks(ser.Serialize(chunk, reg), -1);
        var result = ser.Deserialize(bytes, new ChunkPos(0, 0), reg);

        Assert.True(result.Corrupt);
    }

    // 保存データの末尾は「ticks（4 バイト）・pending（1 バイト）・signal（1 バイト）・向きの件数（4 バイト、0）」。
    // 動きの状態が 1 件で向きが無いので、ticks は末尾から 10 バイト目から 4 バイトの位置。
    private static byte[] PatchTicks(byte[] data, int value)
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
        Assert.Equal(0, BitConverter.ToInt32(body, body.Length - 10)); // 前提: 位置が合っている（ticks は 0）
        BitConverter.GetBytes(value).CopyTo(body, body.Length - 10);

        using var comp = new MemoryStream();
        using (var gz = new GZipStream(comp, CompressionLevel.Optimal, leaveOpen: true))
            gz.Write(body);

        var result = new byte[headerLen + comp.Length];
        Array.Copy(data, result, headerLen);
        Array.Copy(comp.ToArray(), 0, result, headerLen, comp.Length);
        return result;
    }
}
