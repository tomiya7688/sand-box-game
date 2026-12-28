using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #496: アニメーションの keyframe、行動のルート、行動の state の中で同じキーが 2 つあれば、
// 後勝ちで黙って捨てず、キーの名前を付けて拒否する。
public class NestedDuplicateKeyTests
{
    [Fact]
    public void DuplicateKeyInAnimationKeyframe_IsRejectedWithKeyName()
    {
        var def = AnimationJson.Parse(
            "{\"id\":\"t:a\",\"duration\":1,\"keyframes\":[{\"time\":0,\"time\":0},{\"time\":1}]}",
            out var error);

        Assert.Null(def);
        Assert.Contains("キーが重複しています", error);
        Assert.Contains("time", error);
    }

    [Fact]
    public void DuplicateKeyAtBehaviorRoot_IsRejectedWithKeyName()
    {
        var def = BehaviorJson.Parse(
            "{\"id\":\"t:x\",\"id\":\"t:x\",\"initial\":\"a\",\"states\":{\"a\":{}}}",
            out var error);

        Assert.Null(def);
        Assert.Contains("キーが重複しています", error);
        Assert.Contains("id", error);
    }

    [Fact]
    public void DuplicateKeyInBehaviorState_IsRejectedWithKeyName()
    {
        var def = BehaviorJson.Parse(
            "{\"id\":\"t:x\",\"initial\":\"a\",\"states\":{\"a\":{\"animation\":\"x\",\"animation\":\"y\"}}}",
            out var error);

        Assert.Null(def);
        Assert.Contains("キーが重複しています", error);
        Assert.Contains("animation", error);
    }
}
