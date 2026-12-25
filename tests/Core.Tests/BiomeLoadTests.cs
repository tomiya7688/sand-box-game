using System.IO;
using SandBox.Core;
using Xunit;

namespace Core.Tests;

// バイオームの読込と検証（mods/<ns>/biomes/*.json）。地形生成はまだ使わない。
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
        new ModLoader(new BlockRegistry(), new ItemRegistry(), report, new BehaviorRegistry(),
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

    // 範囲外の値は黙って丸めず、警告を出してそのキーだけ base:plains の値にする（base_height 64、amplitude 8、filler_depth 3）
    [Theory]
    [InlineData("base_height", 0, 64)]
    [InlineData("base_height", 255, 64)]
    [InlineData("amplitude", -1, 8)]
    [InlineData("amplitude", 255, 8)]
    [InlineData("filler_depth", 255, 3)]
    public void OutOfRangeTerrainValueWarnsAndFallsBack(string key, int bad, int fallback)
    {
        var json = "{\"temperature\":0,\"humidity\":0,\"top\":\"t:a\",\"filler\":\"t:b\""
            + (key == "base_height" ? "" : ",\"base_height\":100") + ",\"" + key + "\":" + bad + "}";
        Put("aaa", "x.json", json);

        var (report, biomes) = Load();

        Assert.Single(report.Warnings, w => w.Contains("x.json") && w.Contains(key));
        Assert.True(biomes.TryGet("aaa:x", out var b));
        Assert.Equal(fallback, key switch { "base_height" => b.BaseHeight, "amplitude" => b.Amplitude, _ => b.FillerDepth });
    }

    [Theory]
    [InlineData(1, 0, 0)]
    [InlineData(254, 254, 254)]
    public void TerrainValuesAtRangeLimitsLoadAsWritten(int height, int amplitude, int depth)
    {
        Put("aaa", "x.json", Valid.Replace("\"base_height\": 64", $"\"base_height\": {height}")
            .Replace("\"amplitude\": 8", $"\"amplitude\": {amplitude}")
            .Replace("\"filler_depth\": 3", $"\"filler_depth\": {depth}"));

        var (report, biomes) = Load();

        Assert.Empty(report.Warnings);
        Assert.True(biomes.TryGet("aaa:x", out var b));
        Assert.Equal((height, amplitude, depth), (b.BaseHeight, b.Amplitude, b.FillerDepth));
    }
}
