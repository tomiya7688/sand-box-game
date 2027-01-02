using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>Issue #208 の判断（Ruling）の記録。
/// seed に「オクターブ × 定数」を足してから混合するため、seed S+C の第 1 層は seed S の第 2 層と同じ格子値になる（C = 0x9E3779B97F4A7C15）。
/// Ruling: 直さない。理由: 混合の式を変えると、既存のワールドで未生成のチャンクの地形がすべて変わり、生成済みとの境目が継ぎ目になる。
/// 影響は seed を world.json で手編集したときだけに限られ、地形は正常に生成される（落ちない）。間違っていた場合の費用: 低い。
/// 直す場合は、世界の生成定義の指紋（GeneratorFingerprint）を上げて別の方式として扱う必要がある。
/// </summary>
public class Issue208OctaveSeedRulingTests
{
    private const long GoldenConstant = unchecked((long)0x9E3779B97F4A7C15UL);

    [Fact]
    public void SeedPlusConstant_OctaveOne_MatchesSeed_OctaveTwo_AcceptedRuling()
    {
        for (int z = -20; z <= 20; z++)
        for (int x = -20; x <= 20; x++)
        {
            double first = NoiseTerrainGenerator.ValueNoise(GoldenConstant, x, z, 16, 1);
            double second = NoiseTerrainGenerator.ValueNoise(0, x, z, 16, 2);
            Assert.Equal(second, first);
        }
    }
}
