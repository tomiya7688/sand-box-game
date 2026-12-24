using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class SaveCommitMoveFailTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "sbmove_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
    }

    [Fact]
    public void SaveChunk_CorruptFile_CommitMoveFails_KeepsFileAtCanonicalPath()
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("base:stone", true, default));
        var pos = new ChunkPos(3, 4);
        Directory.CreateDirectory(_dir);
        var canonical = Path.Combine(_dir, "chunk_3_4.sbch");
        var tmp = canonical + ".tmp";
        var corruptBytes = new byte[] { 0x01, 0x02, 0x03, 0x04, 0x05 };
        File.WriteAllBytes(canonical, corruptBytes);

        // 書込後・移動前の一時ファイルを、移動できない状態（ディレクトリ）に差し替える
        var armed = false;
        var save = new WorldSaveService(_dir, s =>
        {
            if (!armed) return;
            var tmpPath = ((FileStream)s).Name;
            File.Delete(tmpPath);
            Directory.CreateDirectory(tmpPath);
        });

        // 破損として読み、保存時に退避対象として記録させる
        var loaded = save.LoadChunk(pos, reg);
        Assert.True(loaded.Corrupt);

        var chunk = new Chunk(pos);
        chunk.Set(1, 1, 1, stone);
        armed = true;
        Assert.ThrowsAny<Exception>(() => save.SaveChunk(chunk, reg));

        // 移動が失敗したら、正式な名前のファイルは元の破損バイト列のまま残るはず
        Assert.True(File.Exists(canonical), "正式な名前のファイルが消えている（退避後に移動が失敗した）");
        Assert.Equal(corruptBytes, File.ReadAllBytes(canonical));
    }
}
