using SandBox.Core;
using SandBox.Core.Art;
using Xunit;

namespace Core.Tests;

public class Issue448AllowedKeysTests : ModWorkerTempMod
{
    // ---- #448: 未知のキーの警告に使えるキーの一覧を出す（拒否する動きは変えない）
    [Fact]
    public void Issue448_UnknownBlockKey_WarningListsAllowedKeys()
    {
        var def = BlockJson.Parse("{\"id\":\"m:b\",\"opaqe\":false,\"color\":[1,2,3]}", out var error);
        Assert.Null(def);
        Assert.Contains("未知のキーです: opaqe", error);
        Assert.Contains("使えるキー", error);
        Assert.Contains("opaque", error);
    }

    [Fact]
    public void Issue448_UnknownItemKey_WarningListsAllowedKeys()
    {
        var raw = ItemJson.Parse("{\"id\":\"m:i\",\"places_blok\":\"m:b\"}", out var error);
        Assert.Null(raw);
        Assert.Contains("未知のキーです: places_blok", error);
        Assert.Contains("使えるキー", error);
        Assert.Contains("places_block", error);
    }
}
