using SandBox.Core;

namespace Core.Tests;

// Issue #409・#496: 確認用の台本 JSON（ScenarioJson）も、重複キーを後勝ちで黙って捨てず拒否する。
public class ScenarioDuplicateKeyTests
{
    // ルート直下の重複（name が 2 つ）は拒否する
    [Fact]
    public void Scenario_DuplicateRootKey_IsRejected()
    {
        var s = ScenarioJson.Parse("{\"name\":\"a\",\"name\":\"b\",\"steps\":[{\"wait\":0.5},{\"snap\":\"a\",\"expect\":[{\"look_block\":null}]}]}", out var error);

        Assert.Null(s);
        Assert.Contains("重複", error);
        Assert.Contains("name", error);
    }

    // 入れ子（steps の要素の中）の重複（wait が 2 つ）も拒否する
    [Fact]
    public void Scenario_DuplicateNestedKey_IsRejected()
    {
        var s = ScenarioJson.Parse("{\"name\":\"n\",\"steps\":[{\"wait\":0.5,\"wait\":1},{\"snap\":\"a\",\"expect\":[{\"look_block\":null}]}]}", out var error);

        Assert.Null(s);
        Assert.Contains("重複", error);
        Assert.Contains("wait", error);
    }
}
