using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #148: Seed / TickCount が long の範囲外・指数表記のとき、元の値を失わず既定値で上書きしないこと
public class WorldInfoSeedRangeTests
{
    private static string TempPath() => Path.Combine(Path.GetTempPath(), "sbtest_" + Guid.NewGuid() + ".json");

    [Fact]
    public void WorldInfo_SeedAboveLongMax_IsUnreadable_AndOriginalFileIsLeftInPlace()
    {
        // long の最大値 + 1（指数表記ではなく桁のまま）。黙って別の値や既定の Seed にしない
        var path = TempPath();
        string original = "{\"Seed\":9223372036854775808,\"PlayerX\":0,\"PlayerY\":0,\"PlayerZ\":0,\"TickCount\":0}";
        try
        {
            File.WriteAllText(path, original);
            var r = WorldInfoStore.Load(path);
            Assert.Equal(WorldInfoLoadStatus.Unreadable, r.Status);
            Assert.Null(r.Info);
            Assert.Null(r.BackupPath);
            Assert.Equal(original, File.ReadAllText(path));
            Assert.NotNull(r.Error);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void WorldInfo_SeedAtLongMax_LoadsExactValue()
    {
        // 境界値（long の最大値そのもの）は読める
        var path = TempPath();
        string original = "{\"Seed\":9223372036854775807,\"PlayerX\":0,\"PlayerY\":0,\"PlayerZ\":0,\"TickCount\":0}";
        try
        {
            File.WriteAllText(path, original);
            var r = WorldInfoStore.Load(path);
            Assert.Equal(WorldInfoLoadStatus.Ok, r.Status);
            Assert.NotNull(r.Info);
            Assert.Equal(long.MaxValue, r.Info!.Seed);
            Assert.Equal(original, File.ReadAllText(path));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void WorldInfo_TickCountIntegerValuedDecimal_LoadsAsInteger()
    {
        // Issue #148 の再現入力 "TickCount":2.0 は整数値なので 2 として読める
        var path = TempPath();
        string original = "{\"Seed\":12345,\"PlayerX\":0,\"PlayerY\":0,\"PlayerZ\":0,\"TickCount\":2.0}";
        try
        {
            File.WriteAllText(path, original);
            var r = WorldInfoStore.Load(path);
            Assert.Equal(WorldInfoLoadStatus.Ok, r.Status);
            Assert.NotNull(r.Info);
            Assert.Equal(12345L, r.Info!.Seed);
            Assert.Equal(2L, r.Info!.TickCount);
        }
        finally { File.Delete(path); }
    }
}
