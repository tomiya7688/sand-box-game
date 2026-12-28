using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>
/// ProceduralTile（手続き模様）の決定性・範囲・パターン別の性質を確かめる。
/// 出典は docs/superpowers/plans の visual phase 3 計画（Task 1）。
/// </summary>
public class ProceduralTileTests
{
    private const int S = ProceduralTile.Size;

    private static byte[] Gen(string pattern, int seed = 1) => ProceduralTile.Generate(pattern, seed);

    private static byte Px(byte[] b, int x, int y) => b[y * S + x];

    /// <summary>目地（blocks）の判定。実装と同じ規則をテスト側に写す。</summary>
    private static bool IsGrout(int x, int y) =>
        y % 4 == 3 || x % 8 == ((y / 4) % 2 == 0 ? 0 : 4);

    [Theory]
    [InlineData(1, 2, 3, 1488748137u)]
    [InlineData(0, 0, 0, 0u)]
    [InlineData(7, 15, 15, 1962960570u)]
    public void Hash_FixedValues(int seed, int x, int y, uint expected)
    {
        Assert.Equal(expected, ProceduralTile.Hash(seed, x, y));
    }

    [Theory]
    [InlineData("speckle")]
    [InlineData("grain")]
    [InlineData("blocks")]
    [InlineData("leafy")]
    [InlineData("flat")]
    public void Generate_LengthIs256(string pattern)
    {
        Assert.Equal(S * S, Gen(pattern).Length);
    }

    [Theory]
    [InlineData("speckle")]
    [InlineData("grain")]
    [InlineData("blocks")]
    [InlineData("leafy")]
    [InlineData("flat")]
    public void Generate_SamePatternAndSeed_SameBytes(string pattern)
    {
        byte[] first = Gen(pattern, 42);
        _ = Gen(pattern, 7); // 別の種を間に生成しても、同じ種の結果は変わらない（隠れた状態が無いこと）
        Assert.Equal(first, Gen(pattern, 42));
    }

    [Fact]
    public void Generate_SpeckleSeedsDiffer()
    {
        Assert.NotEqual(Gen("speckle", 1), Gen("speckle", 2));
    }

    [Fact]
    public void Generate_FivePatternsDistinct()
    {
        var outputs = ProceduralTile.Patterns.Select(p => Gen(p, 1)).ToList();
        for (int i = 0; i < outputs.Count; i++)
            for (int j = i + 1; j < outputs.Count; j++)
                Assert.NotEqual(outputs[i], outputs[j]);
    }

    [Fact]
    public void Generate_FlatInteriorIs232()
    {
        var b = Gen("flat");
        for (int y = 1; y <= 14; y++)
            for (int x = 1; x <= 14; x++)
                Assert.Equal((byte)232, Px(b, x, y));
    }

    [Theory]
    [InlineData("speckle")]
    [InlineData("grain")]
    [InlineData("blocks")]
    [InlineData("leafy")]
    [InlineData("flat")]
    public void Generate_EdgeAverageBelowInterior(string pattern)
    {
        var b = Gen(pattern);
        var edge = new List<double>();
        var inner = new List<double>();
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                bool isEdge = x == 0 || x == S - 1 || y == 0 || y == S - 1;
                (isEdge ? edge : inner).Add(ProceduralTile.Decode(Px(b, x, y)));
            }
        Assert.True(edge.Count == 60);
        Assert.True(edge.Average() < inner.Average());
    }

    [Theory]
    [InlineData("speckle")]
    [InlineData("grain")]
    [InlineData("blocks")]
    [InlineData("leafy")]
    [InlineData("flat")]
    public void Generate_DecodeWithinRange(string pattern)
    {
        var b = Gen(pattern);
        foreach (var v in b)
        {
            double d = ProceduralTile.Decode(v);
            Assert.InRange(d, 0.65, 1.10);
        }
    }

    [Fact]
    public void Generate_UnknownPatternThrows()
    {
        Assert.Throws<ArgumentException>(() => ProceduralTile.Generate("marble", 1));
    }

    [Fact]
    public void Generate_BlocksGroutDarker()
    {
        var b = Gen("blocks");
        var grout = new List<double>();
        var plain = new List<double>();
        for (int y = 1; y <= 14; y++)
            for (int x = 1; x <= 14; x++)
                (IsGrout(x, y) ? grout : plain).Add(ProceduralTile.Decode(Px(b, x, y)));
        Assert.True(plain.Average() - grout.Average() >= 0.10);
    }

    [Fact]
    public void Decode_232NearOne()
    {
        Assert.True(Math.Abs(ProceduralTile.Decode(232) - 1.0) <= 0.005);
    }

    [Fact]
    public void Generate_LeafyBlocksUniform()
    {
        var b = Gen("leafy");
        byte v = Px(b, 2, 2);
        Assert.Equal(v, Px(b, 3, 2));
        Assert.Equal(v, Px(b, 2, 3));
        Assert.Equal(v, Px(b, 3, 3));
    }
}
