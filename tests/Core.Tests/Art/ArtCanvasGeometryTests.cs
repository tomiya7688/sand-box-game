using SandBox.Core.Art;

namespace Core.Tests;

// 画面の座標からセルへの変換を守る。
public class ArtCanvasGeometryTests
{
    [Theory]
    [InlineData(100f, 50f, 100f, 50f, 20f, 0, 0)]
    [InlineData(119.9f, 69.9f, 100f, 50f, 20f, 0, 0)]
    [InlineData(120f, 70f, 100f, 50f, 20f, 1, 1)]
    [InlineData(419.9f, 369.9f, 100f, 50f, 20f, 15, 15)]
    [InlineData(260f, 130f, 100f, 50f, 20f, 8, 4)]
    [InlineData(23.9f, 0f, 0f, 0f, 24f, 0, 0)]
    [InlineData(24f, 0f, 0f, 0f, 24f, 1, 0)]
    public void TryCellAt_Inside_ReturnsCell(
        float px, float py, float ox, float oy, float size, int expectedX, int expectedY)
    {
        bool ok = ArtCanvasGeometry.TryCellAt(px, py, ox, oy, size, 16, out int x, out int y);

        Assert.True(ok);
        Assert.Equal(expectedX, x);
        Assert.Equal(expectedY, y);
    }

    [Theory]
    [InlineData(99.9f, 50f)]
    [InlineData(100f, 49.9f)]
    [InlineData(420f, 50f)]
    [InlineData(100f, 370f)]
    [InlineData(float.NaN, 50f)]
    [InlineData(float.PositiveInfinity, 50f)]
    public void TryCellAt_Outside_ReturnsFalse(float px, float py)
    {
        bool ok = ArtCanvasGeometry.TryCellAt(px, py, 100f, 50f, 20f, 16, out _, out _);

        Assert.False(ok);
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(-1f)]
    public void TryCellAt_NonPositiveCellSize_Throws(float size)
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => ArtCanvasGeometry.TryCellAt(0, 0, 0, 0, size, 16, out _, out _));
    }
}
