using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>版 terrain-2（洞窟あり）の仕様確認。docs/superpowers/specs/2026-12-28-cave-generation-design.md §9 のうち、画面を使わずに確かめられる項目。
/// 値は仕様どおり（未検証の値も含む）。掘る判定は CaveCarver.IsCarved と IsEntranceColumn を正とする。</summary>
public class CaveTerrainTwoTests
{
    private const int SeaLevel = 60;
    private static readonly long[] Seeds = { 1, 42, 12345 };

    private sealed record Ids(ushort Stone, ushort Dirt, ushort Grass, ushort Water, ushort Sand);

    private static Ids Register()
    {
        var reg = new BlockRegistry();
        return new Ids(
            Stone: reg.Register(new BlockDefinition("base:stone", true, new Color32(128, 128, 128))),
            Dirt: reg.Register(new BlockDefinition("base:dirt", true, new Color32(134, 96, 67))),
            Grass: reg.Register(new BlockDefinition("base:grass", true, new Color32(0, 200, 0))),
            Water: reg.Register(new BlockDefinition("base:water", false, new Color32(132, 204, 196))),
            Sand: reg.Register(new BlockDefinition("base:sand", true, new Color32(230, 214, 150))));
    }

    private static TerrainOneSettings Spec(Ids ids, bool caves) => new(
        Stone: ids.Stone, Dirt: ids.Dirt, Grass: ids.Grass, Water: ids.Water, Sand: ids.Sand,
        BaseHeight: 64, Amplitude: 8, NoiseCell: 32, SeaLevel: SeaLevel, FillerDepth: 3, ShoreBand: 0,
        Ores: Array.Empty<TerrainOre>(),
        Caves: caves ? new CaveSettings(new[] { ids.Stone, ids.Dirt, ids.Grass }) : null);

    private static int FloorDiv(int a, int b) => a >= 0 ? a / b : -((-a - 1) / b) - 1;

    /// <summary>洞窟なしの生成結果から、世界座標 (wx, wz) の地表の高さ（空気と水を除く最上段）を求める。</summary>
    private static int Surface(TerrainOneGenerator off, Ids ids, long seed, Dictionary<ChunkPos, Chunk> cache, int wx, int wz)
    {
        int cx = FloorDiv(wx, Chunk.SizeXZ), cz = FloorDiv(wz, Chunk.SizeXZ);
        var p = new ChunkPos(cx, cz);
        if (!cache.TryGetValue(p, out var c)) cache[p] = c = off.Generate(p, seed);
        int lx = wx - cx * Chunk.SizeXZ, lz = wz - cz * Chunk.SizeXZ;
        for (int y = Chunk.Height - 1; y >= 0; y--)
        {
            ushort b = c.Get(lx, y, lz);
            if (b != 0 && b != ids.Water) return y;
        }
        return -1;
    }

    /// <summary>§9: 同じシードと座標からは、何度作っても同じ洞窟のセルになる。</summary>
    [Fact]
    public void CaveFixedSeed_SameCellsTwice()
    {
        var ids = Register();
        var first = new TerrainOneGenerator(Spec(ids, caves: true));
        var second = new TerrainOneGenerator(Spec(ids, caves: true));
        foreach (var seed in Seeds)
        foreach (var pos in new[] { new ChunkPos(0, 0), new ChunkPos(-7, 4), new ChunkPos(12, -9) })
        {
            var a = first.Generate(pos, seed);
            var b = second.Generate(pos, seed);
            for (int y = 0; y < Chunk.Height; y++)
            for (int z = 0; z < Chunk.SizeXZ; z++)
            for (int x = 0; x < Chunk.SizeXZ; x++)
                Assert.Equal(a.Get(x, y, z), b.Get(x, y, z));
        }
    }

