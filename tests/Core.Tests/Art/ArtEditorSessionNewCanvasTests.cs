using SandBox.Core.Art;

namespace Core.Tests;

// セッションの「新規作成」（辺を選んで空のキャンバスに差し替える）。
public class ArtEditorSessionNewCanvasTests
{
    private static readonly ArtColor Red = new(255, 0, 0, 255);

    [Theory]
    [InlineData(16)]
    [InlineData(32)]
    [InlineData(64)]
    public void NewCanvas_ReplacesWithBlankCanvasOfSize(int size)
    {
        ArtEditorSession session = new(new ArtCanvas(16));
        session.SetColor(Red);
        session.PointerDown(0, 0);
        session.ReleasePointer();
        Assert.True(session.Canvas.CanUndo);

        session.NewCanvas(size);

        Assert.Equal(size, session.Canvas.Size);
        Assert.False(session.Canvas.CanUndo);
        Assert.True(session.Canvas.Sample(0, 0).IsTransparent);
        Assert.Equal(1, session.Canvas.LayerCount);
    }

    [Fact]
    public void NewCanvas_KeepsToolAndColor()
    {
        ArtEditorSession session = new(new ArtCanvas(16));
        session.SetTool(ArtEditorTool.Fill);
        session.SetColor(Red);

        session.NewCanvas(16);

        Assert.Equal(ArtEditorTool.Fill, session.Tool);
        Assert.Equal(Red, session.Color);
    }

    [Fact]
    public void NewCanvas_ClosesOpenStroke()
    {
        ArtEditorSession session = new(new ArtCanvas(16));
        session.SetColor(Red);
        session.PointerDown(1, 1);
        Assert.True(session.IsDrawing);

        session.NewCanvas(32);

        Assert.False(session.IsDrawing);
    }

    [Fact]
    public void NewCanvas_RejectsBadSize_AndKeepsCanvas()
    {
        ArtEditorSession session = new(new ArtCanvas(16));
        ArtCanvas before = session.Canvas;

        Assert.Throws<ArgumentOutOfRangeException>(() => session.NewCanvas(48));

        Assert.Same(before, session.Canvas);
    }

    [Fact]
    public void NewCanvas_RejectsBadSize_StillClosesOpenStroke()
    {
        ArtEditorSession session = new(new ArtCanvas(16));
        session.PointerDown(1, 1);
        Assert.True(session.IsDrawing);

        Assert.Throws<ArgumentOutOfRangeException>(() => session.NewCanvas(17));

        Assert.False(session.IsDrawing);
    }
}
