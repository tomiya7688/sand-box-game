using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class AnimatedBlocksTests
{
    private static StateDefinition St(string? anim) => new(anim, null, new List<Transition>());

    private static AnimationRegistry Anims()
    {
        var r = new AnimationRegistry();
        r.Register(new AnimationDefinition("base:a", 1f, false, new[] { new Keyframe(0, default, default, new Vec3(1, 1, 1)) }));
        return r;
    }

    [Fact]
    public void BlockWithAnimationInEveryState_IsAnimated()
    {
        var def = new BehaviorDefinition("base:b", "x", new Dictionary<string, StateDefinition> { ["x"] = St("base:a"), ["y"] = St("base:a") });
        var ids = AnimatedBlocks.Compute(new Dictionary<ushort, BehaviorDefinition> { [3] = def }, Anims());
        Assert.Contains((ushort)3, ids);
    }

    [Fact]
    public void BlockWithAStateLackingAnimation_StaysInMesh()
    {
        var def = new BehaviorDefinition("base:b", "x", new Dictionary<string, StateDefinition> { ["x"] = St("base:a"), ["y"] = St(null) });
        var ids = AnimatedBlocks.Compute(new Dictionary<ushort, BehaviorDefinition> { [3] = def }, Anims());
        Assert.Empty(ids);
    }

    [Fact]
    public void BlockWithUnregisteredAnimation_StaysInMesh()
    {
        var def = new BehaviorDefinition("base:b", "x", new Dictionary<string, StateDefinition> { ["x"] = St("base:missing") });
        var ids = AnimatedBlocks.Compute(new Dictionary<ushort, BehaviorDefinition> { [3] = def }, Anims());
        Assert.Empty(ids);
    }
}
