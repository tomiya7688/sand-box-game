using SandBox.Core;

namespace Core.Tests;

// 台本 JSON の重複キーの確認。同じキーが 2 つあるとき、黙って後勝ちにせず、キー名つきのエラーで拒否されるべき。
public class ScenarioJsonBugHuntTests
{
    private const string SnapStep = "{\"snap\":\"s\",\"expect\":[{\"look_block\":null}]}";

    private static void AssertRejected(string json, string expectedInError)
    {
        var s = ScenarioJson.Parse(json, out var error);
        Assert.Null(s);
        Assert.Contains(expectedInError, error);
    }

    [Fact]
    public void DuplicateRootKey_IsRejectedWithKeyName()
    {
        AssertRejected("{\"name\":\"a\",\"name\":\"b\",\"steps\":[" + SnapStep + "]}", "name");
    }

    [Fact]
    public void DuplicateStepKey_IsRejectedWithKeyName()
    {
        AssertRejected("{\"name\":\"n\",\"steps\":[{\"wait\":1,\"wait\":2}," + SnapStep + "]}", "wait");
    }

    [Fact]
    public void DuplicateSetupKey_IsRejectedWithKeyName()
    {
        AssertRejected("{\"name\":\"n\",\"setup\":{\"yaw_degrees\":10,\"yaw_degrees\":90},\"steps\":[" + SnapStep + "]}", "yaw_degrees");
    }

    [Fact]
    public void DuplicateExpectKey_IsRejectedWithKeyName()
    {
        AssertRejected("{\"name\":\"n\",\"steps\":[{\"snap\":\"s\",\"expect\":[{\"look_block\":null,\"look_block\":\"base:a\"}]}]}", "look_block");
    }
}
