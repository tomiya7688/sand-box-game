using SandBox.Core;
using Xunit;

namespace Core.Tests;

// has / take / give の警告文が、エンジンの実際の動き（右クリックのあったティックでだけ働く）と一致することを固定する。
public class ModWarningWordingTests : IDisposable
{
    private readonly string _tmp = Path.Combine(Path.GetTempPath(), "warnword_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_tmp)) Directory.Delete(_tmp, true);
    }

    private void Write(string mod, string kind, string file, string json)
    {
        var dir = Path.Combine(_tmp, mod, kind);
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, file), json);
    }

    private LoadReport Load(string when, string onEnter)
    {
        Write("m", "behaviors", "d.json",
            "{\"id\":\"m:d\",\"initial\":\"a\",\"states\":{"
            + "\"a\":{\"transitions\":[{\"when\":" + when + ",\"to\":\"b\"}]},"
            + "\"b\":{\"on_enter\":[" + onEnter + "],\"transitions\":[{\"when\":{\"timer\":1},\"to\":\"a\"}]}}}");
        Write("z", "items", "log.json", "{\"id\":\"z:log\"}");
        var report = new LoadReport();
        var behaviors = new BehaviorRegistry();
        new ModLoader(new BlockRegistry(), new ItemRegistry(), report, behaviors, new AnimationRegistry()).LoadMods(_tmp);
        return report;
    }

    [Fact]
    public void InventoryEffect_NonClickTransition_SaysRightClickTick_NotPlayerInteract()
    {
        var report = Load("{\"timer\":1}", "{\"give\":{\"item\":\"z:log\",\"count\":1}}");
        var warning = Assert.Single(report.Warnings, w => w.Contains("has / take / give"));
        Assert.Contains("右クリックのあったティック", warning);
        Assert.DoesNotContain("player_interact を必須", warning);
    }
}
