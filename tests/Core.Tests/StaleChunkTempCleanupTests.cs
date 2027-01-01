using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #93: 保存の途中でプロセスが止まると、一意な名前の一時ファイルが残り続ける。次の起動の最初の保存で掃除する。
public class StaleChunkTempCleanupTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "sbtmp93_" + Guid.NewGuid().ToString("N"));

    public StaleChunkTempCleanupTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    private string Touch(string name)
    {
        var path = Path.Combine(_dir, name);
        File.WriteAllText(path, "x");
        return path;
    }

    [Fact]
    public void FirstSave_RemovesStaleTemporaryFilesOfAnyChunk()
    {
        var same = Touch($"chunk_0_0.sbch.{Guid.NewGuid():N}.tmp");
        var other = Touch($"chunk_-3_12.sbch.{Guid.NewGuid():N}.tmp");

        new WorldSaveService(_dir).SaveChunk(new Chunk(new ChunkPos(0, 0)), new BlockRegistry());

        Assert.False(File.Exists(same));
        Assert.False(File.Exists(other));
        Assert.True(File.Exists(Path.Combine(_dir, "chunk_0_0.sbch")));
    }

    [Fact]
    public void FirstSave_KeepsFilesThatAreNotItsTemporaryFiles()
    {
        string[] keep =
        [
            Touch("chunk_1_1.sbch"),
            Touch("chunk_1_1.sbch.corrupt-20260101000000"),
            Touch("chunk_1_1.sbch.memo.tmp"),
            Touch($"notes.{Guid.NewGuid():N}.tmp"),
        ];

        new WorldSaveService(_dir).SaveChunk(new Chunk(new ChunkPos(0, 0)), new BlockRegistry());

        Assert.All(keep, p => Assert.True(File.Exists(p), p));
    }

    [Fact]
    public void RefusedSave_DoesNotTouchTemporaryFiles()
    {
        var stale = Touch($"chunk_0_0.sbch.{Guid.NewGuid():N}.tmp");
        var save = new WorldSaveService(_dir) { SaveRefusedReason = "refused" };

        Assert.Throws<IOException>(() => save.SaveChunk(new Chunk(new ChunkPos(0, 0)), new BlockRegistry()));

        Assert.True(File.Exists(stale));
    }
}
