using System.IO;
using SandBox.Core;
using Xunit;

namespace Core.Tests;

// terrain-1 の定義（mods/<ns>/worldgen・ores）の読み込みと検証。値は docs/superpowers/specs/2026-12-26-world-generation-design.md §4・§5.5。
public class WorldGenDataLoadTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "worldgenload_" + Guid.NewGuid().ToString("N"));

    public void Dispose() { try { Directory.Delete(_root, true); } catch (IOException) { } }

    private void Put(string mod, string sub, string file, string text)
    {
        var dir = Path.Combine(_root, mod, sub);
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, file), text);
    }

    private static ModLoader NewLoader(LoadReport report, out WorldGenRegistry worldGen, out OreRegistry ores, out BiomeRegistry biomes)
    {
        // 定義が参照するブロックを登録しておく（読み込み時にブロック参照を検査するため）
        var blocks = new BlockRegistry();
        foreach (var name in new[] { "base:stone", "base:water", "base:sand", "base:iron_ore" })
            blocks.Register(new BlockDefinition(name, true, default));
        var loader = new ModLoader(blocks, new ItemRegistry(), report, new BehaviorRegistry(),
            new AnimationRegistry(), new StructureLibrary(), biomes = new BiomeRegistry());
        worldGen = loader.WorldGen;
        ores = loader.Ores;
        return loader;
    }

    private const string ValidWorldGen = """
        {
          "stone": "base:stone",
          "water": "base:water",
          "water_bed": "base:sand",
          "sea_level": 60,
          "noise_cell": 32,
          "shore_band": 0
        }
        """;

    private const string ValidIron = """
        {
          "block": "base:iron_ore",
          "min_y": 5,
          "max_y": 50,
          "attempts": 8,
          "size": 6
        }
        """;

    [Fact]
    public void ValidWorldGenLoadsWithoutWarnings()
    {
        Put("aaa", "worldgen", "default.json", ValidWorldGen);
        var report = new LoadReport();
        NewLoader(report, out var worldGen, out _, out _).LoadMods(_root);

        Assert.Empty(report.Warnings);
        Assert.True(worldGen.TryGet("aaa:default", out var wg));
        Assert.Equal("base:stone", wg.Stone);
        Assert.Equal("base:water", wg.Water);
        Assert.Equal("base:sand", wg.WaterBed);
        Assert.Equal(60, wg.SeaLevel);
        Assert.Equal(32, wg.NoiseCell);
        Assert.Equal(0, wg.ShoreBand);
    }

    [Fact]
    public void WorldGenMissingSeaLevelWarnsAndIsSkipped()
    {
        Put("aaa", "worldgen", "default.json", """
            {
              "stone": "base:stone",
              "water": "base:water",
              "water_bed": "base:sand",
              "noise_cell": 32
            }
            """);
        var report = new LoadReport();
        NewLoader(report, out var worldGen, out _, out _).LoadMods(_root);

        Assert.Contains(report.Warnings, w => w.Contains("default.json") && w.Contains("sea_level"));
        Assert.False(worldGen.TryGet("aaa:default", out _));
    }

    [Fact]
    public void ValidOreLoadsWithDesignValues()
    {
        Put("aaa", "ores", "iron.json", ValidIron);
        var report = new LoadReport();
        NewLoader(report, out _, out var ores, out _).LoadMods(_root);

        Assert.Empty(report.Warnings);
        var iron = Assert.Single(ores.All);
        Assert.Equal("aaa:iron", iron.Id);
        Assert.Equal("base:iron_ore", iron.Block);
        Assert.Equal(5, iron.MinY);
        Assert.Equal(50, iron.MaxY);
        Assert.Equal(8, iron.Attempts);
        Assert.Equal(6, iron.Size);
    }

    [Theory]
    [InlineData("\"min_y\": 5", "\"min_y\": 0", "min_y")]   // y=0 は掘らない（最下層）
    [InlineData("\"size\": 6", "\"size\": 0", "size")]
    [InlineData("\"size\": 6", "\"size\": 17", "size")]     // 塊は 1 チャンクの幅（16）まで
    [InlineData("\"attempts\": 8", "\"attempts\": -1", "attempts")]
    public void OreOutOfRangeWarnsAndIsSkipped(string original, string bad, string key)
    {
        Put("aaa", "ores", "iron.json", ValidIron.Replace(original, bad));
        var report = new LoadReport();
        NewLoader(report, out _, out var ores, out _).LoadMods(_root);

        Assert.Contains(report.Warnings, w => w.Contains("iron.json") && w.Contains(key));
        Assert.Empty(ores.All);
    }

    [Fact]
    public void OreWithMinAboveMaxWarnsAndIsSkipped()
    {
        Put("aaa", "ores", "iron.json", ValidIron.Replace("\"max_y\": 50", "\"max_y\": 4"));
        var report = new LoadReport();
        NewLoader(report, out _, out var ores, out _).LoadMods(_root);

        Assert.Contains(report.Warnings, w => w.Contains("iron.json"));
        Assert.Empty(ores.All);
    }

    [Fact]
    public void UnknownOreKeyWarnsAndIsSkipped()
    {
        // replace は入れない（置き換えは常に石だけ）。未知のキーは定義ごと拒否する
        Put("aaa", "ores", "iron.json", ValidIron.Replace("\"size\": 6", "\"size\": 6, \"replace\": \"base:stone\""));
        var report = new LoadReport();
        NewLoader(report, out _, out var ores, out _).LoadMods(_root);

        Assert.Contains(report.Warnings, w => w.Contains("iron.json") && w.Contains("replace"));
        Assert.Empty(ores.All);
    }

    [Fact]
    public void RealBaseModHasPlainsWorldGenAndThreeOres()
    {
        var root = Path.Combine(_root, "real");
        CopyDir(Path.Combine(RealModsRoot(), "base"), Path.Combine(root, "base"));
        var report = new LoadReport();
        var blocks = new BlockRegistry();
        var loader = new ModLoader(blocks, new ItemRegistry(), report, new BehaviorRegistry(),
            new AnimationRegistry(), new StructureLibrary(), new BiomeRegistry());
        loader.LoadMods(root);

        Assert.Empty(report.Warnings);
        Assert.True(loader.Biomes.TryGet("base:plains", out _));
        Assert.True(loader.WorldGen.TryGet("base:default", out _));
        Assert.Equal(new[] { "base:copper", "base:gold", "base:iron" }, loader.Ores.All.Select(o => o.Id).ToArray());

        // 実データの ID（stone・dirt・grass・water・sand・各鉱石）が全部引け、terrain-1 の設定が作れる
        var warnings = new List<string>();
        var settings = TerrainOneBuilder.Build(blocks, loader.Biomes, loader.WorldGen, loader.Ores, warnings);
        Assert.Empty(warnings);
        Assert.Equal(3, settings.Ores.Count);
    }

    // 実データ mods/base/ores の銅・金の値を、設計書 §5.5 の表に固定する（表と JSON がずれたら落ちる）
    [Fact]
    public void RealBaseOreJsonMatchesDesignTable55()
    {
        var root = Path.Combine(_root, "real_ores");
        CopyDir(Path.Combine(RealModsRoot(), "base"), Path.Combine(root, "base"));
        var report = new LoadReport();
        var loader = new ModLoader(new BlockRegistry(), new ItemRegistry(), report, new BehaviorRegistry(),
            new AnimationRegistry(), new StructureLibrary(), new BiomeRegistry());
        loader.LoadMods(root);

        Assert.Empty(report.Warnings);

        // §5.5: 銅 | 20 | 55 | 10 | 6
        var copper = loader.Ores.All.Single(o => o.Id == "base:copper");
        Assert.Equal("base:copper_ore", copper.Block);
        Assert.Equal(20, copper.MinY);
        Assert.Equal(55, copper.MaxY);
        Assert.Equal(10, copper.Attempts);
        Assert.Equal(6, copper.Size);

        // §5.5: 金 | 5 | 30 | 2 | 4
        var gold = loader.Ores.All.Single(o => o.Id == "base:gold");
        Assert.Equal("base:gold_ore", gold.Block);
        Assert.Equal(5, gold.MinY);
        Assert.Equal(30, gold.MaxY);
        Assert.Equal(2, gold.Attempts);
        Assert.Equal(4, gold.Size);
    }

    private static string RealModsRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "project.godot"))) dir = dir.Parent;
        Assert.NotNull(dir);
        return Path.Combine(dir!.FullName, "mods");
    }

    private static void CopyDir(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (var f in Directory.GetFiles(from)) File.Copy(f, Path.Combine(to, Path.GetFileName(f)));
        foreach (var d in Directory.GetDirectories(from)) CopyDir(d, Path.Combine(to, Path.GetFileName(d)));
    }
}
