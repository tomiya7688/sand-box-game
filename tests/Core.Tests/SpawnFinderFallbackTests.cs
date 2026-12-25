using SandBox.Core;
using Xunit;

namespace Core.Tests;

// 陸の列が一つも採用されないとき（地表が水面以下、または水面と同じ高さ）、
// 出現位置は原点の列の地表の上（地表の y + 1）でなければならない。ブロックの中に出してはいけない。
public class SpawnFinderFallbackTests
{
    private static TerrainOneGenerator Gen(int baseHeight, int amplitude = 0)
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
    public void SurfaceAtSeaLevel_NoColumnAccepted_SpawnsOnTopOfOriginSurface()
    {
        // 地表が水面（60）と同じ高さ: 水面より高い列が無いので、フォールバックは地表の上（61）
        var gen = Gen(baseHeight: 60, amplitude: 0);
        var p = SpawnFinder.Find(gen, 1);

        int surfaceY = gen.SurfaceHeightAt(1, 0, 0);
        Assert.Equal(60, surfaceY);
        Assert.Equal(new SpawnPoint(0, surfaceY + 1, 0), p);
    }
}
