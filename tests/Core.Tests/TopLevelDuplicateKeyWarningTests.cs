using SandBox.Core;
using Xunit;

namespace Core.Tests;

// MOD のブロック・アイテム JSON でトップレベルのキーが重複したとき、拒否する（Issue #161・#163）。
// 後勝ちで片方を黙って捨てないため。以前は警告して後勝ちだった（#132）。
public class TopLevelDuplicateKeyWarningTests
{
    [Fact]
    public void BlockDuplicateMovableKey_IsRejected()
    {
        var def = BlockJson.Parse("{\"id\":\"t:b\",\"color\":[1,2,3],\"movable\":false,\"movable\":true}", out var error);

        Assert.Null(def);
        Assert.Contains("キーが重複しています", error);
        Assert.Contains("movable", error);
    }

    [Fact]
    public void BlockDuplicateColorKey_IsRejected()
    {
        var def = BlockJson.Parse("{\"id\":\"t:c\",\"color\":[1,2,3],\"color\":[4,5,6]}", out var error);

        Assert.Null(def);
        Assert.Contains("キーが重複しています", error);
        Assert.Contains("color", error);
    }

    [Fact]
    public void ItemDuplicatePlacesBlockKey_IsRejected()
    {
        var raw = ItemJson.Parse("{\"id\":\"t:i\",\"places_block\":\"t:a\",\"places_block\":\"t:b\"}", out var error);

        Assert.Null(raw);
        Assert.Contains("キーが重複しています", error);
        Assert.Contains("places_block", error);
    }
}
