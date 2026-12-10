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
        Assert.Equal(new ushort[] { 3 }, ids.ToArray());
    }

    [Fact]
    public void BlockWithAnimationInAnyState_IsAnimated()
    {
        var def = new BehaviorDefinition("base:b", "x", new Dictionary<string, StateDefinition> { ["x"] = St(null), ["y"] = St("base:a") });
        var ids = AnimatedBlocks.Compute(new Dictionary<ushort, BehaviorDefinition> { [3] = def }, Anims());
        Assert.Equal(new ushort[] { 3 }, ids.ToArray());
    }

    [Fact]
    public void BlockWithNoAnimationInAnyState_StaysInMesh()
    {
        var def = new BehaviorDefinition("base:b", "x", new Dictionary<string, StateDefinition> { ["x"] = St(null), ["y"] = St(null) });
        var ids = AnimatedBlocks.Compute(new Dictionary<ushort, BehaviorDefinition> { [3] = def }, Anims());
        Assert.Empty(ids);
    }

    [Fact]
    public void BlockWithOnlyUnregisteredAnimation_StaysInMesh()
    {
        var def = new BehaviorDefinition("base:b", "x", new Dictionary<string, StateDefinition> { ["x"] = St("base:missing"), ["y"] = St(null) });
        var ids = AnimatedBlocks.Compute(new Dictionary<ushort, BehaviorDefinition> { [3] = def }, Anims());
        Assert.Empty(ids);
    }

    [Fact]
    public void BlockWithOneRegisteredAndOneUnregisteredAnimation_IsAnimated()
    {
        var def = new BehaviorDefinition("base:b", "x", new Dictionary<string, StateDefinition> { ["x"] = St("base:missing"), ["y"] = St("base:a") });
        var ids = AnimatedBlocks.Compute(new Dictionary<ushort, BehaviorDefinition> { [3] = def }, Anims());
        Assert.Equal(new ushort[] { 3 }, ids.ToArray());
    }
}
