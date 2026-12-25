using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #148: Seed が指数表記・小数のとき、元の値を失って既定の Seed に置き換わらないこと
public class WorldInfoSeedNumberTests
{
    private static string TempPath() => Path.Combine(Path.GetTempPath(), "sbtest_" + Guid.NewGuid() + ".json");

    [Fact]
    public void WorldInfo_SeedExponentForm_LoadsAsIntegerValue_AndFileIsNotRewritten()
    {
        var path = TempPath();
        string original = "{\"Seed\":1e3,\"PlayerX\":0,\"PlayerY\":0,\"PlayerZ\":0,\"TickCount\":0}";
        try
        {
            File.WriteAllText(path, original);
            var r = WorldInfoStore.Load(path);
            Assert.Equal(WorldInfoLoadStatus.Ok, r.Status);
            Assert.NotNull(r.Info);
            Assert.Equal(1000L, r.Info!.Seed);
            Assert.Equal(original, File.ReadAllText(path));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void WorldInfo_SeedNonInteger_IsUnreadable_AndOriginalFileIsLeftInPlace()
    {
        var path = TempPath();
        string original = "{\"Seed\":1.5,\"PlayerX\":0,\"PlayerY\":0,\"PlayerZ\":0,\"TickCount\":0}";
        try
        {
            File.WriteAllText(path, original);
            var r = WorldInfoStore.Load(path);
            Assert.Equal(WorldInfoLoadStatus.Unreadable, r.Status);
            Assert.Null(r.Info);
            // 退避（移動）もしないので、元のファイルはそのまま残り、既定値で上書きされない
            Assert.Null(r.BackupPath);
            Assert.Equal(original, File.ReadAllText(path));
            Assert.NotNull(r.Error);
        }
        finally { File.Delete(path); }
    }
}
