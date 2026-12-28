using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>#316: 値ノイズ地形（NoiseTerrainGenerator）でも、地表の下に洞窟ができる。
/// 掘るのは CaveCarver の帯（y ≥ MinY、かつ地表 − SurfaceMargin 以下）だけで、地表の直下の 5 段は必ず固体のまま。</summary>
public class NoiseTerrainCaveTests
{
    private const long Seed = 42;

    private static BlockRegistry MakeRegistry()
    {
        var reg = new BlockRegistry();
        reg.Register(new BlockDefinition("base:stone", true, new Color32(128, 128, 128)));
        reg.Register(new BlockDefinition("base:dirt", true, new Color32(134, 96, 67)));
        reg.Register(new BlockDefinition("base:grass", true, new Color32(0, 200, 0)));
        return reg;
    }

    /// <summary>列 (x, z) の最上段の草の y（地表の高さ）を返す。草が無ければ -1。</summary>
    private static int SurfaceY(Chunk chunk, int x, int z, ushort grass)
    {
        for (int y = Chunk.Height - 1; y >= 0; y--)
            if (chunk.Get(x, y, z) == grass) return y;
        return -1;
    }

    [Fact]
    public void FixedSeed_HasCaveAirBelowSurface()
    {
        var reg = MakeRegistry();
        var gen = new NoiseTerrainGenerator(reg);
        ushort grass = reg.TryIdOf("base:grass", out var g) ? g : throw new InvalidOperationException();

        int caveAir = 0;
        for (int cz = -2; cz <= 1; cz++)
        for (int cx = -2; cx <= 1; cx++)
        {
            var chunk = gen.Generate(new ChunkPos(cx, cz), Seed);
            for (int z = 0; z < Chunk.SizeXZ; z++)
            for (int x = 0; x < Chunk.SizeXZ; x++)
            {
                int surface = SurfaceY(chunk, x, z, grass);
                for (int y = CaveCarver.MinY; y < surface; y++)
                    if (chunk.Get(x, y, z) == 0) caveAir++;
            }
        }

        Assert.True(caveAir > 0, "地表の下に空気（洞窟）が 1 つも無い（NoiseTerrainGenerator が CaveCarver を呼んでいない）");
    }

    [Fact]
    public void FixedSeed_NoAirWithinSurfaceMarginOrAbove()
    {
        var reg = MakeRegistry();
        var gen = new NoiseTerrainGenerator(reg);
        ushort grass = reg.TryIdOf("base:grass", out var g) ? g : throw new InvalidOperationException();

        for (int cz = -2; cz <= 1; cz++)
        for (int cx = -2; cx <= 1; cx++)
        {
            var chunk = gen.Generate(new ChunkPos(cx, cz), Seed);
            for (int z = 0; z < Chunk.SizeXZ; z++)
            for (int x = 0; x < Chunk.SizeXZ; x++)
            {
                int surface = SurfaceY(chunk, x, z, grass);
                Assert.True(surface > 0, "草の地表が見つからない");
                // 地表の直下 SurfaceMargin 段（surface-4 .. surface）は固体のまま（地表と空を塞ぐ）
                for (int y = surface - CaveCarver.SurfaceMargin + 1; y <= surface; y++)
                    Assert.NotEqual((ushort)0, chunk.Get(x, y, z));
                // y=0 は掘らない
                Assert.NotEqual((ushort)0, chunk.Get(x, 0, z));
            }
        }
    }
}
