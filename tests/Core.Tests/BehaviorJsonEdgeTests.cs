using SandBox.Core;
using Xunit;

namespace Core.Tests;

// 行動定義 JSON の効果と chance の境界。パーサーが明示的に扱う場合だけを確かめる。
public class BehaviorJsonEdgeTests
{
    private static string WrapOnEnter(string effectJson) =>
        "{\"id\":\"t:x\",\"initial\":\"a\",\"states\":{\"a\":{\"on_enter\":[" + effectJson + "]}}}";

    private static string WrapWhen(string when) =>
        "{\"id\":\"t:x\",\"initial\":\"a\",\"states\":{\"a\":{\"transitions\":[{\"to\":\"a\",\"when\":" + when + "}]}}}";

    [Fact]
    public void EffectWithTwoEffectKeys_IsRejected()
    {
        var def = BehaviorJson.Parse(
            WrapOnEnter("{\"push\":{\"dir\":\"up\",\"limit\":2,\"ticks\":3},\"retract\":{\"dir\":\"up\",\"ticks\":3}}"),
            out var error);
        Assert.Null(def);
        Assert.Contains("どちらか 1 つだけ指定してください", error);
        Assert.Contains("states.a.on_enter[0]", error);
    }

    [Fact]
    public void EffectWithUnknownKey_IsRejectedWithPath()
    {
        var def = BehaviorJson.Parse(WrapOnEnter("{\"spawn\":{\"item\":\"t:x\",\"count\":1}}"), out var error);
        Assert.Null(def);
        Assert.Contains("未知のキーです: spawn", error);
        Assert.Contains("states.a.on_enter[0]", error);
    }

    [Fact]
    public void ChanceWithNumGreaterThanDen_IsRejectedWithNumPath()
    {
        var def = BehaviorJson.Parse(WrapWhen("{\"chance\":{\"num\":5,\"den\":3}}"), out var error);
        Assert.Null(def);
        Assert.Contains("num は 0 以上 den 以下の整数である必要があります", error);
        Assert.Contains("states.a.transitions[0].when.chance.num", error);
    }
}
