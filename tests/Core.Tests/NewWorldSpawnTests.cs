using SandBox.Core;
using Xunit;

namespace Core.Tests;

// 新しいワールドの初期地点（x=0、z=0 の一番上の空気でないブロックの 1 マス上）を world.json の SpawnX/Y/Z に保存する（設計 2026-12-28 §5）。
public class NewWorldSpawnTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "sbspawn_" + Guid.NewGuid().ToString("N"));
    private string InfoPath => Path.Combine(_dir, "world.json");

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
    }

    private static TerrainOneGenerator Gen(int baseHeight, int amplitude)
    {
        var reg = new BlockRegistry();
        ushort Reg(string n, bool solid) => reg.Register(new BlockDefinition(n, solid, new Color32(1, 2, 3)));
        var settings = new TerrainOneSettings(
            Stone: Reg("base:stone", true), Dirt: Reg("base:dirt", true), Grass: Reg("base:grass", true),
            Water: Reg("base:water", false), Sand: Reg("base:sand", true),
            BaseHeight: baseHeight, Amplitude: amplitude, NoiseCell: 32, SeaLevel: 60, FillerDepth: 3, ShoreBand: 0,
            Ores: Array.Empty<TerrainOre>());
        return new TerrainOneGenerator(settings);
    }

    [Fact]
    public void NewWorld_WritesSpawnFields_EqualToOriginSurface()
    {
        var gen = Gen(baseHeight: 70, amplitude: 0);
        var expected = SpawnFinder.Surface(gen, 4242);
        Assert.Equal(new SpawnPoint(0, 71, 0), expected);

        var info = WorldInfo.ForNewWorld(expected, 4242, 0.5, 74, 0.5, "terrain-1", "fp");

        Assert.Equal(expected.X, info.SpawnX);
        Assert.Equal(expected.Y, info.SpawnY);
        Assert.Equal(expected.Z, info.SpawnZ);

        Directory.CreateDirectory(_dir);
        Assert.True(WorldInfoStore.Save(InfoPath, info).Ok);
        var text = File.ReadAllText(InfoPath);
        Assert.Contains("\"SpawnX\":0", text);
        Assert.Contains("\"SpawnY\":71", text);
        Assert.Contains("\"SpawnZ\":0", text);

        var loaded = WorldInfoStore.Load(InfoPath);
        Assert.Equal(new WorldPos(0, 71, 0), loaded.Info!.Spawn);
    }

    [Fact]
    public void NewWorld_OriginIsWater_SavedSpawnEqualsSpawnFinderStart()
    {
        // 原点の列が水の seed を探す（陸は近くにある）。見つからなければ条件を満たす seed まで走査する
        var gen = Gen(baseHeight: 60, amplitude: 30);
        long seed = -1;
        for (long s = 1; s <= 500 && seed < 0; s++)
        {
            if (gen.SurfaceHeightAt(s, 0, 0) <= gen.SeaLevel && SpawnFinder.Find(gen, s) != SpawnFinder.Surface(gen, s))
                seed = s;
        }
        Assert.True(seed > 0, "原点が水で陸が近い seed が見つからない");

        var start = SpawnFinder.Find(gen, seed);
        Assert.True(start.Y > gen.SeaLevel, "開始位置は水面より高い陸の上であること");

        var info = WorldInfo.ForNewWorld(start, seed, 0.5, 74, 0.5, "terrain-1", "fp");

        Assert.Equal(start.X, info.SpawnX);
        Assert.Equal(start.Y, info.SpawnY);
        Assert.Equal(start.Z, info.SpawnZ);
    }

    [Fact]
    public void OldWorld_WithoutSpawnFields_LoadsWithNoSpawn()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(InfoPath, "{\"Seed\": 1, \"PlayerX\": 0, \"PlayerY\": 5, \"PlayerZ\": 0, \"TickCount\": 10}");

        var r = WorldInfoStore.Load(InfoPath);

        Assert.Equal(WorldInfoLoadStatus.Ok, r.Status);
        Assert.Null(r.Info!.Spawn);
    }
}