    /// <summary>§5: 天井。入口でない列は地表 − 5 まで、入口の列は地表（3×3 の最小値）まで。それより上は掘らない。</summary>
    [Fact]
    public void CaveCeiling_AboveSurfaceMargin_NeverCarved()
    {
        for (int m = 10; m <= 90; m++)
        foreach (var seed in Seeds)
        for (int x = -40; x < 40; x += 7)
        for (int z = -40; z < 40; z += 5)
        {
            Assert.False(CaveCarver.IsCarved(seed, x, m - CaveCarver.SurfaceMargin + 1, z, m, entranceColumn: false));
            Assert.False(CaveCarver.IsCarved(seed, x, m + 1, z, m, entranceColumn: true));
        }
    }

    /// <summary>§5: 入口の列は、3×3 の最小値が水面 + 2 より高いときだけ許す。許される列も必ずある。</summary>
    [Fact]
    public void EntranceColumn_RequiresSurfaceAboveSeaLevelPlusTwo()
    {
        int openings = 0;
        foreach (var seed in Seeds)
        for (int x = -200; x < 200; x++)
        for (int z = -200; z < 200; z += 3)
        {
            Assert.False(CaveCarver.IsEntranceColumn(seed, x, z, SeaLevel + 2, SeaLevel));
            if (CaveCarver.IsEntranceColumn(seed, x, z, 80, SeaLevel)) openings++;
        }
        Assert.True(openings > 0, "入口の列が 1 つも無い（閾値の判定が効いていない）");
    }

    /// <summary>§8: 底（y=0）は掘らない。掘るのは y ≥ 5 だけ。</summary>
    [Fact]
    public void CaveBottomLayer_IsNeverCarved()
    {
        var ids = Register();
        var gen = new TerrainOneGenerator(Spec(ids, caves: true));
        foreach (var seed in Seeds)
        for (int cz = -2; cz <= 2; cz++)
        for (int cx = -2; cx <= 2; cx++)
        {
            var c = gen.Generate(new ChunkPos(cx, cz), seed);
            for (int z = 0; z < Chunk.SizeXZ; z++)
            for (int x = 0; x < Chunk.SizeXZ; x++)
                Assert.Equal(ids.Stone, c.Get(x, 0, z));
        }
    }

    /// <summary>§9: 3 シードで、掘れる範囲の空洞の割合が 3〜15%（この範囲は未検証）。掘れる範囲は y = 5..79 の石・土・草。</summary>
    [Fact]
    public void CaveVolumeFraction_IsBetweenThreeAndFifteenPercent()
    {
        var ids = Register();
        var off = new TerrainOneGenerator(Spec(ids, caves: false));
        var on = new TerrainOneGenerator(Spec(ids, caves: true));
        foreach (var seed in Seeds)
        {
            long diggable = 0, air = 0;
            for (int cz = -8; cz < 8; cz++)
            for (int cx = -8; cx < 8; cx++)
            {
                var a = off.Generate(new ChunkPos(cx, cz), seed);
                var b = on.Generate(new ChunkPos(cx, cz), seed);
                for (int y = 5; y < 80; y++)
                for (int z = 0; z < Chunk.SizeXZ; z++)
                for (int x = 0; x < Chunk.SizeXZ; x++)
                {
                    ushort before = a.Get(x, y, z);
                    if (before != ids.Stone && before != ids.Dirt && before != ids.Grass) continue;
                    diggable++;
                    if (b.Get(x, y, z) == 0) air++;
                }
            }
            double fraction = (double)air / diggable;
            Assert.True(fraction >= 0.03 && fraction <= 0.15, $"seed {seed}: 空洞の割合 {fraction:P1}");
        }
    }

