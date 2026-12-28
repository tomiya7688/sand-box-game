using System.Text.Json;
using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #439（個数 0 の項目が残る）と Issue #442（インベントリの null が既存の値を消す）の再現テスト。
// 直すべき動きを期待値にせず、現状の動きを書く。現状では再現しなかったため、テスト名は REPRO を含めない（_NoReproduction）。
public class InventoryRepro
{
    private const string Stone = "base:stone_item";
    private const string Known = "\"Seed\":5,\"PlayerX\":0,\"PlayerY\":0,\"PlayerZ\":0,\"TickCount\":0";

    private static string TempPath() => Path.Combine(Path.GetTempPath(), "sbtest_repro_" + Guid.NewGuid() + ".json");

    // #439: 個数 0 の項目を PlayerState のコンストラクタに渡したときの現状。
    [Fact]
    public void Issue439_ZeroCountStack_PassedToPlayerStateConstructor_CurrentBehavior_NoReproduction()
    {
        var player = new PlayerState(new WorldPos(0, 0, 0), new Dictionary<string, int> { [Stone] = 0 });

        // 現状: コンストラクタは個数 0 以下を取り除くため、Inventory に残らない（Issue #439 の再現は起きない）。
        Assert.False(player.Inventory.ContainsKey(Stone));
        Assert.Empty(player.Inventory);
    }

    // #439: 個数 0 の項目を持つ WorldInfo を保存したときの現状（保存は拒否され、ファイルは書かれない）。
    [Fact]
    public void Issue439_ZeroCountStack_WorldInfoSave_CurrentBehavior_NoReproduction()
    {
        var path = TempPath();
        try
        {
            var info = new WorldInfo(5, 1, 2, 3, 10, Inventory: new Dictionary<string, int> { [Stone] = 0 });

            var result = WorldInfoStore.Save(path, info);

            Assert.False(result.Ok);
            Assert.False(File.Exists(path));
        }
        finally { File.Delete(path); }
    }

    // #442: 既存の world.json に Inventory がある状態で、Inventory を null にして保存したときの現状。
    [Fact]
    public void Issue442_NullInventory_Save_KeepsExistingInventory_CurrentBehavior_NoReproduction()
    {
        var path = TempPath();
        try
        {
            File.WriteAllText(path, "{" + Known + ",\"Inventory\":{\"stone\":3}}");

            Assert.True(WorldInfoStore.Save(path, new WorldInfo(5, 1, 2, 3, 10)).Ok);

            // 現状: 既存の Inventory は消えず残る（Issue #442 の「消える」は再現しない）。
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            Assert.Equal("{\"stone\":3}", doc.RootElement.GetProperty("Inventory").GetRawText());
        }
        finally { File.Delete(path); }
    }

    // #442: 既存の world.json に GeneratorFingerprint がある状態で、null にして保存したときの現状。
    [Fact]
    public void Issue442_NullGeneratorFingerprint_Save_KeepsExistingFingerprint_CurrentBehavior_NoReproduction()
    {
        var path = TempPath();
        try
        {
            File.WriteAllText(path, "{" + Known + ",\"GeneratorFingerprint\":\"0123456789abcdef\"}");

            Assert.True(WorldInfoStore.Save(path, new WorldInfo(5, 1, 2, 3, 10)).Ok);

            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            Assert.Equal("0123456789abcdef", doc.RootElement.GetProperty("GeneratorFingerprint").GetString());
        }
        finally { File.Delete(path); }
    }
}
