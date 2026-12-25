using SandBox.Core;
using Xunit;

namespace Core.Tests;

// MOD のブロック・アイテム JSON でトップレベルのキーが重複したとき、警告を出す（#132）。
// 読込は止めず、後の値を採用する（従来どおり）。
public class TopLevelDuplicateKeyWarningTests
{
    [Fact]
    public void BlockDuplicateMovableKey_WarnsAndKeepsLastValue()
    {
        var notes = new List<string>();
        var def = BlockJson.Parse("{\"id\":\"t:b\",\"color\":[1,2,3],\"movable\":false,\"movable\":true}", out var error, null, notes);

        Assert.NotNull(def);
        Assert.Equal("", error);
        Assert.True(def!.Movable); // 後勝ちの値をそのまま採用する
        Assert.Contains(notes, n => n.Contains("キーが重複しています") && n.Contains("movable"));
    }

    [Fact]
    public void BlockDuplicateColorKey_WarnsAndKeepsLastValue()
    {
        var notes = new List<string>();
        var def = BlockJson.Parse("{\"id\":\"t:c\",\"color\":[1,2,3],\"color\":[4,5,6]}", out var error, null, notes);

        Assert.NotNull(def);
        Assert.Equal("", error);
        Assert.Equal(new Color32(4, 5, 6), def!.Color); // 後勝ちの値をそのまま採用する
        Assert.Contains(notes, n => n.Contains("キーが重複しています") && n.Contains("color"));
    }

    [Fact]
    public void ItemDuplicatePlacesBlockKey_WarnsAndKeepsLastValue()
    {
        var notes = new List<string>();
        var raw = ItemJson.Parse("{\"id\":\"t:i\",\"places_block\":\"t:a\",\"places_block\":\"t:b\"}", out var error, notes);

        Assert.NotNull(raw);
        Assert.Equal("", error);
        Assert.Equal("t:b", raw!.Value.PlacesBlock); // 後勝ちの値をそのまま採用する
        Assert.Contains(notes, n => n.Contains("キーが重複しています") && n.Contains("places_block"));
    }
}
