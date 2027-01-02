using SandBox.Core;
using Xunit;

namespace Core.Tests;

// #264: 破損は Corrupt、想定外の例外（プログラムの誤り）は握りつぶさない
public class ChunkSerializerExceptionScopeTests
{
    private static readonly ChunkPos Origin = new(0, 0);

    [Fact]
    public void UnexpectedException_DuringDecoding_Propagates()
    {
        var ser = new ChunkSerializer();
        var bytes = ser.Serialize(new Chunk(Origin), new BlockRegistry());

        // registry が null だとブロック名の解決で NullReferenceException になる（ファイルは健全）
        Assert.Throws<NullReferenceException>(() => ser.Deserialize(bytes, Origin, null!));
    }

    // 切り詰めと 1 バイト化けは、どの位置でも例外にせず、読み込み失敗か成功を返す
    [Fact]
    public void TruncatedOrDamagedFile_NeverThrows()
    {
        var reg = new BlockRegistry();
        var ser = new ChunkSerializer();
        var chunk = new Chunk(Origin);
        chunk.BehaviorStates[0] = new BlockBehaviorState("idle", 1, false, 0);
        var bytes = ser.Serialize(chunk, reg);

        for (int cut = 0; cut < bytes.Length; cut++)
            ser.Deserialize(bytes[..cut], Origin, reg);

        for (int i = 0; i < bytes.Length; i++)
        foreach (byte mask in new byte[] { 0x01, 0x80, 0xFF })
        {
            var damaged = (byte[])bytes.Clone();
            damaged[i] ^= mask;
            ser.Deserialize(damaged, Origin, reg);
        }
    }

    // 名前の長さの 7 ビット整数が壊れている場合（FormatException）と負の長さ（IOException）
    [Theory]
    [InlineData(new byte[] { 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0x01 })]
    [InlineData(new byte[] { 0xFF, 0xFF, 0xFF, 0xFF, 0x0F })]
    public void BadNameLength_IsReportedAsCorrupt(byte[] length)
    {
        var ms = new MemoryStream();
        using (var w = new BinaryWriter(ms))
        {
            w.Write("SBCH"u8);
            w.Write((byte)3);
            w.Write(0);
            w.Write(0);
            w.Write(1);
            w.Write(length);
        }

        Assert.True(new ChunkSerializer().Deserialize(ms.ToArray(), Origin, new BlockRegistry()).Corrupt);
    }
}
