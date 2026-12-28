using System.IO;
using System.Text.Json;
using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>Issue #529: 地形ノイズ生成器の地表ブロック名（石・土・草）は worldgen JSON の surface 節から渡す。
/// C# に ID を書かない（CLAUDE.md §8b）。既定の値は mods/base/worldgen/default.json にだけ置く。</summary>
public class NoiseTerrainGeneratorSurfaceTests
{
    private static string RealModsRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "project.godot"))) dir = dir.Parent;
        Assert.NotNull(dir);
        return Path.Combine(dir!.FullName, "mods");
    }

    [Fact]
    public void RealBaseWorldGen_SurfaceNames_EqualJsonValues()
    {
        var modsRoot = RealModsRoot();
        var blocks = new BlockRegistry();
        var loader = new ModLoader(blocks, new ItemRegistry(), new LoadReport(), new BehaviorRegistry(), new AnimationRegistry());
        loader.LoadMods(modsRoot);

        Assert.True(loader.WorldGen.TryGet("base:default", out var wg));
        Assert.NotNull(wg.Surface);

        // JSON の値はパーサを通さず生で読み、それと生成器の名前を比べる
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(modsRoot, "base", "worldgen", "default.json")));
        var surface = doc.RootElement.GetProperty("surface");

        var gen = new NoiseTerrainGenerator(blocks, wg.Surface!.Stone, wg.Surface.Dirt, wg.Surface.Grass);

        Assert.Equal(surface.GetProperty("stone").GetString(), gen.StoneName);
        Assert.Equal(surface.GetProperty("dirt").GetString(), gen.DirtName);
        Assert.Equal(surface.GetProperty("grass").GetString(), gen.GrassName);
    }

    [Fact]
    public void MissingSurfaceName_ThrowsArgumentExceptionNamingTheParameter()
    {
        var reg = new BlockRegistry();
        reg.Register(new BlockDefinition("base:stone", true, new Color32(1, 2, 3)));
        reg.Register(new BlockDefinition("base:dirt", true, new Color32(1, 2, 3)));
        reg.Register(new BlockDefinition("base:grass", true, new Color32(1, 2, 3)));

        var ex = Assert.Throws<ArgumentException>(() => new NoiseTerrainGenerator(reg, null!, "base:dirt", "base:grass"));
        Assert.Equal("stoneName", ex.ParamName);
    }
}
