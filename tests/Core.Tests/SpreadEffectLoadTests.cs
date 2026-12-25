using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #299: on_enter の効果 "spread" が読み込めること（効果の実装は別件・未決）。
public class SpreadEffectLoadTests : IDisposable
{
    private readonly string _tmp = Path.Combine(Path.GetTempPath(), "spread_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_tmp)) Directory.Delete(_tmp, true);
    }

    [Fact]
    public void Spread_InOnEnter_LoadsWithoutUnknownKindWarning_AndIsOneEffect()
    {
        var dir = Path.Combine(_tmp, "m", "behaviors");
        Directory.CreateDirectory(dir);
        var json = "{\"id\":\"m:water\",\"initial\":\"source\",\"states\":{\"source\":{\"on_enter\":["
            + "{\"spread\":{\"dirs\":[\"down\"],\"block\":\"m:water\",\"state\":\"flow1\","
            + "\"into\":[{\"block\":\"base:air\"}]}}]}}}";
        File.WriteAllText(Path.Combine(dir, "water.json"), json);
        var report = new LoadReport();
        var behaviors = new BehaviorRegistry();
        new ModLoader(new BlockRegistry(), new ItemRegistry(), report, behaviors).LoadMods(_tmp);

        Assert.Empty(report.Warnings.Where(w => w.Contains("未知のキーです: spread")));
        Assert.True(behaviors.TryGet("m:water", out var def));
        Assert.Single(def.States["source"].OnEnter);
    }
}
