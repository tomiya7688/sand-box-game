using SandBox.Core;
using Xunit;

namespace Core.Tests;

// バグ探し（重複キー）。再現するまで落ちる。
public class BlockJsonBugHuntTests
{
    [Fact]
    public void DuplicateColorKey_WarnsAndKeepsLastValue()
    {
        // トップレベルの重複キーの統一ルール（#132）: 警告して後勝ち。color も同じ扱い。
        var notes = new List<string>();
        var def = BlockJson.Parse("{\"id\":\"t:b\",\"color\":[1,2,3],\"color\":[9,9,9]}", out var error, null, notes);
        Assert.NotNull(def);
        Assert.Equal("", error);
        Assert.Equal(new Color32(9, 9, 9), def!.Color);
        Assert.Contains(notes, n => n.Contains("キーが重複しています") && n.Contains("color"));
    }
}
