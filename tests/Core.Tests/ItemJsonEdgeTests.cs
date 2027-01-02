using SandBox.Core;
using Xunit;

namespace Core.Tests;

// アイテム JSON の入力の境界（テストのみ）。既存の挙動を確かめる。
// 挙動が文書化・明示されていないケース（count が 0 の入力など）はここでは扱わない。
public class ItemJsonEdgeTests : IDisposable
{
    private readonly string _tmp = Path.Combine(Path.GetTempPath(), "itemedge_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_tmp)) Directory.Delete(_tmp, true);
    }

    // ---- ItemJson: 単体 ----

    [Fact]
    public void UnknownTopLevelKey_IsRejected_WithKeyNamedInError()
    {
        var raw = ItemJson.Parse("{\"id\":\"t:i\",\"colour\":\"red\"}", out var error);

        Assert.Null(raw);
        Assert.StartsWith("未知のキーです: colour（使えるキー:", error);
    }

    [Fact]
    public void IdWithoutNamespace_IsRejected_WithIdNamedInError()
    {
        var raw = ItemJson.Parse("{\"id\":\"stick\"}", out var error);

        Assert.Null(raw);
        Assert.Equal("不正な ID です: stick", error);
    }

    [Fact]
    public void IdWithoutNamespace_InPlacesBlock_IsRejected()
    {
        var raw = ItemJson.Parse("{\"id\":\"t:i\",\"places_block\":\"stone\"}", out var error);

        Assert.Null(raw);
        Assert.Equal("places_block の ID が不正です: stone", error);
    }

    // ---- ModLoader: 同じ ID が 2 ファイルにある場合 ----
    // 読み込み順はファイル名の順序（ordinal）。先に読んだ定義が登録され、後のものは警告を出して捨てる。

    [Fact]
    public void DuplicateItemId_AcrossTwoFiles_FirstByFileNameWins_AndWarns()
    {
        var mod = Path.Combine(_tmp, "x");
        var blocksDir = Path.Combine(mod, "blocks");
        var itemsDir = Path.Combine(mod, "items");
        Directory.CreateDirectory(blocksDir);
        Directory.CreateDirectory(itemsDir);
        File.WriteAllText(Path.Combine(blocksDir, "stone.json"), "{\"id\":\"x:stone\",\"color\":[1,2,3]}");
        // a.json が先に読まれるので、places_block 付きの定義が勝つ
        File.WriteAllText(Path.Combine(itemsDir, "a.json"), "{\"id\":\"x:stick\",\"places_block\":\"x:stone\"}");
        File.WriteAllText(Path.Combine(itemsDir, "b.json"), "{\"id\":\"x:stick\"}");

        var report = new LoadReport();
        var blocks = new BlockRegistry();
        var items = new ItemRegistry();
        new ModLoader(blocks, items, report).LoadMods(_tmp);

        Assert.Equal(1, items.Count);
        Assert.True(blocks.TryIdOf("x:stone", out var stoneId));
        Assert.True(items.TryIdOf("x:stick", out var id));
        Assert.Equal(stoneId, items.Get(id).PlacesBlock);
        Assert.Contains(report.Warnings, w => w.Contains("b.json") && w.Contains("アイテム ID が重複しています: x:stick"));
        // a.json が残した側なので、a.json 自身の行に重複の警告は出ない（b.json の警告には残した方として a.json が名指しされる）。
        Assert.DoesNotContain(report.Warnings, w => w.Contains("a.json:") && w.Contains("重複"));
    }
}
