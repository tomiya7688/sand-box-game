using SandBox.Core;
using Xunit;

namespace Core.Tests;

// MOD 読込の境界入力で、警告の約束と結果が食い違わないことを確かめる。
public class ModLoaderBoundaryHuntTests : IDisposable
{
    private readonly string _tmp = Path.Combine(Path.GetTempPath(), "modBoundary_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_tmp)) Directory.Delete(_tmp, true);
    }

    // BiomeJson / OreJson と同じく、任意キーの null は「省略と同じ扱い」にして警告を 1 件残す（Issue #60）。
    // worldgen の caves だけは、警告で「省略と同じ扱いにします」と言いながら、型の検査で定義ごと捨てられる。
    [Fact]
    public void WorldGen_CavesNull_IsTreatedAsOmittedAsTheWarningSays()
    {
        var dir = Path.Combine(_tmp, "m", "worldgen");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "g.json"),
            "{\"stone\":\"m:stone\",\"water\":\"m:water\",\"water_bed\":\"m:sand\",\"sea_level\":60,\"noise_cell\":32,\"caves\":null}");

        var report = new LoadReport();
        var loader = new ModLoader(new BlockRegistry(), new ItemRegistry(), report);
        loader.LoadMods(_tmp);

        Assert.True(loader.WorldGen.TryGet("m:g", out var def), string.Join("\n", report.Warnings));
        Assert.Null(def.CaveCarve);
        Assert.Contains(report.Warnings, w => w.Contains("caves") && w.Contains("省略"));
    }
}
