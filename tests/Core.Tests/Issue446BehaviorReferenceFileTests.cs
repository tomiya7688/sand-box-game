using Xunit;

namespace Core.Tests;

// #446: 行動定義の参照エラー（存在しない animation・アイテム）の警告に、直すファイル名が付く。
public class Issue446BehaviorReferenceFileTests : ModWorkerTempMod
{
    [Fact]
    public void Issue446_UnknownAnimation_WarningNamesBehaviorFile()
    {
        Write("behaviors", "anim.json", "{\"id\":\"m:a\",\"initial\":\"s\",\"states\":{\"s\":{\"animation\":\"m:nope\"}}}");
        var (_, report, _, _, _) = Load();
        Assert.Contains(report.Warnings, w => w.Contains("anim.json: ") && w.Contains("m:nope"));
    }

    [Fact]
    public void Issue446_UnknownInteractItem_WarningNamesBehaviorFile()
    {
        Write("behaviors", "items.json", "{\"id\":\"m:i\",\"initial\":\"s\",\"interact_items\":[\"nope\"],\"states\":{\"s\":{}}}");
        var (_, report, _, _, _) = Load();
        Assert.Contains(report.Warnings, w => w.Contains("items.json: ") && w.Contains("nope"));
    }
}
