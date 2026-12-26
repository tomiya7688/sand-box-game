using SandBox.Core;
using Xunit;

namespace Core.Tests;

// 新しいワールドは terrain-2、生成器の欄が無い既存のワールドは flat（設計 §5.1〜§5.3）。
public sealed class WorldGenWiringTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("wgwire").FullName;
    private string InfoPath => Path.Combine(_dir, "world.json");

    public void Dispose() => Directory.Delete(_dir, true);

    [Fact]
    public void NewWorldIsTerrainTwoAndStaysSoAfterSave()
    {
        var first = WorldGenSelection.Choose(WorldInfoStore.Load(InfoPath));
        Assert.Equal("terrain-2", first);
        Assert.True(WorldInfoStore.Save(InfoPath, new WorldInfo(1, 0, 70, 0, 0, first, null, "abc")).Ok);

        var load = WorldInfoStore.Load(InfoPath);
        Assert.Empty(load.Warnings);
        Assert.Equal("abc", load.Info!.GeneratorFingerprint);
        Assert.Equal("terrain-2", WorldGeneratorNames.Resolve(WorldGenSelection.Choose(load)));
    }

    [Fact]
    public void OldWorldWithoutGeneratorIsFlat()
    {
        File.WriteAllText(InfoPath, """{"Seed":1,"PlayerX":0,"PlayerY":12,"PlayerZ":0,"TickCount":0}""");
        Assert.Equal(WorldGeneratorNames.Flat, WorldGenSelection.Choose(WorldInfoStore.Load(InfoPath)));
    }

    [Fact]
    public void OnlyCorruptChunkBackupsIsNotANewWorld()
    {
        File.WriteAllText(Path.Combine(_dir, "chunk_0_0.sbch.corrupt-20260101000000"), "x");
        var load = WorldInfoStore.Load(InfoPath);
        Assert.Equal(WorldGeneratorNames.Flat, WorldGenSelection.Choose(load));
        Assert.NotNull(load.ChunkSaveRefusedReason);
    }

    private static TerrainOneStart Start(long seed, string? stored, List<string> warnings)
    {
        var blocks = new BlockRegistry();
        foreach (var n in new[] { "base:stone", "base:dirt", "base:grass", "base:water", "base:sand" })
            blocks.Register(new BlockDefinition(n, true, new Color32(1, 2, 3)));
        var biomes = new BiomeRegistry();
        biomes.Register(new BiomeDefinition("base:plains", 0, 0, 64, 8, "base:grass", "base:dirt", 3, Array.Empty<string>()));
        var worldGen = new WorldGenRegistry();
        worldGen.Register(new WorldGenDefinition("base:default", "base:stone", "base:water", "base:sand", 60, 32, 0));
        return TerrainOneStart.Create(blocks, biomes, worldGen, new OreRegistry(), seed, stored, warnings);
    }

    [Fact]
    public void StartGivesSpawnFromFinderAndCurrentFingerprint()
    {
        var warnings = new List<string>();
        var start = Start(12345, null, warnings);
        Assert.Equal(SpawnFinder.Find(start.Generator, 12345), start.Spawn);
        Assert.Equal(16, start.Fingerprint.Length);
        Assert.Empty(warnings);
    }

    [Fact]
    public void StartKeepsStoredFingerprintAndWarnsOnMismatch()
    {
        var warnings = new List<string>();
        Assert.Equal("0000000000000000", Start(1, "0000000000000000", warnings).Fingerprint);
        Assert.Single(warnings);
    }

    [Fact]
    public void StartFailsWithoutDefinitions() =>
        Assert.Throws<InvalidOperationException>(() => TerrainOneStart.Create(new BlockRegistry(), new BiomeRegistry(),
            new WorldGenRegistry(), new OreRegistry(), 1, null, new List<string>()));
}
