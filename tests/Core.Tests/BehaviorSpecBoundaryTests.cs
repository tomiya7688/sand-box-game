using SandBox.Core;
using Xunit;

namespace Core.Tests;

// 設計書 docs/superpowers/specs/2026-12-10-block-item-behavior-design.md §2.3 の境界。
public class BehaviorSpecBoundaryTests : IDisposable
{
    private readonly string _tmp = Path.Combine(Path.GetTempPath(), "behspec_" + Guid.NewGuid().ToString("N"));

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

    private (LoadReport report, BehaviorRegistry behaviors) Load()
    {
        var report = new LoadReport();
        var behaviors = new BehaviorRegistry();
        new ModLoader(new BlockRegistry(), new ItemRegistry(), report, behaviors, new AnimationRegistry()).LoadMods(_tmp);
        return (report, behaviors);
    }

    // 設計書 §2.3: 「参照（…アニメーション名）は読込後にまとめて解決する」「存在しない参照は、その定義だけを捨てて警告を出す」
    [Fact]
    public void MissingAnimationReference_DropsDefinitionWithWarning()
    {
        Write("m", "behaviors", "d.json",
            "{ \"id\": \"m:d\", \"initial\": \"a\", \"states\": {"
            + " \"a\": { \"animation\": \"m:nope\", \"transitions\": [] } } }");
        var (report, behaviors) = Load();
        Assert.Contains(report.Warnings, x => x.Contains("m:nope"));
        Assert.False(behaviors.TryGet("m:d", out _));
    }
}
