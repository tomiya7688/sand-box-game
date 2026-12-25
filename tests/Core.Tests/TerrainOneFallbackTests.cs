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
    public void QuarantinedWorld_NextLaunch_DoesNotWriteWorldJsonWithoutGenerator()
    {
        var dir = Directory.CreateTempSubdirectory("sbtest_").FullName;
        try
        {
            var path = Path.Combine(dir, "world.json");
            File.WriteAllText(path, "{\"Seed\":1,\"Generator\":\"terrain-1\",");
            WorldInfoStore.Load(path); // 1 回目の起動: 退避する

            var next = WorldInfoStore.Load(path);
            // Main の新規作成と同じく、書いてよいときだけ書く
            if (next.AllowsWrite) WorldInfoStore.Save(path, new WorldInfo(1, 0, 0, 0, 0));

            Assert.False(File.Exists(path), "退避後の次の起動が Generator の無い world.json を書いた");
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void QuarantinedWorld_Warning_SaysFlatAndQuarantinePath()
    {
        var dir = Directory.CreateTempSubdirectory("sbtest_").FullName;
        try
        {
            var path = Path.Combine(dir, "world.json");
            File.WriteAllText(path, "{\"Seed\":1,\"Generator\":\"terrain-1\",");
            var backup = WorldInfoStore.Load(path).BackupPath!;

            var warning = Assert.Single(WorldInfoStore.Load(path).Warnings);

            Assert.Contains("flat で起動", warning);
            Assert.Contains(backup, warning);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void QuarantineDeleted_WithChunks_DoesNotWriteWorldJsonWithoutGenerator()
    {
        var dir = Directory.CreateTempSubdirectory("sbtest_").FullName;
        try
        {
            var path = Path.Combine(dir, "world.json");
            File.WriteAllText(path, "{\"Seed\":1,\"Generator\":\"terrain-1\",");
            var backup = WorldInfoStore.Load(path).BackupPath!;
            File.WriteAllBytes(Path.Combine(dir, "chunk_0_0.sbch"), new byte[] { 1 });
            File.Delete(backup);

            var next = WorldInfoStore.Load(path);
            // Main の保存と同じく、書いてよいときだけ書く
            if (next.AllowsWrite) WorldInfoStore.Save(path, new WorldInfo(1, 0, 0, 0, 0));

            Assert.False(File.Exists(path), "チャンクがあるのに Generator の無い world.json を書いた");
            Assert.Contains("flat で起動", Assert.Single(next.Warnings));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void TerrainOne_MissingBlock_FallsBackToFlatWithWarning()
    {
        var registry = new BlockRegistry();
        foreach (var name in new[] { "stone", "dirt", "grass", "water", "sand", "copper_ore", "gold_ore" })
            registry.Register(new BlockDefinition("base:" + name, true, new Color32(0, 0, 0)));

        IWorldGenerator? generator = null;
        string? warning = null;
        var error = Record.Exception(() =>
            generator = WorldGeneratorSelection.Create(WorldGeneratorNames.TerrainOne, registry, 8, out warning));

        Assert.Null(error);
        Assert.IsType<FlatTerrainGenerator>(generator);
        Assert.Contains("base:iron_ore", warning);
    }
}
