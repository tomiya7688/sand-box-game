using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class StorageTests
{
    [Fact]
    public void RoundTrip_PreservesBlocks()
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("base:stone", true, default));
        var chunk = new Chunk(new ChunkPos(1, -1));
        chunk.Set(3, 20, 7, stone);

        var ser = new ChunkSerializer();
        var result = ser.Deserialize(ser.Serialize(chunk, reg), new ChunkPos(1, -1), reg);
        Assert.False(result.Corrupt);
        Assert.Equal(stone, result.Chunk!.Get(3, 20, 7));
    }

    [Fact]
    public void TruncatedFile_IsReportedAsCorrupt_NotThrown()
    {
        var reg = new BlockRegistry();
        var ser = new ChunkSerializer();
        var bytes = ser.Serialize(new Chunk(new ChunkPos(0, 0)), reg);
        var result = ser.Deserialize(bytes[..10], new ChunkPos(0, 0), reg);
        Assert.True(result.Corrupt);
        Assert.Null(result.Chunk);
    }

    [Fact]
    public void UnknownBlockName_LoadsAsAirWithWarning()
    {
        // 保存時は "mod:gone" を使い、読込時の登録には含めない
        var saveReg = new BlockRegistry();
        var gone = saveReg.Register(new BlockDefinition("mod:gone", true, default));
        var chunk = new Chunk(new ChunkPos(0, 0));
        chunk.Set(0, 0, 0, gone);
        var ser = new ChunkSerializer();
        var bytes = ser.Serialize(chunk, saveReg);

        var loadReg = new BlockRegistry();
        var result = ser.Deserialize(bytes, new ChunkPos(0, 0), loadReg);
        Assert.False(result.Corrupt);
        Assert.Equal((ushort)0, result.Chunk!.Get(0, 0, 0));
        Assert.Single(result.Warnings);
    }

    [Fact]
    public void SaveChunk_FailureMidWrite_KeepsPreviousFile()
    {
        var dir = Path.Combine(Path.GetTempPath(), "sbtest-" + Guid.NewGuid().ToString("N"));
        try
        {
            var reg = new BlockRegistry();
            var stone = reg.Register(new BlockDefinition("base:stone", true, default));
            var pos = new ChunkPos(2, 3);
            var chunk = new Chunk(pos);
            chunk.Set(1, 1, 1, stone);

            // 1 回目は正常に保存する
            new WorldSaveService(dir).SaveChunk(chunk, reg);
            var path = Directory.GetFiles(dir).Single();
            var before = File.ReadAllBytes(path);

            // 2 回目は内容を変え、一時ファイルへの書込途中で失敗させる
            chunk.Set(5, 5, 5, stone);
            var failing = new WorldSaveService(dir, _ => throw new IOException("injected"));
            Assert.Throws<IOException>(() => failing.SaveChunk(chunk, reg));

            Assert.Equal(before, File.ReadAllBytes(path));
            Assert.Empty(Directory.GetFiles(dir, "*.tmp"));
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void BehaviorState_SurvivesRoundTrip()
    {
        var reg = new BlockRegistry();
        var ser = new ChunkSerializer();
        var chunk = new Chunk(new ChunkPos(1, 1));
        chunk.SetBehaviorState(2, 10, 2, new BlockBehaviorState("opening", 7, true, 9));
        var result = ser.Deserialize(ser.Serialize(chunk, reg), new ChunkPos(1, 1), reg);
        Assert.False(result.Corrupt);
        var s = result.Chunk!.GetBehaviorState(2, 10, 2)!.Value;
        Assert.Equal("opening", s.CurrentState);
        Assert.Equal(7, s.TicksInState);
        Assert.True(s.InteractPending);
        Assert.Equal(9, s.ReceivedSignal);
        Assert.False(result.Chunk.SaveDirty);
    }

    [Fact]
    public void Version1File_StillLoads()
    {
        // バージョン 1 形式（動きの状態なし）のバイト列を手で組み立てて読む
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("base:stone", true, default));
        var bytes = BuildVersion1(new ChunkPos(4, -2), "base:stone", 3, 20, 7);
        var result = new ChunkSerializer().Deserialize(bytes, new ChunkPos(4, -2), reg);
        Assert.False(result.Corrupt);
        Assert.Equal(stone, result.Chunk!.Get(3, 20, 7));
        Assert.Equal((ushort)0, result.Chunk.Get(0, 0, 0));
        Assert.Empty(result.Chunk.BehaviorStates);
    }

    [Fact]
    public void TruncatedVersion2File_IsReportedAsCorrupt_NotThrown()
    {
        var reg = new BlockRegistry();
        var ser = new ChunkSerializer();
        var chunk = new Chunk(new ChunkPos(0, 0));
        chunk.SetBehaviorState(1, 1, 1, new BlockBehaviorState("opening", 3, false, 0));
        var bytes = ser.Serialize(chunk, reg);
        foreach (var cut in new[] { bytes.Length - 12, bytes.Length - 20, bytes.Length / 2, 40 })
        {
            var result = ser.Deserialize(bytes[..cut], new ChunkPos(0, 0), reg);
            Assert.True(result.Corrupt);
            Assert.Null(result.Chunk);
        }
    }

    [Fact]
    public void SetBehaviorState_MarksChunkSaveDirty()
    {
        var chunk = new Chunk(new ChunkPos(0, 0));
        Assert.False(chunk.SaveDirty);
        chunk.SetBehaviorState(0, 0, 0, new BlockBehaviorState("closed", 0, false, 0));
        Assert.True(chunk.SaveDirty);
    }

    private static byte[] BuildVersion1(ChunkPos pos, string blockName, int x, int y, int z)
    {
        using var ms = new MemoryStream();
        using (var w = new System.IO.BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            w.Write("SBCH"u8.ToArray());
            w.Write((byte)1);
            w.Write(pos.CX);
            w.Write(pos.CZ);
            w.Write(2);
            w.Write("base:air");
            w.Write(blockName);
        }
        using (var gz = new System.IO.Compression.GZipStream(ms, System.IO.Compression.CompressionLevel.Optimal, leaveOpen: true))
        using (var w = new System.IO.BinaryWriter(gz))
        {
            int target = (y * Chunk.SizeXZ + z) * Chunk.SizeXZ + x;
            for (int i = 0; i < Chunk.SizeXZ * Chunk.Height * Chunk.SizeXZ; i++)
                w.Write((ushort)(i == target ? 1 : 0));
        }
        return ms.ToArray();
    }
}
