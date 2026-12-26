using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>TerrainOneGenerator への洞窟の接続（docs/superpowers/specs/2026-12-29-cave-generation-design.md §1・§2・§4・§5）。
/// (a) Caves 省略時の出力は、接続前の生成器の出力と 1 セルも変わらない（接続前の値は接続前のコードで記録した FNV-1a）。
/// (b) Caves 指定時は、CaveCarver.IsCarved が真のセルだけ空気になり、他のセルは掘らない場合と同じ。</summary>
public class TerrainOneCaveTests
{
    private sealed record Ids(ushort Stone, ushort Dirt, ushort Grass, ushort Water, ushort Sand,
        ushort IronOre, ushort CopperOre, ushort GoldOre);

    private static BlockRegistry MakeRegistry(out Ids ids)
    {
        var reg = new BlockRegistry();
        ids = new Ids(
            Stone: reg.Register(new BlockDefinition("base:stone", true, new Color32(128, 128, 128))),
            Dirt: reg.Register(new BlockDefinition("base:dirt", true, new Color32(134, 96, 67))),
            Grass: reg.Register(new BlockDefinition("base:grass", true, new Color32(0, 200, 0))),
            Water: reg.Register(new BlockDefinition("base:water", false, new Color32(132, 204, 196))),
            Sand: reg.Register(new BlockDefinition("base:sand", true, new Color32(230, 214, 150))),
            IronOre: reg.Register(new BlockDefinition("base:iron_ore", true, new Color32(136, 128, 122))),
            CopperOre: reg.Register(new BlockDefinition("base:copper_ore", true, new Color32(132, 124, 116))),
            GoldOre: reg.Register(new BlockDefinition("base:gold_ore", true, new Color32(140, 136, 120))));
        return reg;
    }

    /// <summary>spec §4・§5.5 の値（TerrainOneGeneratorTests と同じ）。</summary>
    private static TerrainOneSettings Spec(Ids ids) => new(
        Stone: ids.Stone, Dirt: ids.Dirt, Grass: ids.Grass, Water: ids.Water, Sand: ids.Sand,
        BaseHeight: 64, Amplitude: 8, NoiseCell: 32, SeaLevel: 60, FillerDepth: 3, ShoreBand: 0,
        Ores: new[]
        {
            new TerrainOre(ids.CopperOre, MinY: 20, MaxY: 55, Attempts: 10, Size: 6),
            new TerrainOre(ids.GoldOre, MinY: 5, MaxY: 30, Attempts: 2, Size: 4),
            new TerrainOre(ids.IronOre, MinY: 5, MaxY: 50, Attempts: 8, Size: 6),
        });

    /// <summary>掘ってよい一覧は石・土・草（design §2）。</summary>
    private static CaveSettings CaveList(Ids ids) => new(new[] { ids.Stone, ids.Dirt, ids.Grass });

    /// <summary>接続前（Caves を足す前）の生成器で記録した値。チャンクの 16×16×256 を z,x,y の順に FNV-1a で畳んだもの。
    /// seed と (cx, cz) の組。負の座標を含む。</summary>
    private static readonly (long seed, int cx, int cz, ulong fnv)[] Baseline =
    {
        (1, 0, 0, 0xC588097C54CD502EUL),
        (1, -1, -1, 0x9174FAB4976BB1FBUL),
        (1, -7, 4, 0x89867BE04B1E6265UL),
        (1, 12, -9, 0x32EE781CC2A08EB5UL),
        (1, -30, -30, 0x93901C63E4829C23UL),
        (1, 3, 3, 0xFF9B0E089DFC4A57UL),
        (42, 0, 0, 0x4AFDB8172D3F5999UL),
        (42, -1, -1, 0xF82F8B8BFA3E9112UL),
        (42, -7, 4, 0xC8A7AAD4A0CDBADFUL),
        (42, 12, -9, 0x722BF21DF072701CUL),
        (42, -30, -30, 0x167CB33E79C352BDUL),
        (42, 3, 3, 0x377E89FC240D4FC1UL),
        (12345, 0, 0, 0xC26134A7F1112381UL),
        (12345, -1, -1, 0x46F08411DBE7EBF9UL),
        (12345, -7, 4, 0xD9B3A12001DC9C8FUL),
        (12345, 12, -9, 0x2E75DF05F806E4BCUL),
        (12345, -30, -30, 0x663E9CECF4A1834DUL),
        (12345, 3, 3, 0x902E7E3C47F85373UL),
        (-987654321L, 0, 0, 0xCFE6FCC3E733914EUL),
        (-987654321L, -1, -1, 0x7670B3B713701E35UL),
        (-987654321L, -7, 4, 0xE7171BDC854EF3C9UL),
        (-987654321L, 12, -9, 0x7E11C8E5BC388D5EUL),
        (-987654321L, -30, -30, 0x7EABEE9482A8D2D7UL),
        (-987654321L, 3, 3, 0x86E104686B61A79DUL),
    };

