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
        var gen = new NoiseTerrainGenerator(reg);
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
        var gen = new NoiseTerrainGenerator(reg);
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
        var gen = new NoiseTerrainGenerator(reg);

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
    public void MissingBaseBlock_Throws()
    {
        // base:grass を登録しない registry では、地形を作る前にコンストラクタで失敗させる
        var reg = new BlockRegistry();
        reg.Register(new BlockDefinition("base:stone", true, new Color32(128, 128, 128)));
        reg.Register(new BlockDefinition("base:dirt", true, new Color32(134, 96, 67)));

        Assert.Throws<InvalidOperationException>(() => new NoiseTerrainGenerator(reg));
    }
}
