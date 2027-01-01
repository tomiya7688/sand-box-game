using SandBox.Core;
using SandBox.Core.Art;
using Xunit;

namespace Core.Tests;

public class Issue496NestedDuplicateKeyTests : ModWorkerTempMod
{
    // ---- #496: 入れ子の重複キーも拒否する（行動定義・アニメーションの keyframe）
    [Fact]
    public void Issue496_BehaviorRootDuplicateKey_IsRejectedWithWarning()
    {
        Write("behaviors", "d.json", "{\"id\":\"m:d\",\"id\":\"m:e\",\"initial\":\"a\",\"states\":{\"a\":{\"transitions\":[]}}}");
        var (_, report, _, behaviors, _) = Load();
        Assert.Equal(0, behaviors.Count);
        Assert.Contains(report.Warnings, w => w.Contains("d.json") && w.Contains("キーが重複"));
    }

    [Fact]
    public void Issue496_BehaviorNestedStateDuplicateKey_IsRejectedWithWarning()
    {
        Write("behaviors", "n.json", "{\"id\":\"m:n\",\"initial\":\"a\",\"states\":{\"a\":{\"transitions\":[],\"transitions\":[]}}}");
        var (_, report, _, behaviors, _) = Load();
        Assert.Equal(0, behaviors.Count);
        Assert.Contains(report.Warnings, w => w.Contains("n.json") && w.Contains("キーが重複"));
    }

    [Fact]
    public void Issue496_AnimationKeyframeDuplicateKey_IsRejectedWithWarning()
    {
        Write("animations", "k.json", "{\"id\":\"m:k\",\"duration\":1,\"keyframes\":[{\"time\":0,\"time\":0},{\"time\":1}]}");
        var (_, report, _, _, anims) = Load();
        Assert.False(anims.TryGet("m:k", out _));
        Assert.Contains(report.Warnings, w => w.Contains("k.json") && w.Contains("キーが重複"));
    }
}