    private static ulong Fnv(Chunk chunk)
    {
        ulong h = 1469598103934665603UL;
        for (int z = 0; z < Chunk.SizeXZ; z++)
        for (int x = 0; x < Chunk.SizeXZ; x++)
        for (int y = 0; y < Chunk.Height; y++)
        {
            h ^= chunk.Get(x, y, z);
            h *= 1099511628211UL;
        }
        return h;
    }

    [Fact]
    public void CavesOmitted_OutputMatchesBeforeConnection()
    {
        MakeRegistry(out var ids);
        var gen = new TerrainOneGenerator(Spec(ids));
        foreach (var (seed, cx, cz, fnv) in Baseline)
            Assert.Equal(fnv, Fnv(gen.Generate(new ChunkPos(cx, cz), seed)));
    }

    [Fact]
    public void CavesEnabled_CarvedCellsAreAir_OtherCellsUnchanged_AndSomeAreCarved()
    {
        MakeRegistry(out var ids);
        var off = new TerrainOneGenerator(Spec(ids));
        var on = new TerrainOneGenerator(Spec(ids) with { Caves = CaveList(ids) });
        var seeds = new long[] { 1, 42, 12345 };
        var positions = new[]
        {
            new ChunkPos(0, 0), new ChunkPos(-1, -1), new ChunkPos(-7, 4),
            new ChunkPos(12, -9), new ChunkPos(-30, -30), new ChunkPos(3, 3),
        };
        var oreIds = new HashSet<ushort> { ids.IronOre, ids.CopperOre, ids.GoldOre };
        int carved = 0;

        foreach (var seed in seeds)
        {
            // 地表の高さは、洞窟なしの出力の最上部（空気と水を除く）から求める。周囲のチャンクも必要。
            var cache = new Dictionary<ChunkPos, Chunk>();
            Chunk Off(ChunkPos p)
            {
                if (!cache.TryGetValue(p, out var c)) cache[p] = c = off.Generate(p, seed);
                return c;
            }
            int Surface(int wx, int wz)
            {
                int cx = wx >= 0 ? wx / Chunk.SizeXZ : -((-wx - 1) / Chunk.SizeXZ) - 1;
                int cz = wz >= 0 ? wz / Chunk.SizeXZ : -((-wz - 1) / Chunk.SizeXZ) - 1;
                var c = Off(new ChunkPos(cx, cz));
                int lx = wx - cx * Chunk.SizeXZ, lz = wz - cz * Chunk.SizeXZ;
                for (int y = Chunk.Height - 1; y >= 0; y--)
                {
                    ushort b = c.Get(lx, y, lz);
                    if (b != 0 && b != ids.Water) return y;
                }
                return -1;
            }

            foreach (var pos in positions)
            {
                var a = off.Generate(pos, seed);
                var b = on.Generate(pos, seed);
                int baseWx = pos.CX * Chunk.SizeXZ, baseWz = pos.CZ * Chunk.SizeXZ;

                for (int z = 0; z < Chunk.SizeXZ; z++)
                for (int x = 0; x < Chunk.SizeXZ; x++)
                {
                    int min3 = int.MaxValue;
                    for (int dz = -1; dz <= 1; dz++)
                    for (int dx = -1; dx <= 1; dx++)
                        min3 = Math.Min(min3, Surface(baseWx + x + dx, baseWz + z + dz));

                    for (int y = 0; y < Chunk.Height; y++)
                    {
                        bool entrance = CaveCarver.IsEntranceColumn(seed, baseWx + x, baseWz + z, min3, 60);
                        bool expectCarved = CaveCarver.IsCarved(seed, baseWx + x, y, baseWz + z, min3, entrance);
                        if (expectCarved)
                        {
                            carved++;
                            Assert.Equal((ushort)0, b.Get(x, y, z));
                            // 掘る前はどの石・土・草・鉱石か（水・砂は一覧に無い）
                            ushort before = a.Get(x, y, z);
                            // 入口の列では地表（草・土）も掘る（spec 2026-12-28 §5・§6）
                            Assert.True(before == ids.Stone || before == ids.Dirt || before == ids.Grass || oreIds.Contains(before),
                                $"carved cell at ({baseWx + x},{y},{baseWz + z}) was block {before}");
                        }
                        else
                        {
                            Assert.Equal(a.Get(x, y, z), b.Get(x, y, z));
                        }
                    }
                }
            }
        }

        Assert.True(carved > 0, "テスト範囲で 1 セルも掘られていない（テストが空振りしている）");
    }

