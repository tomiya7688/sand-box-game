using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class WorldInfoTests
{
    private static string TempPath() => Path.Combine(Path.GetTempPath(), "sbtest_" + Guid.NewGuid() + ".json");

    [Fact]
    public void WorldInfo_RoundTrip()
    {
        var path = TempPath();
        try
        {
            WorldInfoStore.Save(path, new WorldInfo(42, 1, 2, 3, 100));
            var loaded = WorldInfoStore.Load(path);
            Assert.Equal(new WorldInfo(42, 1, 2, 3, 100), loaded);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void WorldInfo_BrokenJson_ReturnsNullAndKeepsFile()
    {
        var path = TempPath();
        try
        {
            File.WriteAllText(path, "{ broken");
            Assert.Null(WorldInfoStore.Load(path));
            Assert.True(File.Exists(path));
            Assert.Equal("{ broken", File.ReadAllText(path));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void WorldInfo_MissingFile_ReturnsNull()
    {
        Assert.Null(WorldInfoStore.Load(TempPath()));
    }

    [Fact]
    public void SaveDirtyChunks_ClearsFlagOnlyOnSuccess()
    {
        var dir = Path.Combine(Path.GetTempPath(), "sbtest_" + Guid.NewGuid());
        try
        {
            var reg = new BlockRegistry();
            var world = new World(reg);
            var bad = new Chunk(new ChunkPos(0, 0));
            var good = new Chunk(new ChunkPos(1, 0));
            world.AddChunk(bad);
            world.AddChunk(good);
            var manager = new ChunkManager(world, new FlatTerrainGenerator(reg, 8), 1);

            // chunk_0_0 の保存だけ失敗させる
            var save = new WorldSaveService(dir, s =>
            {
                if (((FileStream)s).Name.Contains("chunk_0_0")) throw new IOException("injected");
            });

            var failed = manager.SaveDirtyChunks(save, reg);

            Assert.Equal(new[] { new ChunkPos(0, 0) }, failed);
            Assert.True(bad.SaveDirty);
            Assert.False(good.SaveDirty);
            Assert.True(File.Exists(Path.Combine(dir, "chunk_1_0.sbch")));
            Assert.False(File.Exists(Path.Combine(dir, "chunk_0_0.sbch")));
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }

    [Fact]
    public void SaveDirtyChunks_RespectsMaxChunks()
    {
        var dir = Path.Combine(Path.GetTempPath(), "sbtest_" + Guid.NewGuid());
        try
        {
            var reg = new BlockRegistry();
            var world = new World(reg);
            for (int i = 0; i < 3; i++) world.AddChunk(new Chunk(new ChunkPos(i, 0)));
            var manager = new ChunkManager(world, new FlatTerrainGenerator(reg, 8), 1);

            var failed = manager.SaveDirtyChunks(new WorldSaveService(dir), reg, maxChunks: 2);

            Assert.Empty(failed);
            Assert.Equal(1, world.LoadedChunks.Count(c => c.SaveDirty));
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }
}
