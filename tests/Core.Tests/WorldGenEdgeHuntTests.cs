using SandBox.Core;
using Xunit;

namespace Core.Tests;

// 地形生成の境界を確かめる（発見の記録）。直さない。失敗するテストは発見として残す。
// 対象: シード 0・int.MinValue・int.MaxValue / 世界の端のチャンク / 地表の高さがチャンクの最上段ちょうど / 保存済みの指紋と違う生成器。
public class WorldGenEdgeHuntTests
{
    private static BlockRegistry Blocks(out Dictionary<string, ushort> ids)
    {
        var reg = new BlockRegistry();
        ids = new Dictionary<string, ushort>(StringComparer.Ordinal);
        foreach (var name in new[] { "base:stone", "base:dirt", "base:grass", "base:water", "base:sand",
                     "base:copper_ore", "base:gold_ore", "base:iron_ore" })
        {
            ids[name] = reg.Register(new BlockDefinition(name, true, new Color32(10, 20, 30)));
        }
        return reg;
    }

    private static BiomeRegistry PlainsOnly()
    {
        var biomes = new BiomeRegistry();
        biomes.Register(new BiomeDefinition("base:plains", 0.0, 0.0, 64, 8, "base:grass", "base:dirt", 3, Array.Empty<string>()));
        return biomes;
    }

    private static WorldGenRegistry WorldGenDefault()
    {
        var wg = new WorldGenRegistry();
        wg.Register(new WorldGenDefinition("base:default", "base:stone", "base:water", "base:sand", 60, 32, 0));
        return wg;
    }

    private static OreRegistry Ores()
    {
        var reg = new OreRegistry();
        reg.Register(new OreDefinition("base:copper", "base:copper_ore", 20, 55, 10, 6));
        reg.Register(new OreDefinition("base:gold", "base:gold_ore", 5, 30, 2, 4));
        reg.Register(new OreDefinition("base:iron", "base:iron_ore", 5, 50, 8, 6));
        return reg;
    }

    private static TerrainOneSettings Settings(Dictionary<string, ushort> ids, int baseHeight = 64, int amplitude = 8) => new(
        Stone: ids["base:stone"], Dirt: ids["base:dirt"], Grass: ids["base:grass"], Water: ids["base:water"],
        Sand: ids["base:sand"], BaseHeight: baseHeight, Amplitude: amplitude, NoiseCell: 32, SeaLevel: 60,
        FillerDepth: 3, ShoreBand: 0,
        Ores: new[]
        {
            new TerrainOre(ids["base:copper_ore"], MinY: 20, MaxY: 55, Attempts: 10, Size: 6),
            new TerrainOre(ids["base:gold_ore"], MinY: 5, MaxY: 30, Attempts: 2, Size: 4),
            new TerrainOre(ids["base:iron_ore"], MinY: 5, MaxY: 50, Attempts: 8, Size: 6),
        });

    /// <summary>チャンク内の全ブロックを順に畳んだ値（同一性の比較用）。</summary>
    private static ulong Fingerprint(Chunk c)
    {
        ulong h = 0xCBF29CE484222325UL;
        for (int z = 0; z < Chunk.SizeXZ; z++)
        for (int x = 0; x < Chunk.SizeXZ; x++)
        for (int y = 0; y < Chunk.Height; y++)
        {
            h ^= c.Get(x, y, z);
            h *= 0x100000001B3UL;
        }
        return h;
    }

    /// <summary>局所 (x, z) の一番上の地表（空気と水を除く）の y。水面より下の列は水を飛ばす。</summary>
    private static int TopSolidY(Chunk c, int x, int z, ushort water)
    {
        for (int y = Chunk.Height - 1; y >= 0; y--)
        {
            ushort id = c.Get(x, y, z);
            if (id != 0 && id != water) return y;
        }
        return -1;
    }

    // ---------- シード 0・int.MinValue・int.MaxValue ----------

    [Theory]
    [InlineData(0L)]
    [InlineData((long)int.MinValue)]
    [InlineData((long)int.MaxValue)]
    public void Seed_Boundary_IsDeterministicAndInRange(long seed)
    {
        var blocks = Blocks(out var ids);
        var gen = new TerrainOneGenerator(Settings(ids));
        var a = gen.Generate(new ChunkPos(0, 0), seed);
        var b = gen.Generate(new ChunkPos(0, 0), seed);
        Assert.Equal(Fingerprint(a), Fingerprint(b));
        for (int z = 0; z < Chunk.SizeXZ; z++)
        for (int x = 0; x < Chunk.SizeXZ; x++)
        {
            int top = TopSolidY(a, x, z, ids["base:water"]);
            Assert.InRange(top, 1, Chunk.Height - 2);
            Assert.Equal(ids["base:stone"], a.Get(x, 0, z)); // y=0 は必ず石
        }
    }

