using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>
/// FaceBrightness.Diffuse = max(0, n·L)。L は太陽へ向かう向き（第 4.a 節）。
/// 値の出典は仕様書第 4.a 節「面の向き別の拡散光係数」の表。
/// </summary>
public class FaceBrightnessTests
{
    [Theory]
    [InlineData(0f, 1f, 0f, 0.744)]   // +Y（上）
    [InlineData(0f, 0f, 1f, 0.496)]   // +Z
    [InlineData(1f, 0f, 0f, 0.447)]   // +X
    [InlineData(-1f, 0f, 0f, 0.0)]    // −X（環境光のみ）
    [InlineData(0f, 0f, -1f, 0.0)]    // −Z（環境光のみ）
    [InlineData(0f, -1f, 0f, 0.0)]    // −Y（環境光のみ）
    public void Diffuse_MatchesSpecTable(float x, float y, float z, double expected)
    {
        double actual = FaceBrightness.Diffuse(new Vec3(x, y, z));
        Assert.InRange(actual, expected - 0.001, expected + 0.001);
    }
}
