using SandBox.Core;
using Xunit;

namespace Core.Tests;

// #160: 読めない world.json を退避したあと、既定の Seed で world.json を書き直して元の Seed を消さない
public class WorldInfoSeedPreservedTests
{
    private static string TempDir()
    {
        var dir = Path.Combine(Path.GetTempPath(), "sbtest_" + Guid.NewGuid());
        Directory.CreateDirectory(dir);
        return dir;
    }

    // Main が定期保存で呼ぶ入口。既定の Seed を持つ情報で、チャンクの失敗なしで呼ぶ
    private static WorldInfoSaveResult? SaveDefaultSeed(string path, WorldInfoLoadStatus status)
        => WorldInfoStore.SaveIfAllowed(path, status, new WorldInfo(12345L, 8, 20, 8, 100),
            new AutosaveResult(Array.Empty<ChunkPos>(), Array.Empty<ChunkPos>(), null, Array.Empty<string>()), 0);

    [Fact]
    public void Unreadable_WithBackup_SaveIfAllowed_DoesNotCreateWorldJson_AndBackupKeepsOriginalSeed()
    {
        var dir = TempDir();
        try
        {
            var path = Path.Combine(dir, "world.json");
            File.WriteAllText(path, "{\"Seed\": 999,");

            var r = WorldInfoStore.Load(path);

            Assert.Equal(WorldInfoLoadStatus.Unreadable, r.Status);
            Assert.NotNull(r.BackupPath);
            Assert.False(r.MayWriteWorldInfo);
            Assert.False(WorldInfoStore.MayWriteAfterLoad(r.Status));
            var saved = SaveDefaultSeed(path, r.Status);

            // 退避で消えた world.json は作り直されず、退避先に元の Seed が残っている
            Assert.False(File.Exists(path));
            Assert.Null(saved);
            Assert.Contains("\"Seed\": 999", File.ReadAllText(r.BackupPath!));
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Fact]
    public void Unreadable_WithoutBackup_SaveIfAllowed_LeavesWorldJsonBytesUnchanged()
    {
        var dir = TempDir();
        try
        {
            var path = Path.Combine(dir, "world.json");
            File.WriteAllText(path, "{\"Seed\": 1.5, \"PlayerX\": 0, \"PlayerY\": 0, \"PlayerZ\": 0, \"TickCount\": 0}");

            var r = WorldInfoStore.Load(path);

            Assert.Equal(WorldInfoLoadStatus.Unreadable, r.Status);
            Assert.False(r.MayWriteWorldInfo);
            Assert.False(WorldInfoStore.MayWriteAfterLoad(r.Status));
            var before = File.ReadAllBytes(path);

            var saved = SaveDefaultSeed(path, r.Status);

            Assert.Equal(before, File.ReadAllBytes(path));
            Assert.Null(saved);
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Fact]
    public void Ok_AllowsWritingWorldInfo_AndSeedRoundTrips()
    {
        var dir = TempDir();
        try
        {
            var path = Path.Combine(dir, "world.json");
            WorldInfoStore.Save(path, new WorldInfo(987654321L, 1, 2, 3, 50));

            var r = WorldInfoStore.Load(path);

            Assert.Equal(WorldInfoLoadStatus.Ok, r.Status);
            Assert.True(r.MayWriteWorldInfo);
            Assert.True(WorldInfoStore.MayWriteAfterLoad(r.Status));
            Assert.Equal(987654321L, r.Info!.Seed);

            // 拒否される場合は、同じファイルに触れない
            var before = File.ReadAllBytes(path);
            Assert.Null(SaveDefaultSeed(path, WorldInfoLoadStatus.Unreadable));
            Assert.Equal(before, File.ReadAllBytes(path));

            Assert.True(SaveDefaultSeed(path, r.Status)!.Ok);
            Assert.Equal(12345L, WorldInfoStore.Load(path).Info!.Seed);
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Fact]
    public void Missing_AllowsWritingWorldInfo()
    {
        var dir = TempDir();
        try
        {
            var path = Path.Combine(dir, "world.json");
            var r = WorldInfoStore.Load(path);

            Assert.Equal(WorldInfoLoadStatus.Missing, r.Status);
            Assert.True(r.MayWriteWorldInfo);
            Assert.True(WorldInfoStore.MayWriteAfterLoad(r.Status));
            Assert.True(SaveDefaultSeed(path, r.Status)!.Ok);

            // 拒否される場合は、同じファイルに触れない
            var before = File.ReadAllBytes(path);
            Assert.Null(SaveDefaultSeed(path, WorldInfoLoadStatus.Unreadable));
            Assert.Equal(before, File.ReadAllBytes(path));
        }
        finally { Directory.Delete(dir, recursive: true); }
    }
}
