using SandBox.Core;
using SandBox.Core.Art;
using Xunit;

namespace Core.Tests;

public class Issue408WarningFileNameTests : ModWorkerTempMod
{
    // ---- #408: 絵の重複の警告は、直すべきファイル名を先頭に出す
    [Fact]
    public void Issue408_DuplicateArtWarning_NamesTheBlockFile()
    {
        var png = PngEncoder.Encode(new byte[1024], 16, 16);
        foreach (var mod in new[] { "m", "n" })
        {
            var dir = Path.Combine(_tmp, mod, "textures");
            Directory.CreateDirectory(dir);
            File.WriteAllBytes(Path.Combine(dir, "dup.png"), png);
        }
        Write("blocks", "b1.json", "{\"id\":\"m:b1\",\"color\":[1,2,3],\"texture\":\"art:dup\"}");
        Write("blocks", "b2.json", "{\"id\":\"m:b2\",\"color\":[1,2,3],\"texture\":\"art:dup\"}");
        var (_, report, _, _, _) = Load();
        Assert.Contains(report.Warnings, w => w.Contains("絵 'dup' が mod") && w.Contains(".json:"));
    }

    // ---- #408 / #444: 数値の change の when が存在しない数値を指すと、ファイル名つきで警告する
    [Fact]
    public void Issue408_StatChangeUnknownReference_WarnsWithFile()
    {
        Write("stats", "s.json", "{\"id\":\"m:s\",\"max\":10,\"change\":[{\"every\":1,\"add\":1,\"when\":{\"stat\":{\"id\":\"m:nope\",\"at_least\":1}}}]}");
        var (_, report, _, _, _) = Load();
        Assert.True(report.Warnings.Any(w => w.Contains("s.json") && w.Contains("m:nope")), string.Join("\n", report.Warnings));
    }

    // ---- #408: 材料の警告は「項目」ではなく「アイテム」と言い、存在しない材料の名前を出す
    [Fact]
    public void Issue408_RecipeMissingIngredient_SaysItem()
    {
        Write("recipes", "r.json", "{\"id\":\"m:r\",\"station\":\"m:bench\",\"ingredients\":[{\"item\":\"m:nope\",\"count\":1}],\"result\":{\"item\":\"m:nope2\",\"count\":1}}");
        var (_, report, _, _, _) = Load();
        Assert.Contains(report.Warnings, w => w.Contains("材料のアイテムが存在しない") && w.Contains("m:nope"));
        Assert.DoesNotContain(report.Warnings, w => w.Contains("項目"));
    }

    // ---- #408: エンティティの ID 重複の警告は、残した方のファイル名を出す（ブロックなどと同じ）
    [Fact]
    public void Issue408_EntityDuplicateId_NamesTheKeptFile()
    {
        Write("entities", "a.json", "{\"id\":\"m:e\",\"health\":1,\"speed\":1}");
        Write("entities", "b.json", "{\"id\":\"m:e\",\"health\":2,\"speed\":2}");
        var (_, report, _, _, _) = Load();
        Assert.Contains(report.Warnings, w => w.Contains("エンティティ ID が重複") && w.Contains("の定義を使い"));
    }

    // ---- #408: 未知の texture の警告は、使える模様の名前を出す（「パターン」という言葉を使わない）
    [Fact]
    public void Issue408_UnknownTexturePattern_ListsKnownPatterns()
    {
        Write("blocks", "b.json", "{\"id\":\"m:b\",\"color\":[1,2,3],\"texture\":\"nope\"}");
        var (_, report, _, _, _) = Load();
        var w = Assert.Single(report.Warnings, x => x.Contains("nope"));
        Assert.Contains("使える模様", w);
        Assert.DoesNotContain("パターン", w);
    }
}
