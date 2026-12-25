using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>読めない world.json と、terrain-1 のブロックが足りないときの扱い。</summary>
public class TerrainOneFallbackTests
{
    [Fact]
    public void CorruptWorldJson_IsNotReplacedByOneWithoutGenerator()
    {
        var dir = Directory.CreateTempSubdirectory("sbtest_").FullName;
        try
        {
            var path = Path.Combine(dir, "world.json");
            const string corrupt = "{\"Seed\":1,\"Generator\":\"terrain-1\",";
            File.WriteAllText(path, corrupt);

            var load = WorldInfoStore.Load(path);
            // Main の保存と同じく、書いてよいときだけ書く
            if (load.AllowsWrite) WorldInfoStore.Save(path, new WorldInfo(1, 0, 0, 0, 0));

            Assert.Equal(WorldInfoLoadStatus.Unreadable, load.Status);
            Assert.False(File.Exists(path));
            Assert.Equal(corrupt, File.ReadAllText(load.BackupPath!));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void TerrainOne_MissingBlock_FallsBackToFlatWithWarning()
    {
        var registry = new BlockRegistry();
        foreach (var name in new[] { "stone", "dirt", "grass", "water", "sand", "copper_ore", "gold_ore" })
            registry.Register(new BlockDefinition("base:" + name, true, new Color32(0, 0, 0)));

        var generator = WorldGeneratorSelection.Create(WorldGeneratorNames.TerrainOne, registry, 8, out var warning);

        Assert.IsType<FlatTerrainGenerator>(generator);
        Assert.Contains("base:iron_ore", warning);
    }
}
