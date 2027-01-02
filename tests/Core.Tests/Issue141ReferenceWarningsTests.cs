using SandBox.Core;
using SandBox.Core.Art;
using Xunit;

namespace Core.Tests;

public class Issue141ReferenceWarningsTests : ModWorkerTempMod
{
    // ---- #141: push の fill・retract の clear に存在しないブロックがあれば、読み込み時に警告する
    [Fact]
    public void Issue141_PushFillUnknownBlock_WarnsWithFile()
    {
        Write("behaviors", "pf.json", "{\"id\":\"m:pf\",\"initial\":\"s\",\"states\":{\"s\":{\"transitions\":[],\"on_enter\":[{\"push\":{\"dir\":\"front\",\"limit\":1,\"ticks\":1,\"fill\":\"m:nope\"}}]}}}");
        var (_, report, _, _, _) = Load();
        Assert.Contains(report.Warnings, w => w.Contains("pf.json") && w.Contains("m:nope"));
    }

    [Fact]
    public void Issue141_RetractClearUnknownBlock_WarnsWithFile()
    {
        Write("behaviors", "rc.json", "{\"id\":\"m:rc\",\"initial\":\"s\",\"states\":{\"s\":{\"transitions\":[],\"on_enter\":[{\"retract\":{\"dir\":\"front\",\"ticks\":1,\"clear\":\"m:typo\"}}]}}}");
        var (_, report, _, _, _) = Load();
        Assert.Contains(report.Warnings, w => w.Contains("rc.json") && w.Contains("m:typo"));
    }
}
