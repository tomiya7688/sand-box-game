using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #406: 入れ子のオブジェクト（Inventory など）の重複キーも、ルートと同じく読めないものとして扱う（#102）。
// 後勝ちで個数を黙って捨てると、保存時に欠けた状態で上書きされるため。
public class WorldInfoNestedDuplicateKeyTests
{
    private static string TempPath() => Path.Combine(Path.GetTempPath(), "sbtest_" + Guid.NewGuid() + ".json");

    [Fact]
    public void WorldInfo_DuplicateInventoryKey_IsUnreadable()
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
            Assert.Contains("重複", r.Error);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void WorldInfo_NestedObjectWithUniqueKeys_LoadsOk()
    {
        var path = TempPath();
        string original = "{\"Seed\":1,\"PlayerX\":0,\"PlayerY\":0,\"PlayerZ\":0,\"TickCount\":0,\"Inventory\":{\"base:stone_item\":5,\"base:dirt_item\":1}}";
        try
        {
            File.WriteAllText(path, original);
            var r = WorldInfoStore.Load(path);
            Assert.Equal(WorldInfoLoadStatus.Ok, r.Status);
            Assert.NotNull(r.Info);
            Assert.NotNull(r.Info!.Inventory);
            Assert.Equal(5, r.Info.Inventory!["base:stone_item"]);
            Assert.Equal(1, r.Info.Inventory!["base:dirt_item"]);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void WorldInfo_LoneSurrogateInSibling_DoesNotHideNestedDuplicate()
    {
        var path = TempPath();
        string original = "{\"Seed\":1,\"PlayerX\":0,\"PlayerY\":0,\"PlayerZ\":0,\"TickCount\":0,\"X\":{\"\\uD800\":1},\"Y\":{\"a\":1,\"a\":2}}";
        try
        {
            File.WriteAllText(path, original);
            var r = WorldInfoStore.Load(path);
            Assert.Equal(WorldInfoLoadStatus.Unreadable, r.Status);
            Assert.Null(r.Info);
            Assert.Contains("重複", r.Error);
            Assert.Equal(original, File.ReadAllText(path));
        }
        finally { File.Delete(path); }
    }
}
