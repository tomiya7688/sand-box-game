using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>terrain-1（TerrainOneGenerator）: 決定論、y=0 は石、地表の範囲（56〜71）、水面 60 より下の水、鉱石は石の中だけ。
/// 値は docs/superpowers/specs/2026-12-26-world-generation-design.md §4・§5 のとおり。</summary>
public class TerrainOneGeneratorTests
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

    /// <summary>spec §4・§5.5 の値。ブロック ID と数値は呼び出し側が渡す。</summary>
    private static TerrainOneSettings Spec(Ids ids) => new(
        Stone: ids.Stone, Dirt: ids.Dirt, Grass: ids.Grass, Water: ids.Water, Sand: ids.Sand,
        BaseHeight: 64, Amplitude: 8, NoiseCell: 32, SeaLevel: 60, FillerDepth: 3, ShoreBand: 0,
        Ores: new[]
        {
            new TerrainOre(ids.CopperOre, MinY: 20, MaxY: 55, Attempts: 10, Size: 6),
            new TerrainOre(ids.GoldOre, MinY: 5, MaxY: 30, Attempts: 2, Size: 4),
            new TerrainOre(ids.IronOre, MinY: 5, MaxY: 50, Attempts: 8, Size: 6),
        });

    private static TerrainOneGenerator MakeGenerator(out Ids ids)
    {
        MakeRegistry(out ids);
        return new TerrainOneGenerator(Spec(ids));
    }

    /// <summary>列 (x, z) の地表の y（空気と水を除いて最も高いブロック）。無ければ -1。</summary>
    private static int SurfaceY(Chunk chunk, int x, int z, Ids ids)
    {
        for (int y = Chunk.Height - 1; y >= 0; y--)
        {
            ushort b = chunk.Get(x, y, z);
            if (b != 0 && b != ids.Water) return y;
        }
        return -1;
    }

    private static readonly ChunkPos[] Samples =
    {
        new(0, 0), new(3, 3), new(-1, -1), new(-7, 4), new(12, -9), new(-30, -30),
    };

    private static readonly long[] Seeds = { 1, 42, 12345, -987654321L };

    [Fact]
    public void SameSeedAndPosition_ProduceSameBlocks()
    {
        var gen = MakeGenerator(out _);
        foreach (var pos in Samples)
        {
            var a = gen.Generate(pos, 12345);
            var b = gen.Generate(pos, 12345);
            for (int z = 0; z < Chunk.SizeXZ; z++)
            for (int x = 0; x < Chunk.SizeXZ; x++)
            for (int y = 0; y < Chunk.Height; y++)
                Assert.Equal(a.Get(x, y, z), b.Get(x, y, z));
        }
    }

    [Fact]
    public void GenerationOrder_DoesNotChangeResult()
    {
        var gen = MakeGenerator(out _);

        var firstA = gen.Generate(new ChunkPos(0, 0), 7);
        _ = gen.Generate(new ChunkPos(-5, 2), 7);
        _ = gen.Generate(new ChunkPos(9, 9), 7);
        var secondA = gen.Generate(new ChunkPos(0, 0), 7);

        for (int z = 0; z < Chunk.SizeXZ; z++)
        for (int x = 0; x < Chunk.SizeXZ; x++)
        for (int y = 0; y < Chunk.Height; y++)
            Assert.Equal(firstA.Get(x, y, z), secondA.Get(x, y, z));
    }

    [Fact]
    public void DifferentSeed_ProducesDifferentSurface()
    {
        var gen = MakeGenerator(out var ids);
        var a = gen.Generate(new ChunkPos(3, 3), 1);
        var b = gen.Generate(new ChunkPos(3, 3), 2);

        int differing = 0;
        for (int z = 0; z < Chunk.SizeXZ; z++)
        for (int x = 0; x < Chunk.SizeXZ; x++)
            if (SurfaceY(a, x, z, ids) != SurfaceY(b, x, z, ids)) differing++;

        Assert.True(differing > 0);
    }

    [Fact]
    public void Y0_IsAlwaysStone()
    {
        var gen = MakeGenerator(out var ids);
        foreach (var seed in Seeds)
        foreach (var pos in Samples)
        {
            var chunk = gen.Generate(pos, seed);
            for (int z = 0; z < Chunk.SizeXZ; z++)
            for (int x = 0; x < Chunk.SizeXZ; x++)
                Assert.Equal(ids.Stone, chunk.Get(x, 0, z));
        }
    }

    [Fact]
    public void SurfaceWithinRange_56To71_AndIsGrassOrSand()
    {
        var gen = MakeGenerator(out var ids);
        foreach (var seed in Seeds)
        foreach (var pos in Samples)
        {
            var chunk = gen.Generate(pos, seed);
            for (int z = 0; z < Chunk.SizeXZ; z++)
            for (int x = 0; x < Chunk.SizeXZ; x++)
            {
                int h = SurfaceY(chunk, x, z, ids);
                Assert.InRange(h, 56, 71);
                ushort top = chunk.Get(x, h, z);
                Assert.True(top == ids.Grass || top == ids.Sand,
                    $"surface at ({pos.CX},{pos.CZ}) x={x} z={z} y={h} is neither grass nor sand");
            }
        }
    }

    [Fact]
    public void WaterFillsBelowSeaLevel_ForColumnsSurfaceBelow60()
    {
        var gen = MakeGenerator(out var ids);
        int underwaterColumns = 0;
        foreach (var seed in Seeds)
        foreach (var pos in Samples)
        {
            var chunk = gen.Generate(pos, seed);
            for (int z = 0; z < Chunk.SizeXZ; z++)
            for (int x = 0; x < Chunk.SizeXZ; x++)
            {
                int h = SurfaceY(chunk, x, z, ids);
                if (h >= 60) continue;
                underwaterColumns++;
                for (int y = h + 1; y < 60; y++)
                    Assert.Equal(ids.Water, chunk.Get(x, y, z));
                // 水面より上（y=60 以上）には水を置かない
                for (int y = 60; y < Chunk.Height; y++)
                    Assert.NotEqual(ids.Water, chunk.Get(x, y, z));
                // 水底の地表は砂
                Assert.Equal(ids.Sand, chunk.Get(x, h, z));
            }
        }
        Assert.True(underwaterColumns > 0, "テスト範囲に水没する列が 1 つも無い（テストが空振りしている）");
    }

    [Fact]
    public void AboveSeaLevel_HasGrassTopAndThreeDirtLayers()
    {
        var gen = MakeGenerator(out var ids);
        int landColumns = 0;
        foreach (var seed in Seeds)
        foreach (var pos in Samples)
        {
            var chunk = gen.Generate(pos, seed);
            for (int z = 0; z < Chunk.SizeXZ; z++)
            for (int x = 0; x < Chunk.SizeXZ; x++)
            {
                int h = SurfaceY(chunk, x, z, ids);
                if (h <= 60) continue;
                landColumns++;
                Assert.Equal(ids.Grass, chunk.Get(x, h, z));
                Assert.Equal(ids.Dirt, chunk.Get(x, h - 1, z));
                Assert.Equal(ids.Dirt, chunk.Get(x, h - 2, z));
                Assert.Equal(ids.Dirt, chunk.Get(x, h - 3, z));
                Assert.Equal(ids.Stone, chunk.Get(x, h - 4, z));
                Assert.Equal(0, chunk.Get(x, h + 1, z));
            }
        }
        Assert.True(landColumns > 0);
    }

    [Fact]
    public void Ores_OnlyReplaceStone_WithinTheirRanges()
    {
        var gen = MakeGenerator(out var ids);
        var counts = new Dictionary<ushort, int>();
        foreach (var seed in Seeds)
        foreach (var pos in Samples)
        {
            var chunk = gen.Generate(pos, seed);
            for (int z = 0; z < Chunk.SizeXZ; z++)
            for (int x = 0; x < Chunk.SizeXZ; x++)
            {
                int h = SurfaceY(chunk, x, z, ids);
                for (int y = 0; y < Chunk.Height; y++)
                {
                    ushort b = chunk.Get(x, y, z);
                    var ore = Spec(ids).Ores.FirstOrDefault(o => o.Block == b);
                    if (ore is null) continue;
                    counts[b] = counts.GetValueOrDefault(b) + 1;
                    Assert.InRange(y, ore.MinY, ore.MaxY);
                    Assert.True(y < h - 3, $"ore at y={y} inside dirt/surface layers (surface {h})");
                }
            }
        }
        Assert.True(counts.GetValueOrDefault(ids.IronOre) > 0);
        Assert.True(counts.GetValueOrDefault(ids.CopperOre) > 0);
        Assert.True(counts.GetValueOrDefault(ids.GoldOre) > 0);
    }

    [Fact]
    public void Heights_SpanExactlyAmplitude8_AndAdjacentColumnsDifferByAtMostOne()
    {
        var gen = MakeGenerator(out var ids);
        const int from = -8, count = 16;
        int min = int.MaxValue, max = int.MinValue;
        foreach (var seed in Seeds)
        {
            // 複数チャンクを 1 枚の高さ図にして、チャンク境界と負の座標もまとめて調べる
            var map = new int[count * Chunk.SizeXZ, count * Chunk.SizeXZ];
            for (int cz = 0; cz < count; cz++)
            for (int cx = 0; cx < count; cx++)
            {
                var chunk = gen.Generate(new ChunkPos(from + cx, from + cz), seed);
                for (int z = 0; z < Chunk.SizeXZ; z++)
                for (int x = 0; x < Chunk.SizeXZ; x++)
                    map[cx * Chunk.SizeXZ + x, cz * Chunk.SizeXZ + z] = SurfaceY(chunk, x, z, ids);
            }
            for (int z = 0; z < map.GetLength(1); z++)
            for (int x = 0; x < map.GetLength(0); x++)
            {
                min = Math.Min(min, map[x, z]);
                max = Math.Max(max, map[x, z]);
                if (x > 0) Assert.InRange(Math.Abs(map[x, z] - map[x - 1, z]), 0, 1);
                if (z > 0) Assert.InRange(Math.Abs(map[x, z] - map[x, z - 1]), 0, 1);
            }
        }
        Assert.Equal(56, min);
        Assert.Equal(71, max);
    }

    [Fact]
    public void ShoreBand_ColumnAtSeaLevel_IsSand()
    {
        var gen = MakeGenerator(out var ids);
        int shoreColumns = 0;
        foreach (var seed in Seeds)
        foreach (var pos in Samples)
        {
            var chunk = gen.Generate(pos, seed);
            for (int z = 0; z < Chunk.SizeXZ; z++)
            for (int x = 0; x < Chunk.SizeXZ; x++)
            {
                if (SurfaceY(chunk, x, z, ids) != 60) continue;
                shoreColumns++;
                Assert.Equal(ids.Sand, chunk.Get(x, 60, z));
            }
        }
        Assert.True(shoreColumns > 0);
    }

    /// <summary>地表を平らにし、鉱石 1 種だけを置く設定。</summary>
    private static TerrainOneGenerator OnlyOre(Ids ids, int attempts, int size) => new(Spec(ids) with
    {
        Amplitude = 0,
        Ores = new[] { new TerrainOre(ids.IronOre, MinY: 5, MaxY: 50, attempts, size) },
    });

    private static List<(int x, int y, int z)> OreCells(Chunk chunk, ushort block)
    {
        var cells = new List<(int, int, int)>();
        for (int z = 0; z < Chunk.SizeXZ; z++)
        for (int x = 0; x < Chunk.SizeXZ; x++)
        for (int y = 0; y < Chunk.Height; y++)
            if (chunk.Get(x, y, z) == block) cells.Add((x, y, z));
        return cells;
    }

    [Fact]
    public void Ore_SizeOne_PlacesOneBlockPerAttempt()
    {
        MakeRegistry(out var ids);
        var gen = OnlyOre(ids, attempts: 8, size: 1);
        const int chunks = 100;
        int total = 0;
        for (int i = 0; i < chunks; i++)
        {
            int n = OreCells(gen.Generate(new ChunkPos(i, -i), 42), ids.IronOre).Count;
            Assert.InRange(n, 0, 8);
            total += n;
        }
        // 起点が同じ位置に重なる分だけ減る（まれ）
        Assert.InRange(total, chunks * 8 - 4, chunks * 8);
    }

    [Fact]
    public void Ore_BlobNeverExceedsSize_AndReachesIt()
    {
        MakeRegistry(out var ids);
        var gen = OnlyOre(ids, attempts: 1, size: 6);
        const int count = 12;
        var cells = new HashSet<(int x, int y, int z)>();
        for (int cz = 0; cz < count; cz++)
        for (int cx = 0; cx < count; cx++)
            foreach (var (x, y, z) in OreCells(gen.Generate(new ChunkPos(cx, cz), 42), ids.IronOre))
                cells.Add((cx * Chunk.SizeXZ + x, y, cz * Chunk.SizeXZ + z));

        var sizes = new List<int>();
        while (cells.Count > 0)
        {
            var queue = new Queue<(int x, int y, int z)>();
            var first = cells.First();
            cells.Remove(first);
            queue.Enqueue(first);
            int size = 0;
            while (queue.Count > 0)
            {
                var (x, y, z) = queue.Dequeue();
                size++;
                foreach (var next in new[] { (x + 1, y, z), (x - 1, y, z), (x, y + 1, z), (x, y - 1, z), (x, y, z + 1), (x, y, z - 1) })
                    if (cells.Remove(next)) queue.Enqueue(next);
            }
            sizes.Add(size);
        }
        // 試行 1 回・塊 6 なら、離れた塊は 6 ブロック以下。12x12 チャンクのどこかで 6 に届く。
        // 固定シードでは塊どうしは接触しない
        Assert.Equal(6, sizes.Max());
    }

    [Fact]
    public void InvalidSettings_ThrowExplicitly()
    {
        MakeRegistry(out var ids);
        Assert.Throws<ArgumentException>(() => new TerrainOneGenerator(Spec(ids) with { Stone = 0 }));
        Assert.Throws<ArgumentException>(() => OnlyOre(ids, attempts: 1, size: 17));
    }
}
