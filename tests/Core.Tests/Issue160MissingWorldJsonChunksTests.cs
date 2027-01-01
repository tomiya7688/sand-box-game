using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #160 の 2 つ目の再現: world.json が無く、チャンクのファイルだけが残っているとき、
// 既定の Seed 12345 で新しい world.json を書いて元の Seed を失わないこと（#396 の Unreadable 扱い）。
public class Issue160MissingWorldJsonChunksTests
{
    private static string TempDir()
    {
        var dir = Path.Combine(Path.GetTempPath(), "sbtest_" + Guid.NewGuid());
        Directory.CreateDirectory(dir);
        return dir;
    }

    [Fact]
    public void MissingWorldJson_WithChunkFiles_IsUnreadable_AndNothingIsWritten()
    {
        var dir = TempDir();
        try
        {
            var path = Path.Combine(dir, "world.json");
            File.WriteAllBytes(Path.Combine(dir, "chunk_0_0.sbch"), new byte[] { 1, 2, 3 });

            var r = WorldInfoStore.Load(path);
            Assert.Equal(WorldInfoLoadStatus.Unreadable, r.Status);
            Assert.False(WorldInfoStore.MayWriteAfterLoad(r.Status));

            var saved = WorldInfoStore.SaveIfAllowed(path, r.Status, new WorldInfo(12345L, 8, 20, 8, 0),
                new AutosaveResult(Array.Empty<ChunkPos>(), Array.Empty<ChunkPos>(), null, Array.Empty<string>()), 0);

            Assert.Null(saved);
            Assert.False(File.Exists(path));
        }
        finally { Directory.Delete(dir, recursive: true); }
    }
}
