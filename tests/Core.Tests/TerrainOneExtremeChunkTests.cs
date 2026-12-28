using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>terrain-1 の端のチャンク座標（int の上限付近）で、生成が終わって地表の高さが範囲内に収まること。
/// 鉱石の周囲 3×3 チャンクの走査で pos.CX + 1 が int.MaxValue のとき、ループ変数が折り返して終わらなかった。</summary>
public class TerrainOneExtremeChunkTests
{
    private static TerrainOneGenerator MakeGenerator()
    {
        var reg = new BlockRegistry();
        ushort Reg(string name, bool solid) => reg.Register(new BlockDefinition(name, solid, new Color32(1, 1, 1)));
        var stone = Reg("test:stone", true);
        var dirt = Reg("test:dirt", true);
        var grass = Reg("test:grass", true);
        var water = Reg("test:water", false);
        var sand = Reg("test:sand", true);
        var iron = Reg("test:iron_ore", true);
        return new TerrainOneGenerator(new TerrainOneSettings(
            Stone: stone, Dirt: dirt, Grass: grass, Water: water, Sand: sand,
            BaseHeight: 64, Amplitude: 8, NoiseCell: 32, SeaLevel: 60, FillerDepth: 3, ShoreBand: 0,
            Ores: new[] { new TerrainOre(iron, MinY: 5, MaxY: 50, Attempts: 8, Size: 6) }));
    }

    // Issue #454: 原点（CX * 16）が int の範囲を超えるチャンクは、折り返さずに OverflowException で拒否する
    [Theory]
    [InlineData(int.MaxValue - 1, 0)]
    [InlineData(0, int.MaxValue - 1)]
    public void Generate_chunk_beyond_int_range_is_refused(int cx, int cz)
    {
        var gen = MakeGenerator();
        Assert.Throws<OverflowException>(() => gen.Generate(new ChunkPos(cx, cz), 12345L));
    }

    // 原点が int の範囲に収まる最大のチャンク（CX * 16 + 15 == int.MaxValue）は、時間内に終わって高さが範囲内
    [Theory]
    [InlineData((int.MaxValue - 15) / 16, 0)]
    [InlineData(0, (int.MaxValue - 15) / 16)]
    public async Task Generate_largest_in_range_chunk_finishes_and_heights_are_in_range(int cx, int cz)
    {
        var gen = MakeGenerator();
        Chunk? chunk = null;

        // 折り返すと終わらないので、時間内に戻るかで判定する
        var task = Task.Run(() => chunk = gen.Generate(new ChunkPos(cx, cz), 12345L));
        var finished = await Task.WhenAny(task, Task.Delay(TimeSpan.FromSeconds(30)));
        Assert.True(ReferenceEquals(finished, task), $"Generate が時間内に終わらない: CX={cx}, CZ={cz}");

        Assert.NotNull(chunk);
        for (int z = 0; z < Chunk.SizeXZ; z++)
        for (int x = 0; x < Chunk.SizeXZ; x++)
        {
            // 地表（最も高い空気でないブロック）は y=0 より上で、チャンクの高さの内側にある
            int top = -1;
            for (int y = Chunk.Height - 1; y >= 0; y--)
            {
                if (chunk!.Get(x, y, z) != 0) { top = y; break; }
            }
            Assert.InRange(top, 1, Chunk.Height - 1);
        }
    }
}
