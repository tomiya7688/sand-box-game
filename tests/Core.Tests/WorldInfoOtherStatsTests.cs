using System.Text.Json;
using SandBox.Core;
using Xunit;

namespace Core.Tests;

// 保存される数値は、登録された数値すべて。体力と空腹は従来の Health / Hunger の欄に、それ以外は ID をキーにして書く。
public class WorldInfoOtherStatsTests
{
    private static string TempPath() => Path.Combine(Path.GetTempPath(), "sbwos_" + Guid.NewGuid() + ".json");

    [Fact]
    public void OtherStats_AreWrittenUnderTheirIdAndLoadedBack()
    {
        var path = TempPath();
        try
        {
            var info = new WorldInfo(42, 1, 2, 3, 100, Health: 15, Hunger: 9, OtherStats: new Dictionary<string, int> { ["oxygen"] = 7 });
            Assert.True(WorldInfoStore.Save(path, info).Ok);

            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            Assert.Equal(15, doc.RootElement.GetProperty("Health").GetInt32());
            Assert.Equal(9, doc.RootElement.GetProperty("Hunger").GetInt32());
            Assert.Equal(7, doc.RootElement.GetProperty("oxygen").GetInt32());

            var loaded = WorldInfoStore.Load(path);
            Assert.Equal(WorldInfoLoadStatus.Ok, loaded.Status);
            Assert.Equal(7, loaded.Info!.OtherStats!["oxygen"]);
            var saved = WorldInfo.SavedStats(loaded.Info);
            Assert.Equal(15, saved!["health"]);
            Assert.Equal(9, saved["hunger"]);
            Assert.Equal(7, saved["oxygen"]);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void OtherStats_ResaveReplacesTheValueWithoutDuplicatingTheKey()
    {
        var path = TempPath();
        try
        {
            Assert.True(WorldInfoStore.Save(path, new WorldInfo(42, 1, 2, 3, 100, OtherStats: new Dictionary<string, int> { ["oxygen"] = 7 })).Ok);

            Assert.True(WorldInfoStore.Save(path, new WorldInfo(42, 1, 2, 3, 100, OtherStats: new Dictionary<string, int> { ["oxygen"] = 8 })).Ok);

            var loaded = WorldInfoStore.Load(path);
            Assert.Equal(WorldInfoLoadStatus.Ok, loaded.Status);
            Assert.Equal(8, loaded.Info!.OtherStats!["oxygen"]);
            Assert.Equal(1, File.ReadAllText(path).Split("\"oxygen\"").Length - 1);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void OldSaveWithOnlyHealthAndHunger_LoadsWithoutOtherStats()
    {
        var path = TempPath();
        try
        {
            File.WriteAllText(path, "{\"Seed\":42,\"PlayerX\":1,\"PlayerY\":2,\"PlayerZ\":3,\"TickCount\":100,\"Health\":12,\"Hunger\":4}");

            var loaded = WorldInfoStore.Load(path);

            Assert.Equal(WorldInfoLoadStatus.Ok, loaded.Status);
            Assert.Null(loaded.Info!.OtherStats);
            var saved = WorldInfo.SavedStats(loaded.Info);
            Assert.Equal(12, saved!["health"]);
            Assert.Equal(4, saved["hunger"]);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }
}
