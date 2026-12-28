using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #406: 入れ子のオブジェクト（Inventory）の重複キーは後勝ちで読まず、読めないものとして拒否する（#102）。
// 入力 "Inventory":{"stone":5,"stone":1} は、読込が成功し保存で {"stone":1} に欠けていた。
public class NestedDuplicateKeyIsRejectedNotLastWinsTests
{
    private static string TempPath() => Path.Combine(Path.GetTempPath(), "sbtest_" + Guid.NewGuid() + ".json");

    [Fact]
    public void NestedDuplicateKey_IsRejectedNotLastWins()
    {
        var path = TempPath();
        string original = "{\"Seed\":1,\"PlayerX\":0,\"PlayerY\":0,\"PlayerZ\":0,\"TickCount\":0,\"Inventory\":{\"stone\":5,\"stone\":1}}";
        try
        {
            File.WriteAllText(path, original);
            var r = WorldInfoStore.Load(path);
            Assert.Equal(WorldInfoLoadStatus.Unreadable, r.Status);
            Assert.Null(r.Info);
            Assert.NotNull(r.Error);
            Assert.Contains("stone", r.Error);
            Assert.Equal(original, File.ReadAllText(path));
        }
        finally { File.Delete(path); }
    }
}
