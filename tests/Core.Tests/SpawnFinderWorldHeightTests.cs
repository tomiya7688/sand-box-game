using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #515: 水面が世界の最上段（y = 255）にあると、地表の上（水面 + 1 = 256）を返して世界の範囲外になる。
// 出現位置は必ず 1〜255 の範囲に収まらなければならない。
// 注: 地表の高さは TerrainOneGenerator で 254 までに clamp されるため、Find の「地表 + 1」の経路は常に 255 以下。
// 256 になるのは、水面が 255 で陸が無いときのフォールバック（Surface）だけ。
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
    public void SeaLevel255_NoDryColumn_Find_ReturnsTopOfWorld()
    {
        // 全列が水面（255）より低い（地表は 64 で一定）。フォールバックは水面の上（256）になるが、
        // 世界の最上段 255 に収める。
        var p = SpawnFinder.Find(Gen(baseHeight: 64, amplitude: 0, seaLevel: 255), 1);

        Assert.Equal(new SpawnPoint(0, 255, 0), p);
    }

    [Fact]
    public void SeaLevel255_Surface_ReturnsTopOfWorld()
    {
        // 新しいワールドの初期地点に使う Surface も、水面 255 のとき最上段 255 に収まる
        var p = SpawnFinder.Surface(Gen(baseHeight: 64, amplitude: 0, seaLevel: 255), 1);

        Assert.Equal(new SpawnPoint(0, 255, 0), p);
    }
}
