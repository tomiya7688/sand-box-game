using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #142 項目 3: 破損チャンクの退避ファイル（.corrupt-…）の書込みが途中で IOException になると、
// 書きかけの退避ファイルが残っていた。正式なファイルは無事でも、ゴミが残るので消す。
public class CorruptBackupWriteFailureTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "corrupt_backup_fail_142_" + Guid.NewGuid().ToString("N"));

    public CorruptBackupWriteFailureTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
    }

    [Fact]
    public void FailedBackupWrite_LeavesNoPartialCorruptFile_AndKeepsOriginal()
    {
        var reg = new BlockRegistry();
        reg.Register(new BlockDefinition("base:stone", true, new Color32(128, 128, 128)));
        var pos = new ChunkPos(0, 0);
        var path = Path.Combine(_dir, "chunk_0_0.sbch");
        var garbage = new byte[] { 1, 2, 3, 4, 5 };
        File.WriteAllBytes(path, garbage);

        // 退避ファイルへの書込みだけ途中で失敗させる（書込みフックは退避ファイルの書込みでだけ投げる）
        var failing = new WorldSaveService(_dir, s =>
        {
            if (s is FileStream f && f.Name.Contains(".corrupt-", StringComparison.Ordinal))
                throw new IOException("容量不足（テスト）");
        });
        // 破損ファイルを読む（上書き時の退避に使うバイト列を覚える）
        Assert.True(failing.LoadChunk(pos, reg).Corrupt);

        var chunk = new Chunk(pos);
        chunk.Set(1, 1, 1, reg.IdOf("base:stone"));
        Assert.Throws<IOException>(() => failing.SaveChunk(chunk, reg));

        // 正式なファイルは元のまま、書きかけの退避ファイルは残らない
        Assert.Equal(garbage, File.ReadAllBytes(path));
        Assert.Empty(Directory.GetFiles(_dir, "*.corrupt-*"));
    }
}
