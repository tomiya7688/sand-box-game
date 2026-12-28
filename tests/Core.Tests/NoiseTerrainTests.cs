using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>地形ノイズ生成（NoiseTerrainGenerator）: 決定論・シード依存・高さの範囲・必須ブロック未登録時の失敗。</summary>
public class NoiseTerrainTests
{
    private static BlockRegistry MakeRegistry(out ushort stone, out ushort dirt, out ushort grass)
    {
        var reg = new BlockRegistry();
        stone = reg.Register(new BlockDefinition("base:stone", true, new Color32(128, 128, 128)));
        dirt = reg.Register(new BlockDefinition("base:dirt", true, new Color32(134, 96, 67)));
        grass = reg.Register(new BlockDefinition("base:grass", true, new Color32(0, 200, 0)));
        return reg;
    }

    /// <summary>列 (x, z) の最上段の草の y を返す。草が無ければ -1。</summary>
    private static int TopGrassY(Chunk chunk, int x, int z, ushort grass)
    {
        for (int y = Chunk.Height - 1; y >= 0; y--)
            if (chunk.Get(x, y, z) == grass) return y;
        return -1;
    }

    [Fact]
    public void SameSeedAndPosition_ProduceSameChunk()
    {
        var reg = MakeRegistry(out _, out _, out _);
        var gen = new NoiseTerrainGenerator(reg, "base:stone", "base:dirt", "base:grass");
        var a = gen.Generate(new ChunkPos(3, 3), 12345);
        var b = gen.Generate(new ChunkPos(3, 3), 12345);
        for (int z = 0; z < Chunk.SizeXZ; z++)
        for (int x = 0; x < Chunk.SizeXZ; x++)
        for (int y = 0; y < Chunk.Height; y++)
            Assert.Equal(a.Get(x, y, z), b.Get(x, y, z));
    }

    [Fact]
    public void DifferentSeed_ProducesDifferentTerrain()
    {
        var reg = MakeRegistry(out _, out _, out var grass);
        var gen = new NoiseTerrainGenerator(reg, "base:stone", "base:dirt", "base:grass");
        var a = gen.Generate(new ChunkPos(3, 3), 1);
        var b = gen.Generate(new ChunkPos(3, 3), 2);

        int differing = 0;
        for (int z = 0; z < Chunk.SizeXZ; z++)
        for (int x = 0; x < Chunk.SizeXZ; x++)
            if (TopGrassY(a, x, z, grass) != TopGrassY(b, x, z, grass)) differing++;

        Assert.True(differing > 0);
    }

    [Fact]
    public void HeightWithinRange_ForAllColumns()
    {
        var reg = MakeRegistry(out _, out _, out var grass);
        var gen = new NoiseTerrainGenerator(reg, "base:stone", "base:dirt", "base:grass");

        for (int cx = -2; cx <= 2; cx++)
        for (int cz = -2; cz <= 2; cz++)
        {
            var chunk = gen.Generate(new ChunkPos(cx, cz), 777);
            for (int z = 0; z < Chunk.SizeXZ; z++)
            for (int x = 0; x < Chunk.SizeXZ; x++)
            {
                int y = TopGrassY(chunk, x, z, grass);
                Assert.True(y >= 48 && y <= 80, $"chunk ({cx},{cz}) column ({x},{z}) grass y={y}");
                Assert.True(y > 0 && y < Chunk.Height);
            }
        }
    }

    [Fact]
    public void WithinOneChunk_GrassHeightVariesByColumn()
    {
        // 座標を無視して高さを決める実装では、1 チャンク内の草の高さが全列で同じになり、ここで落ちる
        var reg = MakeRegistry(out _, out _, out var grass);
        var gen = new NoiseTerrainGenerator(reg, "base:stone", "base:dirt", "base:grass");
        var chunk = gen.Generate(new ChunkPos(3, 3), 12345);

        var distinct = new HashSet<int>();
        for (int z = 0; z < Chunk.SizeXZ; z++)
        for (int x = 0; x < Chunk.SizeXZ; x++)
            distinct.Add(TopGrassY(chunk, x, z, grass));

        Assert.True(distinct.Count >= 2, $"1 チャンク内の草の y の種類が {distinct.Count} しかない");
    }

    [Fact]
    public void AdjacentChunks_GrassHeightIsContinuousAcrossBoundary()
    {
        // ChunkPos(0,0) の右端 (lx=15) と ChunkPos(1,0) の左端 (lx=0) は、ワールドで隣り合う列。
        // 高さの差は 2 以下でなければならない（チャンク境界で段差が出ないこと）。
        var reg = MakeRegistry(out _, out _, out var grass);
        var gen = new NoiseTerrainGenerator(reg, "base:stone", "base:dirt", "base:grass");
        var left = gen.Generate(new ChunkPos(0, 0), 777);
        var right = gen.Generate(new ChunkPos(1, 0), 777);

        for (int z = 0; z < Chunk.SizeXZ; z++)
        {
            int yl = TopGrassY(left, Chunk.SizeXZ - 1, z, grass);
            int yr = TopGrassY(right, 0, z, grass);
            Assert.True(yl >= 0 && yr >= 0, $"z={z} 草が見つからない (left={yl}, right={yr})");
            Assert.True(Math.Abs(yl - yr) <= 2, $"z={z} 境界の段差: left={yl}, right={yr}");
        }
    }

    [Fact]
    public void MissingBaseBlock_Throws()
    {
        // base:grass を登録しない registry では、地形を作る前にコンストラクタで失敗させる
        var reg = new BlockRegistry();
        reg.Register(new BlockDefinition("base:stone", true, new Color32(128, 128, 128)));
        reg.Register(new BlockDefinition("base:dirt", true, new Color32(134, 96, 67)));

        Assert.Throws<InvalidOperationException>(() => new NoiseTerrainGenerator(reg, "base:stone", "base:dirt", "base:grass"));
    }

    [Fact]
    public void NoiseTerrain_CarvesCavesBelowSurface()
    {
        // 地表の下の石の層に、洞窟の空気が 1 つ以上あること。y=0 は常に石（掘らない）。
        var reg = MakeRegistry(out var stone, out _, out var grass);
        var gen = new NoiseTerrainGenerator(reg, "base:stone", "base:dirt", "base:grass");

        int carvedBelowSurface = 0;
        for (int cz = -1; cz <= 1; cz++)
        for (int cx = -1; cx <= 1; cx++)
        {
            var chunk = gen.Generate(new ChunkPos(cx, cz), 12345);
            for (int z = 0; z < Chunk.SizeXZ; z++)
            for (int x = 0; x < Chunk.SizeXZ; x++)
            {
                Assert.Equal(stone, chunk.Get(x, 0, z));

                // 土の層（h-3〜h-1）より下が、掘る前の石の層
                int top = TopGrassY(chunk, x, z, grass);
                for (int y = 1; y < top - 3; y++)
                    if (chunk.Get(x, y, z) == 0) carvedBelowSurface++;
            }
        }

        Assert.True(carvedBelowSurface > 0, "地表の下に洞窟の空気が 1 つも無い（掘る処理が入っていない）");
    }
}
