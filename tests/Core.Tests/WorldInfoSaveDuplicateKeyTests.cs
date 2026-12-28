using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #102 の保存側: 既存の world.json にルートの重複キーがあれば、Load は読めないものとして扱うので、
// Save も上書きせず失敗を返す（元のバイト列を残す）。
public class WorldInfoSaveDuplicateKeyTests
{
    private static string TempPath() => Path.Combine(Path.GetTempPath(), "sbtest_" + Guid.NewGuid() + ".json");

    [Fact]
    public void Save_ExistingRootDuplicateKey_RefusesAndKeepsOriginalBytes()
    {
        var path = TempPath();
        var original = "{\"Seed\":111,\"Seed\":222,\"PlayerX\":0,\"PlayerY\":0,\"PlayerZ\":0,\"TickCount\":0}";
        try
        {
            File.WriteAllText(path, original);
            var result = WorldInfoStore.Save(path, new WorldInfo(999, 1, 2, 3, 5));
            Assert.False(result.Ok);
            Assert.Contains("重複", result.Error);
            Assert.Equal(original, File.ReadAllText(path));
        }
        finally { File.Delete(path); }
    }
}
