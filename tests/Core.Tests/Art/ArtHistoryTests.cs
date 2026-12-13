using SandBox.Core.Art;

namespace Core.Tests;

// 履歴（スナップショット、上限 50）と Undo / Redo を守る。
public class ArtHistoryTests
{
    private static readonly ArtColor Red = new(255, 0, 0);
    private static readonly ArtColor Blue = new(0, 0, 255);

    private static int CountOpaque(ArtCanvas canvas)
    {
        int count = 0;
        for (int y = 0; y < canvas.Size; y++)
        {
            for (int x = 0; x < canvas.Size; x++)
            {
                if (!canvas.Sample(x, y).IsTransparent)
                {
                    count++;
                }
            }
        }
        return count;
    }

    [Fact]
    public void UndoRedo_EmptyHistory_ReturnFalse()
    {
        var canvas = new ArtCanvas(16);

        Assert.False(canvas.Undo());
        Assert.False(canvas.Redo());
        Assert.False(canvas.CanUndo);
        Assert.False(canvas.CanRedo);
        Assert.Equal(0, canvas.UndoCount);
        Assert.Equal(0, CountOpaque(canvas));
    }

    [Fact]
    public void PaintUndoRedo_RoundTrips()
    {
        var canvas = new ArtCanvas(16);
        Assert.True(canvas.Paint(1, 1, Red));

        Assert.True(canvas.Undo());
        Assert.True(canvas.Sample(1, 1).IsTransparent);

        Assert.True(canvas.Redo());
        Assert.Equal(Red, canvas.Sample(1, 1));

        Assert.False(canvas.Redo());
    }

    [Fact]
    public void Paint_SameColor_DoesNotRecord()
    {
        var canvas = new ArtCanvas(16);
        canvas.Paint(1, 1, Red);
        canvas.Paint(1, 1, Red);

        Assert.Equal(1, canvas.UndoCount);
    }

    [Fact]
    public void Paint_TransparentOnTransparent_DoesNotRecord()
    {
        var canvas = new ArtCanvas(16);
        canvas.Erase(0, 0);
        canvas.Paint(0, 0, ArtColor.Transparent);

        Assert.Equal(0, canvas.UndoCount);
        Assert.False(canvas.CanRedo);
    }

    [Fact]
    public void NewEdit_ClearsRedo()
    {
        var canvas = new ArtCanvas(16);
        canvas.Paint(1, 1, Red);
        canvas.Undo();
        canvas.Paint(2, 2, Red);

        Assert.False(canvas.CanRedo);
    }

    [Fact]
    public void History_KeepsOnlyLatest50()
    {
        var canvas = new ArtCanvas(16);
        for (int i = 0; i < 60; i++)
        {
            Assert.True(canvas.Paint(i % 16, i / 16, Red));
        }

        Assert.Equal(50, canvas.UndoCount);
        for (int i = 0; i < 50; i++)
        {
            Assert.True(canvas.Undo());
        }
        Assert.False(canvas.Undo());

        for (int i = 0; i < 10; i++)
        {
            Assert.Equal(Red, canvas.Sample(i % 16, i / 16));
        }
        for (int i = 10; i < 60; i++)
        {
            Assert.True(canvas.Sample(i % 16, i / 16).IsTransparent);
        }
    }

    [Fact]
    public void Stroke_IsSingleUndoStep()
    {
        var canvas = new ArtCanvas(16);
        ArtStroke stroke = canvas.BeginStroke(ArtTool.Paint, Red);
        stroke.Move(2, 2);
        stroke.Move(5, 2);
        stroke.End();

        Assert.Equal(1, canvas.UndoCount);

        Assert.True(canvas.Undo());
        Assert.Equal(0, CountOpaque(canvas));

        Assert.True(canvas.Redo());
        Assert.Equal(4, CountOpaque(canvas));
    }

    [Fact]
    public void Stroke_WithoutChanges_DoesNotRecord()
    {
        var canvas = new ArtCanvas(16);
        for (int x = 2; x <= 5; x++)
        {
            canvas.Paint(x, 2, Red);
        }
        Assert.Equal(4, canvas.UndoCount);

        ArtStroke stroke = canvas.BeginStroke(ArtTool.Paint, Red);
        stroke.Move(2, 2);
        stroke.Move(5, 2);
        stroke.End();

        Assert.Equal(4, canvas.UndoCount);
    }

    [Fact]
    public void Fill_IsSingleUndoStep()
    {
        var canvas = new ArtCanvas(16);
        Assert.Equal(256, canvas.Fill(0, 0, Red));
        Assert.Equal(1, canvas.UndoCount);

        Assert.True(canvas.Undo());
        Assert.Equal(0, CountOpaque(canvas));
    }

    [Fact]
    public void Fill_WithoutChanges_DoesNotRecord()
    {
        var canvas = new ArtCanvas(16);
        canvas.Fill(0, 0, Red);

        Assert.Equal(0, canvas.Fill(3, 3, Red));
        Assert.Equal(1, canvas.UndoCount);
    }

    [Fact]
    public void Snapshot_IsDeepCopy()
    {
        var canvas = new ArtCanvas(16);
        canvas.Paint(1, 1, Red);
        canvas.Undo();
        canvas.Redo();
        canvas.Paint(1, 1, Blue);

        Assert.True(canvas.Undo());
        Assert.Equal(Red, canvas.Sample(1, 1));
    }

    [Fact]
    public void Erase_IsUndoable()
    {
        var canvas = new ArtCanvas(16);
        canvas.Paint(1, 1, Red);
        canvas.Erase(1, 1);

        Assert.True(canvas.Undo());
        Assert.Equal(Red, canvas.Sample(1, 1));
    }

    [Fact]
    public void Stroke_OpenStroke_BlocksUndoRedoAndSecondStroke()
    {
        var canvas = new ArtCanvas(16);
        canvas.Paint(1, 1, Red);
        canvas.Undo();

        ArtStroke stroke = canvas.BeginStroke(ArtTool.Paint, Red);
        Assert.Throws<InvalidOperationException>(() => canvas.Undo());
        Assert.Throws<InvalidOperationException>(() => canvas.Redo());
        Assert.Throws<InvalidOperationException>(() => canvas.BeginStroke(ArtTool.Paint, Blue));

        stroke.End();
        Assert.True(canvas.Redo());
    }
}
