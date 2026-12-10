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
}