    [Fact]
    public void Seed_IntMinAndIntMax_DifferFromSeedZero()
    {
        var blocks = Blocks(out var ids);
        var gen = new TerrainOneGenerator(Settings(ids));
        ulong zero = Fingerprint(gen.Generate(new ChunkPos(3, -4), 0));
        ulong min = Fingerprint(gen.Generate(new ChunkPos(3, -4), int.MinValue));
        ulong max = Fingerprint(gen.Generate(new ChunkPos(3, -4), int.MaxValue));
        Assert.NotEqual(zero, min);
        Assert.NotEqual(zero, max);
        Assert.NotEqual(min, max);
    }

    [Fact]
    public void Seed_IntMinAndIntMax_SurfaceMatchesChunkColumns()
    {
        // 生成したチャンクの地表が、ワールド座標の地表の求め方（SurfaceHeightAt）と一致する
        var blocks = Blocks(out var ids);
        var gen = new TerrainOneGenerator(Settings(ids));
        foreach (var seed in new long[] { int.MinValue, int.MaxValue })
        {
            var chunk = gen.Generate(new ChunkPos(-2, 5), seed);
            for (int z = 0; z < Chunk.SizeXZ; z++)
            for (int x = 0; x < Chunk.SizeXZ; x++)
            {
                int wx = -2 * Chunk.SizeXZ + x, wz = 5 * Chunk.SizeXZ + z;
                Assert.Equal(gen.SurfaceHeightAt(seed, wx, wz), TopSolidY(chunk, x, z, ids["base:water"]));
            }
        }
    }

    // ---------- 世界の端のチャンク ----------

    [Fact]
    public void WorldEdge_LargestRepresentableChunk_GeneratesConsistentSurface()
    {
        // CX = int.MaxValue / 16 は、world の x が int.MaxValue まで収まる最後のチャンク
        var blocks = Blocks(out var ids);
        var gen = new TerrainOneGenerator(Settings(ids));
        int cx = int.MaxValue / Chunk.SizeXZ;
        var chunk = gen.Generate(new ChunkPos(cx, 0), 42);
        for (int z = 0; z < Chunk.SizeXZ; z++)
        for (int x = 0; x < Chunk.SizeXZ; x++)
        {
            int wx = cx * Chunk.SizeXZ + x, wz = z;
            Assert.Equal(gen.SurfaceHeightAt(42, wx, wz), TopSolidY(chunk, x, z, ids["base:water"]));
        }
    }

    [Fact]
    public void WorldEdge_MostNegativeChunk_GeneratesConsistentSurface()
    {
        var blocks = Blocks(out var ids);
        var gen = new TerrainOneGenerator(Settings(ids));
        int cx = int.MinValue / Chunk.SizeXZ;
        var chunk = gen.Generate(new ChunkPos(cx, 0), 42);
        for (int z = 0; z < Chunk.SizeXZ; z++)
        for (int x = 0; x < Chunk.SizeXZ; x++)
        {
            int wx = cx * Chunk.SizeXZ + x, wz = z;
            Assert.Equal(gen.SurfaceHeightAt(42, wx, wz), TopSolidY(chunk, x, z, ids["base:water"]));
        }
    }

    [Fact]
    public void WorldEdge_ChunkBeyondIntRange_ThrowsOverflow()
    {
        // ChunkPos.ToWorldOrigin は checked で OverflowException を投げる。生成器も同じく拒むべき。
        // 現状は CX * 16 が黙って折り返し、int.MinValue（-2^31 ブロック）の端と同じ地形になる。
        var blocks = Blocks(out var ids);
        var gen = new TerrainOneGenerator(Settings(ids));
        Assert.Throws<OverflowException>(() => gen.Generate(new ChunkPos(int.MaxValue / Chunk.SizeXZ + 1, 0), 42));
    }

