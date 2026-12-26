using SandBox.Core;
using Xunit;

namespace Core.Tests;

// バグ探し（重複キー）。再現するまで落ちる。
public class BlockJsonBugHuntTests
{
    [Fact]
    public void DuplicateColorKey_IsRejected()
    {
        // トップレベルの重複キーの統一ルール（Issue #161）: 拒否する。color も同じ扱い。
        var def = BlockJson.Parse("{\"id\":\"t:b\",\"color\":[1,2,3],\"color\":[9,9,9]}", out var error);
        Assert.Null(def);
        Assert.Contains("キーが重複しています", error);
        Assert.Contains("color", error);
    }
}
