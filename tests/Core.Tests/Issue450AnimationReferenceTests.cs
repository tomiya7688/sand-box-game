using SandBox.Core;
using SandBox.Core.Art;
using Xunit;

namespace Core.Tests;

public class Issue450AnimationReferenceTests : ModWorkerTempMod
{
    // ---- #450: 存在しない animation を指す状態は、定義を残して animation を外し、ファイル名つきで警告する
    [Fact]
    public void Issue450_MissingAnimationReference_KeepsDefinitionAndWarnsWithFile()
    {
        Write("behaviors", "a.json", "{\"id\":\"m:a\",\"initial\":\"s\",\"states\":{\"s\":{\"animation\":\"m:nope\",\"transitions\":[]}}}");
        var (_, report, _, behaviors, _) = Load();
        Assert.True(behaviors.TryGet("m:a", out var def));
        Assert.Null(def.States["s"].Animation);
        Assert.Contains(report.Warnings, w => w.Contains("a.json") && w.Contains("m:nope"));
    }
}
