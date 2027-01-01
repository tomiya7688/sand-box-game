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
}
