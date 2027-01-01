using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>Issue #78: ChunkPos.ToWorldOrigin の境界（負の CX/CZ、往復、整数の上限超過）を固定する。</summary>
public class ChunkPosToWorldOriginTests
{
    [Theory]
    [InlineData(0, 0, 0, 0)]
    [InlineData(1, 2, 16, 32)]
    [InlineData(-1, -2, -16, -32)]
    [InlineData(3, -4, 48, -64)]
    public void 原点は_CX_CZ_に16を掛けた値で_Y_は0(int cx, int cz, int expectedX, int expectedZ)
    {
        var origin = new ChunkPos(cx, cz).ToWorldOrigin();

        Assert.Equal(new WorldPos(expectedX, 0, expectedZ), origin);
    }

    [Theory]
    [InlineData(-1, -1)]
    [InlineData(-7, 5)]
    [InlineData(0, -3)]
    public void 負のチャンクの原点はローカル座標0になる(int cx, int cz)
    {
        var origin = new ChunkPos(cx, cz).ToWorldOrigin();

        Assert.Equal(0, origin.LocalX);
        Assert.Equal(0, origin.LocalZ);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(-1, -1)]
    [InlineData(-3, 7)]
    [InlineData(12, -9)]
    public void FromWorld_ToWorldOrigin_は元のチャンクに戻る(int cx, int cz)
    {
        var chunk = new ChunkPos(cx, cz);

        Assert.Equal(chunk, chunk.ToWorldOrigin().Chunk);
    }

    [Fact]
    public void 整数の上限を超えるとOverflowExceptionになる()
    {
        // int.MaxValue / 16 + 1 のチャンクは原点の X が int の範囲を超える（折り返さず拒否する）。
        var tooFar = new ChunkPos(int.MaxValue / 16 + 1, 0);

        Assert.Throws<OverflowException>(() => tooFar.ToWorldOrigin());
    }

    [Fact]
    public void 上限ちょうどのチャンクは例外にならず正しい原点を返す()
    {
        var edge = new ChunkPos(int.MaxValue / 16, 0);

        Assert.Equal(new WorldPos((int.MaxValue / 16) * 16, 0, 0), edge.ToWorldOrigin());
    }
}
