using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>Issue #454 の判断（Ruling）の記録。
/// 地形生成（NoiseTerrainGenerator / TerrainOneGenerator）は int の範囲を超えるチャンクでも例外にせず、最後まで生成する
/// （TerrainOneExtremeChunkTests が終わることを求める）。ブロック座標は int のまま折り返す。
/// 到達できないため受け入れる: プレイヤーの座標は保存時に ±3e7 に制限され（#90、WorldInfoStore）、2^31 ブロックは遠すぎる。
/// ChunkPos.ToWorldOrigin だけは checked で例外にする（既存の仕様）。</summary>
public class WorldEdgeChunkRangeTests
{
    // 2^27 チャンク × 16 ブロック = 2^31。int の範囲（最大 2^31 - 1）を 1 つ超える
    private const int OutOfRangeCX = 1 << 27;

    [Fact]
    public void ToWorldOrigin_ChunkBeyondIntRange_ThrowsOverflow()
    {
        Assert.Throws<OverflowException>(() => new ChunkPos(OutOfRangeCX, 0).ToWorldOrigin());
    }
}
