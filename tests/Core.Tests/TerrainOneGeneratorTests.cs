using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>terrain-1（TerrainOneGenerator）: 決定論、y=0 は石、地表の範囲（56〜71）、水面 60 より下の水、鉱石は石の中だけ。
/// 値は docs/superpowers/specs/2026-12-26-world-generation-design.md §4・§5 のとおり。</summary>
public class TerrainOneGeneratorTests
{
    private sealed record Ids(ushort Stone, ushort Dirt, ushort Grass, ushort Water, ushort Sand, ushort IronOre);

    private static BlockRegistry MakeRegistry(out Ids ids)
    {
        var reg = new BlockRegistry();
        ids = new Ids(
            Stone: reg.Register(new BlockDefinition("base:stone", true, new Color32(128, 128, 128))),
            Dirt: reg.Register(new BlockDefinition("base:dirt", true, new Color32(134, 96, 67))),
            Grass: reg.Register(new BlockDefinition("base:grass", true, new Color32(0, 200, 0))),
            Water: reg.Register(new BlockDefinition("base:water", false, new Color32(132, 204, 196))),
            Sand: reg.Register(new BlockDefinition("base:sand", true, new Color32(230, 214, 150))),
            IronOre: reg.Register(new BlockDefinition("base:iron_ore", true, new Color32(136, 128, 122))));
        return reg;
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
        var reg = MakeRegistry(out _);
        var gen = new TerrainOneGenerator(reg);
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
        var reg = MakeRegistry(out _);
        var gen = new TerrainOneGenerator(reg);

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
        var reg = MakeRegistry(out var ids);
        var gen = new TerrainOneGenerator(reg);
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
        var reg = MakeRegistry(out var ids);
        var gen = new TerrainOneGenerator(reg);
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
        var reg = MakeRegistry(out var ids);
        var gen = new TerrainOneGenerator(reg);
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
        var reg = MakeRegistry(out var ids);
        var gen = new TerrainOneGenerator(reg);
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
        var reg = MakeRegistry(out var ids);
        var gen = new TerrainOneGenerator(reg);
        int landColumns = 0;
        foreach (var seed in Seeds)
        foreach (var pos in Samples)
        {
            var chunk = gen.Generate(pos, seed);
            for (int z = 0; z < Chunk.SizeXZ; z++)
            for (int x = 0; x < Chunk.SizeXZ; x++)
            {
                int h = SurfaceY(chunk, x, z, ids);
                if (h < 60) continue;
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
    public void Ore_OnlyAppearsInStone_WithinIronRange()
    {
        var reg = MakeRegistry(out var ids);
        var gen = new TerrainOneGenerator(reg);
        int oreCount = 0;
        foreach (var seed in Seeds)
        foreach (var pos in Samples)
        {
            var chunk = gen.Generate(pos, seed);
            for (int z = 0; z < Chunk.SizeXZ; z++)
            for (int x = 0; x < Chunk.SizeXZ; x++)
            for (int y = 0; y < Chunk.Height; y++)
            {
                if (chunk.Get(x, y, z) != ids.IronOre) continue;
                oreCount++;
                Assert.InRange(y, 5, 50);
                // 鉱石の下の段は石（土・砂・草の層には入らない）
                int h = SurfaceY(chunk, x, z, ids);
                Assert.True(y < h - 3, $"ore at y={y} inside dirt/surface layers (surface {h})");
            }
        }
        Assert.True(oreCount > 0, "テスト範囲に鉄鉱石が 1 つも無い（テストが空振りしている）");
    }

    [Fact]
    public void MissingRequiredBlock_ThrowsExplicitly()
    {
        var reg = new BlockRegistry();
        reg.Register(new BlockDefinition("base:stone", true, new Color32(128, 128, 128)));
        reg.Register(new BlockDefinition("base:dirt", true, new Color32(134, 96, 67)));
        reg.Register(new BlockDefinition("base:grass", true, new Color32(0, 200, 0)));
        // base:water / base:sand / base:iron_ore は未登録
        Assert.Throws<InvalidOperationException>(() => new TerrainOneGenerator(reg));
    }
}
