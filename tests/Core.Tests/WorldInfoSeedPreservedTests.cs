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

    [Fact]
    public void Unreadable_WithBackup_DoesNotAllowWritingWorldInfo_SoOriginalSeedIsNotReplaced()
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
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Fact]
    public void Unreadable_WithoutBackup_DoesNotAllowWritingWorldInfo()
    {
        var dir = TempDir();
        try
        {
            var path = Path.Combine(dir, "world.json");
            File.WriteAllText(path, "{\"Seed\": 1.5, \"PlayerX\": 0, \"PlayerY\": 0, \"PlayerZ\": 0, \"TickCount\": 0}");

            var r = WorldInfoStore.Load(path);

            Assert.Equal(WorldInfoLoadStatus.Unreadable, r.Status);
            Assert.False(r.MayWriteWorldInfo);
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
            Assert.Equal(987654321L, r.Info!.Seed);
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Fact]
    public void Missing_AllowsWritingWorldInfo()
    {
        var dir = TempDir();
        try
        {
            var r = WorldInfoStore.Load(Path.Combine(dir, "world.json"));

            Assert.Equal(WorldInfoLoadStatus.Missing, r.Status);
            Assert.True(r.MayWriteWorldInfo);
        }
        finally { Directory.Delete(dir, recursive: true); }
    }
}
