using SandBox.Core;
using Xunit;

namespace Core.Tests;

// #169: JSON の誤りの場所（パス）が、空のキーや「.」「[]」を含むキー名で別の場所に見えないこと。
public class JsonPathEscapeRegressionTests
{
    // 空のキーの下で重複キーがあるとき、場所（[""]）を付ける。ルート（場所なし）と区別できること
    [Fact]
    public void EmptyKeyDuplicate_ReportsTheEmptyKeyLocation()
    {
        var json = "{\"id\":\"base:t\",\"initial\":\"a\",\"states\":{\"a\":{}},\"\":{\"x\":1,\"x\":2}}";

        var def = BehaviorJson.Parse(json, out var error);

        Assert.Null(def);
        Assert.Equal("[\"\"]: キーが重複しています: x", error);
    }

    // 状態名に「.」を含むとき、ドットで区切ったパスに見えないよう、キーを [\"...\"] で囲んで書く
    [Fact]
    public void StateNameWithDot_IsQuotedInPath()
    {
        var json = "{\"id\":\"base:t\",\"initial\":\"a\",\"states\":{"
            + "\"a\":{},"
            + "\"a.b\":{\"transitions\":[{\"when\":{\"timer\":1},\"to\":\"nope\"}]}}}";

        var def = BehaviorJson.Parse(json, out var error);

        Assert.Null(def);
        Assert.StartsWith("states[\"a.b\"].transitions[0].to:", error);
    }

    // 状態名に [] を含むときも、配列の添字と区別できる
    [Fact]
    public void StateNameWithBrackets_IsQuotedInPath()
    {
        var json = "{\"id\":\"base:t\",\"initial\":\"a\",\"states\":{"
            + "\"a\":{},"
            + "\"x[0]\":{\"transitions\":[{\"when\":{\"timer\":1},\"to\":\"nope\"}]}}}";

        BehaviorJson.Parse(json, out var error);

        Assert.StartsWith("states[\"x[0]\"].transitions[0].to:", error);
    }

    // 通常の名前（ドットや括弧を含まない）のパスは、今までどおり states.a.transitions[0].to と書く
    [Fact]
    public void PlainNames_KeepDottedPath()
    {
        var json = "{\"id\":\"base:t\",\"initial\":\"a\",\"states\":{"
            + "\"a\":{\"transitions\":[{\"when\":{\"timer\":1},\"to\":\"nope\"}]}}}";

        BehaviorJson.Parse(json, out var error);

        Assert.StartsWith("states.a.transitions[0].to:", error);
    }
}
