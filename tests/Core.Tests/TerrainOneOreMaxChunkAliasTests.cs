using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>Issue #454（レビュー指摘）: int の上限付近の最大チャンク（CX = (int.MaxValue - 15) / 16）で、
/// 鉱石の周囲 3×3 チャンクの起点と塊の歩きを long で計算した結果を固定する回帰テスト。
/// 注: 修正前（int 計算）でも、シード 1〜4 の最大チャンクは同じハッシュになることを確認している。
/// int の折り返しは 2^32 を法として打ち消し合い、チャンク内に残る座標は変わらなかった。
/// このテストは「最大チャンクで鉱石が写り込まず、期待どおりに置かれる」ことを固定する。</summary>
public class TerrainOneOreMaxChunkAliasTests
{
    private const int MaxCx = (int.MaxValue - 15) / 16; // 134217727。原点は int の範囲に収まる最大

    private static TerrainOneGenerator MakeGenerator()
    {
        var reg = new BlockRegistry();
        ushort Reg(string name, bool solid) => reg.Register(new BlockDefinition(name, solid, new Color32(1, 1, 1)));
        var stone = Reg("zz:stone", true);
        var dirt = Reg("zz:dirt", true);
        var grass = Reg("zz:grass", true);
        var water = Reg("zz:water", false);
        var sand = Reg("zz:sand", true);
        var iron = Reg("zz:iron_ore", true);
        return new TerrainOneGenerator(new TerrainOneSettings(
            Stone: stone, Dirt: dirt, Grass: grass, Water: water, Sand: sand,
            BaseHeight: 64, Amplitude: 8, NoiseCell: 32, SeaLevel: 60, FillerDepth: 3, ShoreBand: 0,
            // 試行を多くして、負の向きへ歩く塊が起点の近くを通る確率を上げる
            Ores: new[] { new TerrainOre(iron, MinY: 5, MaxY: 50, Attempts: 64, Size: 8) }));
    }

    /// <summary>チャンクの全ブロックの FNV-1a 64 ビットのハッシュ（位置と ID）。</summary>
    private static ulong ChunkHash(Chunk chunk)
    {
        unchecked
        {
            ulong h = 0xCBF29CE484222325UL;
            for (int z = 0; z < Chunk.SizeXZ; z++)
            for (int y = 0; y < Chunk.Height; y++)
            for (int x = 0; x < Chunk.SizeXZ; x++)
            {
                ulong v = (ulong)chunk.Get(x, y, z);
                h ^= v; h *= 0x100000001B3UL;
                h ^= (ulong)(x | (y << 8) | (z << 20)); h *= 0x100000001B3UL;
            }
            return h;
        }
    }

    [Fact]
    public void Max_chunk_ore_placement_is_pinned()
    {
        var gen = MakeGenerator();
        ulong[] expected = { 6367413696622592481UL, 7866289902527424270UL, 4734202976389453753UL, 11500163026267146317UL };
        var actual = new ulong[expected.Length];
        for (int i = 0; i < expected.Length; i++)
            actual[i] = ChunkHash(gen.Generate(new ChunkPos(MaxCx, 0), 1L + i));
        Assert.Equal(expected, actual);
    }
}
