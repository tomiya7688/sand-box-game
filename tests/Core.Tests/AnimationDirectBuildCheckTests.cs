using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #156 項目 2: キーフレーム 0 件は JSON の読み込みだけでなく、AnimationDefinition の直接生成でも拒否する。
// 拒否しないと、Sample が警告なしに静止姿勢（位置 0、回転 0、Scale 1）を返す。
public class AnimationDirectBuildCheckTests
{
    [Fact]
    public void Construct_WithZeroKeyframes_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            new AnimationDefinition("t:a", 1f, false, Array.Empty<Keyframe>()));
    }

    [Fact]
    public void Construct_WithZeroKeyframes_ThrowsEvenWhenLoopingOrWithPivot()
    {
        Assert.Throws<ArgumentException>(() =>
            new AnimationDefinition("t:a", 1f, true, new List<Keyframe>(), new Vec3(0f, 0f, 0f)));
    }

    [Fact]
    public void Construct_WithOneKeyframe_Succeeds()
    {
        var def = new AnimationDefinition("t:a", 1f, false, new[] { new Keyframe(0f, default, default, new Vec3(1, 1, 1)) });
        Assert.Single(def.Keyframes);
    }

    [Fact]
    public void Register_WithZeroKeyframes_IsRejected_AndRegistryStaysEmpty()
    {
        var reg = new AnimationRegistry();
        Assert.Throws<ArgumentException>(() =>
            reg.Register(new AnimationDefinition("t:a", 1f, false, Array.Empty<Keyframe>())));
        Assert.Equal(0, reg.Count);
    }
}
