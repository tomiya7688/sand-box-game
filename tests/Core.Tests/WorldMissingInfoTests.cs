using SandBox.Core;
using Xunit;

namespace Core.Tests;

// world.json が無いが chunk のファイルがある場合は、チャンクを消さず、「戻して」の案内を出す
public class WorldMissingInfoTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "missing-info-" + Guid.NewGuid().ToString("N"));
    private string WorldJson => Path.Combine(_dir, "world.json");
    private string ChunkFile => Path.Combine(_dir, "chunk_0_0.sbch");
    private static readonly byte[] Original = { 9, 8, 7, 6 };

    public WorldMissingInfoTests() => Directory.CreateDirectory(_dir);

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    [Fact]
    public void MissingWorldJson_WithChunkFile_KeepsChunk_AndSaysRestore()
    {
        File.WriteAllBytes(ChunkFile, Original);
        Assert.False(File.Exists(WorldJson));

        var load = WorldInfoStore.Load(WorldJson);

        Assert.True(File.Exists(ChunkFile));
        Assert.Equal(Original, File.ReadAllBytes(ChunkFile));
        Assert.Equal(WorldInfoLoadStatus.Unreadable, load.Status);
        Assert.NotNull(load.ChunkSaveRefusedReason);
        Assert.Contains("戻して", load.ChunkSaveRefusedReason);
    }
}