    /// <summary>spec §4・§5: 掘ってよい一覧の内容に関係なく、最下層は掘らない。</summary>
    [Fact]
    public void CavesEnabled_BottomLayerIsAlwaysStone()
    {
        MakeRegistry(out var ids);
        var on = new TerrainOneGenerator(Spec(ids) with { Caves = CaveList(ids) });
        foreach (var (seed, cx, cz, _) in Baseline)
        {
            var chunk = on.Generate(new ChunkPos(cx, cz), seed);
            for (int z = 0; z < Chunk.SizeXZ; z++)
            for (int x = 0; x < Chunk.SizeXZ; x++)
                Assert.Equal(ids.Stone, chunk.Get(x, 0, z));
        }
    }

    /// <summary>spec §5: チャンクを生成する順を変えても同じ結果になる。</summary>
    [Fact]
    public void CavesEnabled_GenerationOrderDoesNotChangeOutput()
    {
        MakeRegistry(out var ids);
        var settings = Spec(ids) with { Caves = CaveList(ids) };
        var forward = new TerrainOneGenerator(settings);
        var backward = new TerrainOneGenerator(settings);
        var expected = Baseline.Select(b => Fnv(forward.Generate(new ChunkPos(b.cx, b.cz), b.seed))).ToArray();
        var actual = Baseline.Reverse().Select(b => Fnv(backward.Generate(new ChunkPos(b.cx, b.cz), b.seed)))
            .Reverse().ToArray();
        Assert.Equal(expected, actual);
    }

    /// <summary>spec §5: 水と洞窟の空気は面で接しない（チャンクの境界をまたぐ面も調べる）。
    /// 海面を高くして、水のある列を多くする。</summary>
    [Fact]
    public void CavesEnabled_WaterNeverTouchesCaveAirByFace()
    {
        MakeRegistry(out var ids);
        var spec = Spec(ids) with { SeaLevel = 70 };
        var off = new TerrainOneGenerator(spec);
        var on = new TerrainOneGenerator(spec with { Caves = CaveList(ids) });
        const int radius = 3;
        var dirs = new[] { (1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1) };
        int carved = 0, water = 0;

        foreach (var seed in new long[] { 1, 42, 12345 })
        {
            var a = new Dictionary<(int, int), Chunk>();
            var b = new Dictionary<(int, int), Chunk>();
            for (int cz = -radius; cz <= radius; cz++)
            for (int cx = -radius; cx <= radius; cx++)
            {
                a[(cx, cz)] = off.Generate(new ChunkPos(cx, cz), seed);
                b[(cx, cz)] = on.Generate(new ChunkPos(cx, cz), seed);
            }

            const int min = -radius * Chunk.SizeXZ, max = (radius + 1) * Chunk.SizeXZ;
            static ushort Get(Dictionary<(int, int), Chunk> map, int x, int y, int z)
                => map[(x >> 4, z >> 4)].Get(x & 15, y, z & 15);

            for (int z = min; z < max; z++)
            for (int x = min; x < max; x++)
            for (int y = 1; y < spec.SeaLevel; y++)
            {
                if (Get(b, x, y, z) == ids.Water) water++;
                if (Get(b, x, y, z) != 0 || Get(a, x, y, z) == 0) continue; // 洞窟で空気になったセルだけ
                carved++;
                foreach (var (dx, dy, dz) in dirs)
                {
                    int nx = x + dx, nz = z + dz;
                    if (nx < min || nx >= max || nz < min || nz >= max) continue;
                    Assert.NotEqual(ids.Water, Get(b, nx, y + dy, nz));
                }
            }
        }

        Assert.True(carved > 0 && water > 0, "洞窟か水が無く、テストが空振りしている");
    }
}
