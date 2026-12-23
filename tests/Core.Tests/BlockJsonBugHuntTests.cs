using SandBox.Core;
using Xunit;

namespace Core.Tests;

// バグ探し（重複キー）。再現するまで落ちる。
public class BlockJsonBugHuntTests
{
    [Fact]
    public void DuplicateColorKey_IsRejected()
    {
        var def = BlockJson.Parse("{\"id\":\"t:b\",\"color\":[1,2,3],\"color\":[9,9,9]}", out var error);
        Assert.Null(def);
        Assert.NotEqual("", error);
    }
}
