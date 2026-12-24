using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>行動定義の任意キーに null を書いたとき、キーを省略した場合と同じ結果になること（Issue #60）。</summary>
public class BehaviorOptionalNullKeysTests
{
    // 状態 a の中身だけを差し替えて、行動定義全体を作る。
    private static string Wrap(string stateBody) =>
        "{\"id\":\"t:b\",\"initial\":\"a\",\"states\":{\"a\":{" + stateBody + "}}}";

    private static string Transition(string when) =>
        "\"transitions\":[{\"to\":\"a\",\"when\":" + when + "}]";

    // 比較用に、状態と遷移と作用を文字列にする（リストの参照比較を避ける）。
    private static string Project(BehaviorDefinition d) =>
        d.Id + "|" + d.Initial + "|" + string.Join(";", d.States
            .OrderBy(kv => kv.Key, StringComparer.Ordinal)
            .Select(kv => kv.Key + "|" + kv.Value.Animation + "|" + kv.Value.Signal + "|"
                + string.Join(",", kv.Value.Transitions.Select(t => t.When + "->" + t.To)) + "|"
                + string.Join(",", kv.Value.OnEnter)));

    private static void AssertNullIsSameAsOmitted(string nullJson, string omittedJson)
    {
        var omitted = BehaviorJson.Parse(omittedJson, out var omittedError);
        var withNull = BehaviorJson.Parse(nullJson, out var nullError);

        Assert.Equal("", omittedError);
        Assert.Equal("", nullError);
        Assert.NotNull(omitted);
        Assert.NotNull(withNull);
        Assert.Equal(Project(omitted!), Project(withNull!));
    }

    [Fact]
    public void Transitions_Null_IsSameAsOmitted()
        => AssertNullIsSameAsOmitted(Wrap("\"transitions\":null"), Wrap(""));

    [Fact]
    public void OnEnter_Null_IsSameAsOmitted()
        => AssertNullIsSameAsOmitted(Wrap("\"on_enter\":null"), Wrap(""));

    [Fact]
    public void Push_Null_WithRetract_IsSameAsRetractOnly()
        => AssertNullIsSameAsOmitted(
            Wrap("\"on_enter\":[{\"push\":null,\"retract\":{\"dir\":\"up\",\"ticks\":3}}]"),
            Wrap("\"on_enter\":[{\"retract\":{\"dir\":\"up\",\"ticks\":3}}]"));

    [Fact]
    public void Retract_Null_WithPush_IsSameAsPushOnly()
        => AssertNullIsSameAsOmitted(
            Wrap("\"on_enter\":[{\"push\":{\"dir\":\"up\",\"limit\":2,\"ticks\":3},\"retract\":null}]"),
            Wrap("\"on_enter\":[{\"push\":{\"dir\":\"up\",\"limit\":2,\"ticks\":3}}]"));

    [Fact]
    public void NeighborBlock_Null_IsSameAsOmitted()
        => AssertNullIsSameAsOmitted(
            Wrap(Transition("{\"neighbor\":{\"dir\":\"up\",\"block\":null,\"state\":\"b\"}}")),
            Wrap(Transition("{\"neighbor\":{\"dir\":\"up\",\"state\":\"b\"}}")));

    [Fact]
    public void NeighborState_Null_IsSameAsOmitted()
        => AssertNullIsSameAsOmitted(
            Wrap(Transition("{\"neighbor\":{\"dir\":\"up\",\"block\":\"t:x\",\"state\":null}}")),
            Wrap(Transition("{\"neighbor\":{\"dir\":\"up\",\"block\":\"t:x\"}}")));

    [Fact]
    public void NeighborBlockAndState_BothNull_IsRejectedLikeBothOmitted()
    {
        var omitted = BehaviorJson.Parse(Wrap(Transition("{\"neighbor\":{\"dir\":\"up\"}}")), out var omittedError);
        var withNull = BehaviorJson.Parse(Wrap(Transition("{\"neighbor\":{\"dir\":\"up\",\"block\":null,\"state\":null}}")), out var nullError);

        Assert.Null(omitted);
        Assert.Null(withNull);
        Assert.Equal(omittedError, nullError);
    }

    [Fact]
    public void ConditionKey_Null_AmongOthers_IsSameAsOmitted()
        => AssertNullIsSameAsOmitted(
            Wrap(Transition("{\"timer\":null,\"signal_at_least\":3}")),
            Wrap(Transition("{\"signal_at_least\":3}")));
}
