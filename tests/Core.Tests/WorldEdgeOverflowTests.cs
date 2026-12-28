using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>Issue #454: 非常に大きなチャンク座標で、地形生成の座標計算が黙って折り返さないこと。
/// 範囲を超えるチャンクは OverflowException で拒否する（ChunkPos.ToWorldOrigin と同じ結果）。</summary>
public class WorldEdgeOverflowTests
{
    private static BlockRegistry MakeRegistry()
    {
        var reg = new BlockRegistry();
        reg.Register(new BlockDefinition("base:stone", true, new Color32(128, 128, 128)));
        reg.Register(new BlockDefinition("base:dirt", true, new Color32(134, 96, 67)));
        reg.Register(new BlockDefinition("base:grass", true, new Color32(0, 200, 0)));
        return reg;
    }

    [Fact]
    public void Generate_ChunkBeyondIntRange_ThrowsOverflow()
    {
        var gen = new NoiseTerrainGenerator(MakeRegistry());
        // CX * 16 が int の範囲を超えるので、折り返さずに例外にする
        Assert.Throws<OverflowException>(() => gen.Generate(new ChunkPos(int.MaxValue, 0), 1));
    }

    [Fact]
    public void Generate_ChunksTwoTwoPowThirtyOneApart_DoNotAlias()
    {
        var gen = new NoiseTerrainGenerator(MakeRegistry());
        // 1<<27 と -(1<<27)-1 は 2^28+1 チャンク離れている（差は 2^28 + 1）。折り返すと同じ座標になっていた。
        // 範囲外の側は例外になり、同じ地表にはならない。
        Assert.Throws<OverflowException>(() => gen.Generate(new ChunkPos(1 << 27, 0), 1));
        Assert.Throws<OverflowException>(() => gen.Generate(new ChunkPos(-(1 << 27) - 1, 0), 1));
    }

    [Fact]
    public void Generate_ChunkAtEdgeOfIntRange_StillWorks()
    {
        var gen = new NoiseTerrainGenerator(MakeRegistry());
        // CX * 16 + 15 がちょうど int.MaxValue に収まる最大の CX は生成できる
        int maxCx = (int.MaxValue - 15) / 16;
        var chunk = gen.Generate(new ChunkPos(maxCx, 0), 1);
        Assert.NotNull(chunk);
    }
}
