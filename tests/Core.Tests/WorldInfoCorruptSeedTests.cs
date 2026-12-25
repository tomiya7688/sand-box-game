using SandBox.Core;
using Xunit;

namespace Core.Tests;

// #160: 壊れた world.json を退避したあとの再起動で、「無い」とみなして別の Seed で作り直さない
public class WorldInfoCorruptSeedTests
{
    [Fact]
    public void Load_AfterCorruptFileWasBackedUp_StaysUnreadable_UntilBackupIsDeleted()
    {
        var dir = Path.Combine(Path.GetTempPath(), "sbtest_" + Guid.NewGuid());
        Directory.CreateDirectory(dir);
        try
        {
            var path = Path.Combine(dir, "world.json");
            File.WriteAllText(path, "{\"Seed\": 999,");
            var first = WorldInfoStore.Load(path);
            Assert.NotNull(first.BackupPath);

            var second = WorldInfoStore.Load(path);

            Assert.Equal(WorldInfoLoadStatus.Unreadable, second.Status);
            Assert.False(second.MayWriteWorldInfo);
            Assert.Contains(first.BackupPath!, second.Error);
            Assert.False(File.Exists(path));
            Assert.Equal("{\"Seed\": 999,", File.ReadAllText(first.BackupPath!));

            File.Delete(first.BackupPath!);
            Assert.Equal(WorldInfoLoadStatus.Missing, WorldInfoStore.Load(path).Status);
        }
        finally { Directory.Delete(dir, recursive: true); }
    }
}