    /// <summary>§9: 16×16 チャンクの範囲に、地表の開口が 1 つ以上ある（シードごとに判定。根拠は未検証）。
    /// 開口は、掘る前の地表の列で、地表と直上の段が両方空気になった列。</summary>
    [Fact]
    public void Openings_ExistForEachSeed()
    {
        var ids = Register();
        var off = new TerrainOneGenerator(Spec(ids, caves: false));
        var on = new TerrainOneGenerator(Spec(ids, caves: true));
        foreach (var seed in Seeds)
        {
            int openings = 0;
            var cache = new Dictionary<ChunkPos, Chunk>();
            for (int cz = -8; cz < 8; cz++)
            for (int cx = -8; cx < 8; cx++)
            {
                var b = on.Generate(new ChunkPos(cx, cz), seed);
                for (int z = 0; z < Chunk.SizeXZ; z++)
                for (int x = 0; x < Chunk.SizeXZ; x++)
                {
                    int h = Surface(off, ids, seed, cache, cx * Chunk.SizeXZ + x, cz * Chunk.SizeXZ + z);
                    if (h < 0 || h + 1 >= Chunk.Height) continue;
                    if (b.Get(x, h, z) == 0 && b.Get(x, h + 1, z) == 0) openings++;
                }
            }
            Assert.True(openings > 0, $"seed {seed}: 開口が 1 つも無い");
        }
    }

    /// <summary>§8: 開始位置は、水面より高く、周囲 3×3 の地表が掘られていない列。足元が固体。</summary>
    [Fact]
    public void SpawnFinder_FootIsSolid_AndSurfaceNotDug()
    {
        var ids = Register();
        var gen = new TerrainOneGenerator(Spec(ids, caves: true));
        foreach (var seed in Seeds)
        {
            var spawn = SpawnFinder.Find(gen, seed);
            Assert.False(gen.IsSurfaceDugAround(seed, spawn.X, spawn.Z));
            int cx = FloorDiv(spawn.X, Chunk.SizeXZ), cz = FloorDiv(spawn.Z, Chunk.SizeXZ);
            var chunk = gen.Generate(new ChunkPos(cx, cz), seed);
            ushort foot = chunk.Get(spawn.X - cx * Chunk.SizeXZ, spawn.Y - 1, spawn.Z - cz * Chunk.SizeXZ);
            Assert.NotEqual((ushort)0, foot);
        }
    }

    /// <summary>§7: 新しいワールドは terrain-2。terrain-1 と保存済みの terrain-1 は洞窟なしのまま。</summary>
    [Fact]
    public void NewWorld_UsesTerrainTwo_AndSavedTerrainOneStays()
    {
        Assert.Equal("terrain-2", WorldGenSelection.Terrain2);
        Assert.Equal(WorldGenSelection.Terrain2,
            WorldGenSelection.Choose(new WorldInfoLoadResult(WorldInfoLoadStatus.Missing, null)));
        Assert.Equal("terrain-1", WorldGenSelection.Choose(new WorldInfoLoadResult(WorldInfoLoadStatus.Ok,
            new WorldInfo(1, 0, 0, 0, 0, "terrain-1"))));
        Assert.True(WorldGeneratorNames.IsKnown("terrain-2"));
    }

    /// <summary>§6: worldgen の JSON の caves.carve は掘るブロックの名前の一覧。節が無ければ null、未知のキーは定義ごと拒否する。</summary>
    [Fact]
    public void WorldGenJson_ReadsCavesCarveList()
    {
        const string withCaves = """
        {"stone":"base:stone","water":"base:water","water_bed":"base:sand","sea_level":60,"noise_cell":32,
         "caves":{"carve":["base:stone","base:dirt","base:grass"]}}
        """;
        var def = WorldGenJson.Parse(withCaves, "base:default", out var error);
        Assert.NotNull(def);
        Assert.Equal("", error);
        Assert.Equal(new[] { "base:stone", "base:dirt", "base:grass" }, def!.CaveCarve);

        const string noCaves = """
        {"stone":"base:stone","water":"base:water","water_bed":"base:sand","sea_level":60,"noise_cell":32}
        """;
        Assert.Null(WorldGenJson.Parse(noCaves, "base:default", out _)!.CaveCarve);

        const string unknown = """
        {"stone":"base:stone","water":"base:water","water_bed":"base:sand","sea_level":60,"noise_cell":32,
         "caves":{"carve":["base:stone"],"density":1}}
        """;
        Assert.Null(WorldGenJson.Parse(unknown, "base:default", out var err2));
        Assert.NotEqual("", err2);
    }
}
