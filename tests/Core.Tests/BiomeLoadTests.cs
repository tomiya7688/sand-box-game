using System.IO;
using SandBox.Core;
using Xunit;

namespace Core.Tests;

// バイオームの読み込みと検証（mods/<ns>/biomes/*.json）。地形生成はまだ使わない。
public class BiomeLoadTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "biomeload_" + Guid.NewGuid().ToString("N"));

    public void Dispose() { try { Directory.Delete(_root, true); } catch (IOException) { } }

    private void Put(string mod, string file, string text)
    {
        var dir = Path.Combine(_root, mod, "biomes");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, file), text);
    }

    private (LoadReport Report, BiomeRegistry Biomes) Load()
    {
        var report = new LoadReport();
        var biomes = new BiomeRegistry();
        // 定義が参照するブロックを登録しておく（読み込み時にブロック参照を検査するため）
        var blocks = new BlockRegistry();
        foreach (var name in new[] { "base:grass", "base:dirt", "base:tall_grass" })
            blocks.Register(new BlockDefinition(name, true, default));
        new ModLoader(blocks, new ItemRegistry(), report, new BehaviorRegistry(),
            new AnimationRegistry(), new StructureLibrary(), biomes).LoadMods(_root);
        return (report, biomes);
    }

    private const string Valid = """
        {
          "temperature": 0.5,
          "humidity": -0.25,
          "base_height": 64,
          "amplitude": 8,
          "top": "base:grass",
          "filler": "base:dirt",
          "filler_depth": 3,
          "plants": ["base:tall_grass"]
        }
        """;

    [Fact]
    public void ValidBiomeLoadsWithoutWarnings()
    {
        Put("aaa", "plains.json", Valid);

        var (report, biomes) = Load();

        Assert.Empty(report.Warnings);
        Assert.True(biomes.TryGet("aaa:plains", out var b));
        Assert.Equal(0.5, b.Temperature);
        Assert.Equal(-0.25, b.Humidity);
        Assert.Equal(64, b.BaseHeight);
        Assert.Equal(8, b.Amplitude);
        Assert.Equal("base:grass", b.Top);
        Assert.Equal("base:dirt", b.Filler);
        Assert.Equal(3, b.FillerDepth);
        Assert.Equal(new[] { "base:tall_grass" }, b.Plants);
    }

    [Fact]
    public void MissingRequiredKeyWarnsAndIsSkipped()
    {
        Put("aaa", "broken.json", """
            {
              "temperature": 0.5,
              "base_height": 64,
              "top": "base:grass",
              "filler": "base:dirt"
            }
            """);

        var (report, biomes) = Load();

        Assert.Contains(report.Warnings, w => w.Contains("broken.json") && w.Contains("humidity"));
        Assert.False(biomes.TryGet("aaa:broken", out _));
    }

    [Fact]
    public void TemperatureOutOfRangeWarnsAndIsSkipped()
    {
        Put("aaa", "hot.json", Valid.Replace("\"temperature\": 0.5", "\"temperature\": 1.5"));

        var (report, biomes) = Load();

        Assert.Contains(report.Warnings, w => w.Contains("hot.json") && w.Contains("temperature"));
        Assert.False(biomes.TryGet("aaa:hot", out _));
    }
}
