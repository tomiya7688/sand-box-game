using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>terrain-1 の接続: 生成器の名前、新しいワールドの判定と指定、開始位置。</summary>
public class TerrainOneWiringTests
{
    private const ushort Stone = 1, Dirt = 2, Grass = 3, Water = 4, Sand = 5;

    private static TerrainOneGenerator Generator(int baseHeight = 64, int amplitude = 8) => new(new TerrainOneSettings(
        Stone, Dirt, Grass, Water, Sand, baseHeight, amplitude, 32, 60, 3, 0, Array.Empty<TerrainOre>()));

    private static string TempDir() => Directory.CreateTempSubdirectory("sbtest_").FullName;

    [Fact]
    public void TerrainOne_IsKnown_AndDefaultStaysFlat()
    {
        Assert.Equal("terrain-1", WorldGeneratorNames.TerrainOne);
        Assert.Equal("terrain-1", WorldGeneratorNames.Resolve("terrain-1"));
        Assert.Equal(WorldGeneratorNames.Flat, WorldGeneratorNames.Resolve(null));
        Assert.False(WorldGeneratorNames.IsKnown("Terrain-1"));
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData("autosave.json", true)]
    [InlineData("world.json", false)]
    [InlineData("world.json.corrupt-20260101000000", false)]
    [InlineData("chunk_0_0.sbch", false)]
    [InlineData("chunk_-1_2.sbch.corrupt-20260101000000", false)]
    public void IsNew_DependsOnSavedFiles(string? file, bool expected)
    {
        var dir = TempDir();
        try
        {
            if (file != null) File.WriteAllText(Path.Combine(dir, file), "x");
            Assert.Equal(expected, NewWorld.IsNew(dir));
            Assert.True(NewWorld.IsNew(Path.Combine(dir, "missing")));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Theory]
    [InlineData(null, null, false)]
    [InlineData("{\"Generator\":\"terrain-1\"}", "terrain-1", false)]
    [InlineData("{\"Generator\":\"mystery\"}", null, true)]
    [InlineData("{\"Generator\":1}", null, true)]
    [InlineData("{", null, true)]
    public void LoadRequestedGenerator_ReadsKnownNamesOnly(string? json, string? expected, bool warns)
    {
        var dir = TempDir();
        try
        {
            var path = Path.Combine(dir, "new-world.json");
            if (json != null) File.WriteAllText(path, json);
            Assert.Equal(expected, NewWorld.LoadRequestedGenerator(path, out var warning));
            Assert.Equal(warns, warning != null);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Theory]
    [InlineData(1L)]
    [InlineData(42L)]
    [InlineData(12345L)]
    [InlineData(-987654321L)]
    public void Spawn_IsAboveDryGround(long seed)
    {
        var gen = Generator();
        var spawn = SpawnFinder.Find(gen, seed, Water, seaLevel: 60);
        int x = (int)Math.Floor(spawn.X), z = (int)Math.Floor(spawn.Z);
        var pos = ChunkPos.FromWorld(new WorldPos(x, 0, z));
        var chunk = gen.Generate(pos, seed);
        int lx = x - pos.CX * Chunk.SizeXZ, lz = z - pos.CZ * Chunk.SizeXZ;
        int surface = (int)spawn.Y - SpawnFinder.HeightAboveSurface;
        Assert.True(surface >= 60);
        Assert.Contains(chunk.Get(lx, surface, lz), new[] { Grass, Sand });
        for (int y = surface + 1; y < Chunk.Height; y++) Assert.Equal(0, chunk.Get(lx, y, lz));
    }

    [Fact]
    public void Spawn_AllUnderWater_IsAboveWaterAtOrigin()
    {
        var spawn = SpawnFinder.Find(Generator(baseHeight: 30, amplitude: 0), 1, Water, seaLevel: 60, radius: 4);
        Assert.Equal((8.5, 64.0, 8.5), spawn);
    }
}
