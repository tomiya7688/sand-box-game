using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #515: 水面が世界の最上段（y = 255）にあると、地表の上（水面 + 1 = 256）を返して世界の範囲外になる。
// 出現位置は必ず 1〜255 の範囲に収まらなければならない。
public class SpawnFinderWorldHeightTests
{
    private static TerrainOneGenerator Gen(int baseHeight, int amplitude, int seaLevel)
    {
        var reg = new BlockRegistry();
        ushort Reg(string n, bool solid) => reg.Register(new BlockDefinition(n, solid, new Color32(1, 2, 3)));
        var settings = new TerrainOneSettings(
            Stone: Reg("base:stone", true), Dirt: Reg("base:dirt", true), Grass: Reg("base:grass", true),
            Water: Reg("base:water", false), Sand: Reg("base:sand", true),
            BaseHeight: baseHeight, Amplitude: amplitude, NoiseCell: 32, SeaLevel: seaLevel, FillerDepth: 3, ShoreBand: 0,
            Ores: Array.Empty<TerrainOre>());
        return new TerrainOneGenerator(settings);
    }

    [Fact]
    public void SeaLevel255_NoDryColumn_SpawnYStaysInsideWorld()
    {
        // 全列が水面（255）より低い。フォールバックは水面の上（256）になり、世界の外に出てしまう
        var p = SpawnFinder.Find(Gen(baseHeight: 64, amplitude: 0, seaLevel: 255), 1);

        Assert.InRange(p.Y, 1, 255);
    }

    [Fact]
    public void Surface_SeaLevel255_SpawnYStaysInsideWorld()
    {
        // 新しいワールドの初期地点に使う Surface も同じく範囲内でなければならない
        var p = SpawnFinder.Surface(Gen(baseHeight: 64, amplitude: 0, seaLevel: 255), 1);

        Assert.InRange(p.Y, 1, 255);
    }

    [Fact]
    public void DryColumnAtTopOfWorld_SpawnYStaysInsideWorld()
    {
        // 地表が最上段（255）の陸を見つけたとき、その 1 マス上（256）を返してはいけない
        var p = SpawnFinder.Find(Gen(baseHeight: 255, amplitude: 0, seaLevel: 254), 1);

        Assert.InRange(p.Y, 1, 255);
    }
}