    [Fact]
    public void WorldEdge_ChunkBeyondIntRange_DoesNotAliasMostNegativeChunk()
    {
        // 2^31 ブロック先のチャンクは、折り返して最も負の端と同じ座標になる。別のチャンクが同じ地形を返してはいけない。
        var blocks = Blocks(out var ids);
        var gen = new TerrainOneGenerator(Settings(ids));
        int wrapped = int.MinValue / Chunk.SizeXZ;
        int beyond = -wrapped; // 2^27 = 134217728
        var a = gen.Generate(new ChunkPos(beyond, 0), 42);
        var b = gen.Generate(new ChunkPos(wrapped, 0), 42);
        // 地表の列だけを比べる（鉱石はチャンク座標の別の番号で決まるため、全体の比較では違いが出てしまう）
        bool sameSurface = Enumerable.Range(0, Chunk.SizeXZ * Chunk.SizeXZ).All(i =>
            TopSolidY(a, i % Chunk.SizeXZ, i / Chunk.SizeXZ, ids["base:water"]) == TopSolidY(b, i % Chunk.SizeXZ, i / Chunk.SizeXZ, ids["base:water"]));
        Assert.False(sameSurface, "2^31 ブロック離れた 2 つのチャンクの地表が同じになった（座標が折り返している）");
    }

    // ---------- 地表の高さがチャンクの最上段ちょうど ----------

    [Fact]
    public void Height_ExactlyChunkTop_SurfaceIsKept()
    {
        // 地表が y = Height - 1（255）ちょうどの列は、そのまま草になるべき
        var blocks = Blocks(out var ids);
        var gen = new TerrainOneGenerator(Settings(ids, baseHeight: Chunk.Height - 1, amplitude: 0));
        Assert.Equal(Chunk.Height - 1, gen.SurfaceHeightAt(7, 0, 0));
        var chunk = gen.Generate(new ChunkPos(0, 0), 7);
        Assert.Equal(ids["base:grass"], chunk.Get(0, Chunk.Height - 1, 0));
    }

    [Fact]
    public void Height_AboveChunkTop_IsClampedBelowTop()
    {
        // 地表が上の端を超えるときは、チャンクの中に収まる最大値（Height - 2）に丸める（コメントどおり）
        var blocks = Blocks(out var ids);
        var gen = new TerrainOneGenerator(Settings(ids, baseHeight: 400, amplitude: 0));
        Assert.Equal(Chunk.Height - 2, gen.SurfaceHeightAt(7, 0, 0));
        var chunk = gen.Generate(new ChunkPos(0, 0), 7);
        Assert.Equal(0, chunk.Get(0, Chunk.Height - 1, 0));
    }

    // ---------- 保存済みの指紋と違う生成器 ----------

    [Fact]
    public void SavedFingerprintDiffers_WarnsAndKeepsStoredValue()
    {
        var blocks = Blocks(out var ids);
        var warnings = new List<string>();
        const string stored = "0123456789abcdef";
        var start = TerrainOneStart.Create(blocks, PlainsOnly(), WorldGenDefault(), Ores(), 1, stored, warnings,
            WorldGenSelection.Terrain2);
        Assert.Equal(stored, start.Fingerprint);
        Assert.Single(warnings);
        Assert.Contains("指紋", warnings[0]);
    }

    [Fact]
    public void SavedFingerprintMatches_NoWarning()
    {
        var blocks = Blocks(out _);
        var first = new List<string>();
        var start = TerrainOneStart.Create(blocks, PlainsOnly(), WorldGenDefault(), Ores(), 1, null, first,
            WorldGenSelection.Terrain2);
        var second = new List<string>();
        TerrainOneStart.Create(blocks, PlainsOnly(), WorldGenDefault(), Ores(), 1, start.Fingerprint, second,
            WorldGenSelection.Terrain2);
        Assert.Empty(second);
    }

    [Fact]
    public void SavedTerrainOneWorld_IsNotSelectedAsTerrainTwo()
    {
        // 保存された生成器が terrain-1 の世界は、指紋の違いに関係なく terrain-1 のまま（洞窟を後から足さない）
        var load = new WorldInfoLoadResult(WorldInfoLoadStatus.Ok,
            new WorldInfo(1, 0, 0, 0, 0, WorldGenSelection.Terrain1, null, "ffffffffffffffff"));
        Assert.Equal(WorldGenSelection.Terrain1, WorldGenSelection.Choose(load));
    }

    [Fact]
    public void SavedFingerprintDiffers_SelectionIgnoresFingerprint()
    {
        // 指紋は選択に使わない（警告だけ）。terrain-2 の世界は指紋が違っても terrain-2 を選ぶ
        var load = new WorldInfoLoadResult(WorldInfoLoadStatus.Ok,
            new WorldInfo(1, 0, 0, 0, 0, WorldGenSelection.Terrain2, null, "0000000000000000"));
        Assert.Equal(WorldGenSelection.Terrain2, WorldGenSelection.Choose(load));
    }
}
