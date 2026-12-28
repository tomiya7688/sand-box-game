using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>Issue #454: 遠いチャンク座標で、地形のブロック座標が int の範囲で黙って折り返さないこと。
/// チャンク CX = 2^27 の原点は 2^31 ブロックになり int の外に出る。折り返すと CX = -2^27（原点 -2^31）と同じ地形になる。</summary>
public class BlockCoordinateFarAwayTests
{
    /// <summary>原点の x が 2^31 になるチャンク座標（16 × 2^27 = 2^31）。</summary>
    private const int FarCX = 1 << 27;

    /// <summary>テスト専用の架空のブロック ID（名前空間 zz）。実在の mod の ID に依存しない。</summary>
    private static string TestBlockId(string ns, string name) => $"{ns}:{name}";

    /// <summary>各列の最上段の非空気ブロックの y を並べる（列の順は z → x）。</summary>
    private static int[] TopYs(Chunk chunk)
    {
        var tops = new int[Chunk.SizeXZ * Chunk.SizeXZ];
        for (int z = 0; z < Chunk.SizeXZ; z++)
        for (int x = 0; x < Chunk.SizeXZ; x++)
        {
            int top = -1;
            for (int y = Chunk.Height - 1; y >= 0; y--)
            {
                if (chunk.Get(x, y, z) != 0) { top = y; break; }
            }
            tops[z * Chunk.SizeXZ + x] = top;
        }
        return tops;
    }

    [Fact]
    public void BlockCoordinate_FarAway_DoesNotWrap()
    {
        var reg = new BlockRegistry();
        string stone = TestBlockId("zz", "stone"), dirt = TestBlockId("zz", "dirt"), grass = TestBlockId("zz", "grass");
        reg.Register(new BlockDefinition(stone, true, new Color32(128, 128, 128)));
        reg.Register(new BlockDefinition(dirt, true, new Color32(134, 96, 67)));
        reg.Register(new BlockDefinition(grass, true, new Color32(0, 200, 0)));
        var gen = new NoiseTerrainGenerator(reg, stone, dirt, grass);

        // 2^31 ブロック離れた 2 チャンク。折り返すと同じ地形になる
        var far = TopYs(gen.Generate(new ChunkPos(FarCX, 0), 12345L));
        var wrapped = TopYs(gen.Generate(new ChunkPos(-FarCX, 0), 12345L));

        Assert.NotEqual(wrapped, far);
    }
}
