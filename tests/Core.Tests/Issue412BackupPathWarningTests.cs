using System.IO;
using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #412: 破損チャンクを上書きするとき、退避先のパスが警告に入る。
public class Issue412BackupPathWarningTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "sb412_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
    }

    [Fact]
    public void SaveOverCorruptChunk_WarningContainsBackupPath()
    {
        var reg = new BlockRegistry();
        var pos = new ChunkPos(0, 0);
        var save = new WorldSaveService(_dir);
        Directory.CreateDirectory(_dir);
        File.WriteAllBytes(save.FilePathOf(pos), new byte[] { 1, 2, 3 });
        Assert.True(save.LoadChunk(pos, reg).Corrupt);

        var warnings = save.SaveChunk(new Chunk(pos), reg);

        var backup = Assert.Single(Directory.GetFiles(_dir, "*.corrupt-*"));
        Assert.Contains(warnings, w => w.Contains(backup));
    }
}
