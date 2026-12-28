using SandBox.Core;
using Xunit;

namespace Core.Tests;

// 作業台の作用 craft（#308）。ID はこのテスト専用の架空のもの。
public class CraftEffectTests
{
    private const string Bench = "zz:bench";
    private const string Click = "{\"player_interact\":true}";

    // idle -(when)-> done(on_enter) -(timer 1)-> idle
    private static string Machine(string when, string onEnter) =>
        "{\"id\":\"zz:m\",\"initial\":\"idle\",\"states\":{"
        + "\"idle\":{\"transitions\":[{\"when\":" + when + ",\"to\":\"done\"}]},"
        + "\"done\":{\"on_enter\":[" + onEnter + "],"
        + "\"transitions\":[{\"when\":{\"timer\":1},\"to\":\"idle\"}]}}}";

    [Fact]
    public void CraftEffect_ParsesStation()
    {
        var def = BehaviorJson.Parse(Machine(Click, "{\"craft\":{\"station\":\"" + Bench + "\"}}"), out var error);
        Assert.NotNull(def);
        Assert.Equal("", error);
        Assert.Equal(new StateEffect[] { new CraftEffect(Bench) }, def!.States["done"].OnEnter);
    }

    [Theory]
    [InlineData("{\"craft\":{}}")]
    [InlineData("{\"craft\":{\"station\":\"bench\"}}")]
    [InlineData("{\"craft\":{\"station\":42}}")]
    [InlineData("{\"craft\":{\"station\":\"zz:bench\",\"count\":1}}")]
    [InlineData("{\"craft\":\"zz:bench\"}")]
    [InlineData("{\"craft\":{\"station\":\"zz:bench\"},\"take\":{\"item\":\"zz:log\",\"count\":1}}")]
    public void CraftEffect_RejectsBadForms(string effect)
    {
        Assert.Null(BehaviorJson.Parse(Machine(Click, effect), out var error));
        Assert.Contains("on_enter", error);
    }
}
