using SandBox.Core.Art;

namespace Core.Tests;

// キャンバスの辺（16 / 32 / 64、既定 32）に依存する振る舞い。
public class ArtCanvasSizeTests
{
    private static readonly ArtColor Red = new(255, 0, 0, 255);

    [Fact]
    public void DefaultSize_Is32()
    {
        Assert.Equal(32, ArtCanvas.DefaultSize);
        Assert.Equal(32, new ArtCanvas().Size);
    }

    [Theory]
    [InlineData(16)]
    [InlineData(32)]
    [InlineData(64)]
    public void Constructor_AcceptsAllowedSizes(int size)
    {
        var canvas = new ArtCanvas(size);

        Assert.Equal(size, canvas.Size);
        Assert.Equal(size * size * 4, canvas.CompositeRgba().Length);
        Assert.Equal(1, canvas.LayerCount);
    }

    [Theory]
    [InlineData(-16)]
    [InlineData(0)]
    [InlineData(8)]
    [InlineData(15)]
    [InlineData(17)]
    [InlineData(24)]
    [InlineData(48)]
    [InlineData(128)]
    public void Constructor_RejectsOtherSizes(int size)
    {
        var exception = Assert.Throws<ArgumentOutOfRangeException>(() => new ArtCanvas(size));

        Assert.Equal("size", exception.ParamName);
    }

    [Fact]
    public void AllowedSizes_AreExactly16_32_64()
    {
        Assert.Equal(new[] { 16, 32, 64 }, ArtCanvas.AllowedSizes);
        Assert.True(ArtCanvas.IsAllowedSize(16));
        Assert.True(ArtCanvas.IsAllowedSize(32));
        Assert.True(ArtCanvas.IsAllowedSize(64));
        foreach (int bad in new[] { 0, 15, 24, 48, 65, 128 })
        {
            Assert.False(ArtCanvas.IsAllowedSize(bad));
        }
    }

    [Theory]
    [InlineData(16)]
    [InlineData(32)]
    [InlineData(64)]
    public void Paint_BoundsFollowSize(int size)
    {
        var canvas = new ArtCanvas(size);

        Assert.True(canvas.Paint(size - 1, size - 1, Red));
        Assert.False(canvas.Paint(size, 0, Red));
        Assert.Throws<ArgumentOutOfRangeException>(() => canvas.Sample(size, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => canvas.CompositePixel(0, size));
    }

    [Theory]
    [InlineData(16, 256)]
    [InlineData(32, 1024)]
    [InlineData(64, 4096)]
    public void Fill_WholeLayerChangesSizeSquared(int size, int expected)
    {
        var canvas = new ArtCanvas(size);

        Assert.Equal(expected, canvas.Fill(0, 0, Red));
        Assert.Equal(0, canvas.Fill(size, 0, Red));
    }

    [Theory]
    [InlineData(319.9f, 0f, 0f, 0f, 10f, 32, true, 31)]
    [InlineData(320f, 0f, 0f, 0f, 10f, 32, false, 0)]
    [InlineData(511.9f, 0f, 0f, 0f, 8f, 64, true, 63)]
    [InlineData(512f, 0f, 0f, 0f, 8f, 64, false, 0)]
    public void TryCellAt_UsesGridSize(
        float px, float py, float ox, float oy, float cell, int grid, bool expected, int expectedX)
    {
        bool result = ArtCanvasGeometry.TryCellAt(px, py, ox, oy, cell, grid, out int x, out _);

        Assert.Equal(expected, result);
        if (expected)
        {
            Assert.Equal(expectedX, x);
        }
    }

    [Fact]
    public void Session_PointerDown_BoundsFollowCanvasSize()
    {
        var session = new ArtEditorSession(new ArtCanvas(32));

        session.PointerDown(31, 31);
        session.ReleasePointer();
        Assert.Equal(session.Color, session.Canvas.Sample(31, 31));
        int undoAfterInside = session.Canvas.UndoCount;

        session.PointerDown(32, 0);
        session.ReleasePointer();
        Assert.Equal(undoAfterInside, session.Canvas.UndoCount);
    }

    [Fact]
    public void Session_PointerDown_64_AcceptsLastCell()
    {
        var session = new ArtEditorSession(new ArtCanvas(64));
        session.SetColor(Red);

        session.PointerDown(63, 63);
        session.ReleasePointer();

        Assert.Equal(Red, session.Canvas.Sample(63, 63));
    }

    [Theory]
    [InlineData(16)]
    [InlineData(32)]
    [InlineData(64)]
    public void Png_Encode_Canvas_HeaderMatchesSize(int size)
    {
        byte[] png = PngEncoder.Encode(new ArtCanvas(size));

        int width = (png[16] << 24) | (png[17] << 16) | (png[18] << 8) | png[19];
        int height = (png[20] << 24) | (png[21] << 16) | (png[22] << 8) | png[23];
        Assert.Equal(size, width);
        Assert.Equal(size, height);
    }
}
