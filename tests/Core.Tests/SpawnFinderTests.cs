using SandBox.Core;
using Xunit;

namespace Core.Tests;

// 開始位置（設計 §5.3）。水面より高い列を原点近くから探し、見つからなければ原点の水面の上。
public class SpawnFinderTests
{
    private static TerrainOneGenerator Gen(int baseHeight = 64, int amplitude = 8)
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
    public void FindsDryColumnAboveSeaLevel_OnItsSurface()
    {
        var gen = Gen();
        var p = SpawnFinder.Find(gen, 12345);

        Assert.True(gen.SurfaceHeightAt(12345, p.X, p.Z) > gen.SeaLevel);
        Assert.Equal(gen.SurfaceHeightAt(12345, p.X, p.Z) + 1, p.Y);
        Assert.True(Math.Max(Math.Abs(p.X), Math.Abs(p.Z)) <= SpawnFinder.SearchRadius);
    }

    [Fact]
    public void SameSeed_GivesSameSpawn()
    {
        var gen = Gen();
        SpawnPoint first = SpawnFinder.Find(gen, 777);
        // 同じ条件で作り直した別の生成器にも、同じ種なら同じ出現位置が出る
        Assert.Equal(first, SpawnFinder.Find(Gen(), 777));
    }

    [Fact]
    public void OriginIsTheFirstCandidate_WhenItIsDry()
    {
        // 高さが一定で水面より高ければ、原点の列がそのまま選ばれる
        var p = SpawnFinder.Find(Gen(baseHeight: 70, amplitude: 0), 1);
        Assert.Equal(new SpawnPoint(0, 71, 0), p);
    }

    [Fact]
    public void NoDryColumnWithinRadius_FallsBackAboveWater()
    {
        // 全部の列が水面より低い（高さ 40、水面 60）。水の中に出さないため、出現位置は水面の上（61）
        var gen = Gen(baseHeight: 40, amplitude: 0);
        var p = SpawnFinder.Find(gen, 1);
        Assert.Equal(new SpawnPoint(0, 61, 0), p);
    }
}
