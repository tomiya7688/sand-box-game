using SandBox.Core;
using Xunit;

namespace Core.Tests;

// 行動定義 JSON で同じキーが 2 つあれば拒否する（後勝ちで黙って採用しない）。
public class BehaviorJsonDuplicateKeyTests
{
    private static string Wrap(string when) =>
        "{\"id\":\"t:x\",\"initial\":\"a\",\"states\":{\"a\":{\"transitions\":[{\"to\":\"a\",\"when\":" + when + "}]}}}";

    [Fact]
    public void DuplicateTimerKey_IsRejected()
    {
        var def = BehaviorJson.Parse(Wrap("{\"timer\":21,\"timer\":5}"), out var error);
        Assert.Null(def);
        Assert.Contains("キーが重複しています", error);
        Assert.Contains("states.a.transitions[0].when", error);
    }

    [Theory]
    [InlineData("{\"id\":\"t:x\",\"initial\":\"a\",\"initial\":\"a\",\"states\":{\"a\":{}}}", "initial")]
    [InlineData("{\"id\":\"t:x\",\"initial\":\"a\",\"states\":{\"a\":{\"animation\":\"x\",\"animation\":\"y\"}}}", "states.a")]
    [InlineData("{\"id\":\"t:x\",\"initial\":\"a\",\"states\":{\"a\":{\"on_enter\":[{\"push\":{\"dir\":\"up\",\"dir\":\"down\"}}]}}}", "states.a.on_enter[0].push")]
    public void DuplicateKeyAnywhere_IsRejectedWithPath(string json, string expectedPath)
    {
        var def = BehaviorJson.Parse(json, out var error);
        Assert.Null(def);
        Assert.Contains("キーが重複しています", error);
        Assert.Contains(expectedPath, error);
    }

    [Fact]
    public void SameKeyInDifferentObjects_IsAccepted()
    {
        // 別のオブジェクトに同じキーがあるのは重複ではない
        var json = "{\"id\":\"t:x\",\"initial\":\"a\",\"states\":{\"a\":{\"transitions\":[{\"to\":\"b\",\"when\":{\"timer\":1}},{\"to\":\"a\",\"when\":{\"timer\":2}}]},\"b\":{}}}";
        var def = BehaviorJson.Parse(json, out var error);
        Assert.NotNull(def);
        Assert.Equal("", error);
    }
}
