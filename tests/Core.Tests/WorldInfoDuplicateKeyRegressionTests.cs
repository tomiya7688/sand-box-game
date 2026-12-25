using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #102: world.json に同じキーが 2 つあれば、後勝ちで黙って読まず読めないものとして扱う
// （mod JSON・行動定義 JSON と同じ扱い）。
public class WorldInfoDuplicateKeyRegressionTests
{
    private static string TempPath() => Path.Combine(Path.GetTempPath(), "sbtest_" + Guid.NewGuid() + ".json");

    [Fact]
    public void WorldInfo_DuplicateSeedKey_IsUnreadable_AndNotLoadedWithLastValue()
    {
        var path = TempPath();
        string original = "{\"Seed\":1,\"Seed\":2,\"PlayerX\":0,\"PlayerY\":0,\"PlayerZ\":0,\"TickCount\":0}";
        try
        {
            File.WriteAllText(path, original);
            var r = WorldInfoStore.Load(path);
            Assert.Equal(WorldInfoLoadStatus.Unreadable, r.Status);
            Assert.Null(r.Info);
            Assert.NotNull(r.Error);
            Assert.Contains("重複", r.Error);
        }
        finally { File.Delete(path); }
    }
}
