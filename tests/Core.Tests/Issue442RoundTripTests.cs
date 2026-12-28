using System.Text.Json;
using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #442: 非 null の Inventory と GeneratorFingerprint を保存して読み直すと、両方とも残る。
public class Issue442RoundTripTests
{
    private static string TempPath() => Path.Combine(Path.GetTempPath(), "sbtest_" + Guid.NewGuid() + ".json");

    [Fact]
    public void Save_ThenLoad_KeepsNonNullInventoryAndGeneratorFingerprint()
    {
        var path = TempPath();
        try
        {
            var inventory = new Dictionary<string, int> { ["stone"] = 3, ["wood"] = 7 };
            const string fingerprint = "0123456789abcdef";
            var info = new WorldInfo(5, 1, 2, 3, 10, Inventory: inventory, GeneratorFingerprint: fingerprint);

            Assert.True(WorldInfoStore.Save(path, info).Ok);
            var loaded = WorldInfoStore.Load(path).Info;

            Assert.NotNull(loaded);
            Assert.NotNull(loaded!.Inventory);
            Assert.Equal(3, loaded.Inventory!["stone"]);
            Assert.Equal(7, loaded.Inventory!["wood"]);
            Assert.Equal(fingerprint, loaded.GeneratorFingerprint);
        }
        finally { File.Delete(path); }
    }
}
