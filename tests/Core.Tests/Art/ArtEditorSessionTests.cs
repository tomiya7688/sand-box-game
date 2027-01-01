using SandBox.Core.Art;

namespace Core.Tests;

// エディタの編集規則（全操作の前にストロークを閉じる、Issue #10）を守る。
public class ArtEditorSessionTests
{
    private static readonly ArtColor Red = new(255, 0, 0, 255);
    private static readonly ArtColor Blue = new(0, 0, 255, 255);

    private static ArtEditorSession NewSession()
    {
        ArtEditorSession session = new(new ArtCanvas(16));
        session.SetColor(Red);
        return session;
    }

    [Fact]
    public void PointerDown_Brush_PaintsAndOpensStroke()
    {
        ArtEditorSession session = NewSession();

        session.PointerDown(3, 4);

        Assert.True(session.IsDrawing);
        Assert.Equal(Red, session.Canvas.Sample(3, 4));
    }

    [Fact]
    public void Drag_AcrossCells_OneUndoStep()
    {
        ArtEditorSession session = NewSession();

        session.PointerDown(0, 0);
        session.PointerMove(5, 0);
        session.ReleasePointer();

        Assert.Equal(1, session.Canvas.UndoCount);
        Assert.Equal(Red, session.Canvas.Sample(5, 0));
        Assert.True(session.Undo());
        for (int x = 0; x <= 5; x++)
        {
            Assert.True(session.Canvas.Sample(x, 0).IsTransparent);
        }
    }

    [Fact]
    public void ReleasePointer_EndsStroke_AllowsLayerOps()
    {
        ArtEditorSession session = NewSession();
        session.PointerDown(1, 1);

        session.ReleasePointer();

        Assert.False(session.IsDrawing);
        session.Canvas.AddLayer("second");
        Assert.Equal("second", session.Canvas.ActiveLayerName);
    }

    [Fact]
    public void ReleasePointer_WithoutPointerDown_IsNoOp()
    {
        ArtEditorSession session = NewSession();

        session.ReleasePointer();
        session.ReleasePointer();

        Assert.Equal(0, session.Canvas.UndoCount);
        Assert.False(session.IsDrawing);
    }

    [Fact]
    public void PointerMove_WithoutPointerDown_DoesNothing()
    {
        ArtEditorSession session = NewSession();

        session.PointerMove(2, 2);

        Assert.False(session.IsDrawing);
        Assert.Equal(0, session.Canvas.UndoCount);
        Assert.True(session.Canvas.Sample(2, 2).IsTransparent);
    }

    [Fact]
    public void PointerDown_Eraser_ErasesAndOneUndoStep()
    {
        ArtEditorSession session = NewSession();
        session.Canvas.Paint(2, 2, Red);
        session.Canvas.Paint(3, 2, Red);
        session.SetTool(ArtEditorTool.Eraser);

        session.PointerDown(2, 2);
        session.PointerMove(3, 2);
        session.ReleasePointer();

        Assert.True(session.Canvas.Sample(2, 2).IsTransparent);
        Assert.True(session.Canvas.Sample(3, 2).IsTransparent);
        Assert.Equal(3, session.Canvas.UndoCount);
        session.Undo();
        Assert.Equal(Red, session.Canvas.Sample(2, 2));
        Assert.Equal(Red, session.Canvas.Sample(3, 2));
    }

    [Fact]
    public void PointerDown_Secondary_ErasesEvenWithBrush()
    {
        ArtEditorSession session = NewSession();
        session.Canvas.Paint(2, 2, Red);

        session.PointerDown(2, 2, secondary: true);
        session.ReleasePointer();

        Assert.True(session.Canvas.Sample(2, 2).IsTransparent);
        Assert.Equal(ArtEditorTool.Brush, session.Tool);
    }

    [Fact]
    public void PointerDown_Fill_FillsRegionWithoutStroke()
    {
        ArtEditorSession session = NewSession();
        session.SetTool(ArtEditorTool.Fill);

        session.PointerDown(5, 5);

        Assert.False(session.IsDrawing);
        Assert.Equal(1, session.Canvas.UndoCount);
        Assert.Equal(Red, session.Canvas.Sample(0, 0));
        Assert.Equal(Red, session.Canvas.Sample(15, 15));
    }

    [Fact]
    public void PointerDown_Fill_Secondary_FillsTransparent()
    {
        ArtEditorSession session = NewSession();
        session.Canvas.Fill(0, 0, Blue);
        session.SetTool(ArtEditorTool.Fill);

        session.PointerDown(5, 5, secondary: true);

        Assert.False(session.IsDrawing);
        Assert.True(session.Canvas.Sample(0, 0).IsTransparent);
        Assert.True(session.Canvas.Sample(15, 15).IsTransparent);
    }

    [Fact]
    public void PointerDown_Eyedropper_SetsColor_NoHistory()
    {
        ArtEditorSession session = NewSession();
        session.Canvas.Paint(4, 4, Blue);
        int undoCount = session.Canvas.UndoCount;
        session.SetTool(ArtEditorTool.Eyedropper);

        session.PointerDown(4, 4);

        Assert.Equal(Blue, session.Color);
        Assert.Equal(undoCount, session.Canvas.UndoCount);
        Assert.Equal(ArtEditorTool.Eyedropper, session.Tool);
        Assert.False(session.IsDrawing);
    }

    // #181: 透明な画素をスポイトで取ると、以後のブラシが黙って消しゴムになっていた。透明は色として拾わない。
    [Fact]
    public void PointerDown_Eyedropper_OnTransparentPixel_KeepsColor_SoBrushStillPaints()
    {
        ArtEditorSession session = NewSession();
        session.Canvas.Paint(1, 1, Blue);
        session.SetTool(ArtEditorTool.Eyedropper);

        session.PointerDown(0, 0); // 透明な画素
        Assert.Equal(Red, session.Color);

        session.SetTool(ArtEditorTool.Brush);
        session.PointerDown(2, 2);
        session.ReleasePointer();
        Assert.Equal(Red, session.Canvas.Sample(2, 2));
    }

    [Fact]
    public void PointerDown_Eyedropper_OutOfRange_KeepsColor()
    {
        ArtEditorSession session = NewSession();
        session.SetTool(ArtEditorTool.Eyedropper);

        session.PointerDown(16, 0);
        session.PointerDown(-1, 3);

        Assert.Equal(Red, session.Color);
    }

    [Fact]
    public void DragLeavingAndReturning_ContinuesWithoutStuckStroke()
    {
        ArtEditorSession session = NewSession();

        session.PointerDown(14, 0);
        session.PointerMove(20, 0);
        session.PointerMove(15, 2);
        session.ReleasePointer();

        Assert.False(session.IsDrawing);
        Assert.Equal(1, session.Canvas.UndoCount);
        Assert.Equal(Red, session.Canvas.Sample(14, 0));
    }

    [Fact]
    public void SetTool_WhileDrawing_EndsStrokeFirst()
    {
        ArtEditorSession session = NewSession();
        session.PointerDown(1, 1);

        session.SetTool(ArtEditorTool.Eraser);

        Assert.False(session.IsDrawing);
        Assert.Equal(ArtEditorTool.Eraser, session.Tool);
        Assert.Equal(1, session.Canvas.UndoCount);
    }

    [Fact]
    public void SetColor_WhileDrawing_EndsStrokeFirst()
    {
        ArtEditorSession session = NewSession();
        session.PointerDown(1, 1);

        session.SetColor(Blue);
        session.PointerMove(5, 1);

        Assert.False(session.IsDrawing);
        Assert.Equal(Blue, session.Color);
        Assert.Equal(Red, session.Canvas.Sample(1, 1));
        Assert.True(session.Canvas.Sample(5, 1).IsTransparent);
        Assert.Equal(1, session.Canvas.UndoCount);
    }

    [Fact]
    public void Undo_WhileDrawing_EndsStrokeThenUndoesIt()
    {
        ArtEditorSession session = NewSession();
        session.PointerDown(1, 1);

        bool undone = session.Undo();

        Assert.True(undone);
        Assert.False(session.IsDrawing);
        Assert.True(session.Canvas.Sample(1, 1).IsTransparent);
    }

    [Fact]
    public void Redo_AfterThat_RestoresIt()
    {
        ArtEditorSession session = NewSession();
        session.PointerDown(1, 1);
        session.Undo();

        bool redone = session.Redo();

        Assert.True(redone);
        Assert.Equal(Red, session.Canvas.Sample(1, 1));
    }

    [Theory]
    [InlineData("SelectLayer")]
    [InlineData("AddLayer")]
    [InlineData("RemoveLayer")]
    [InlineData("RenameLayer")]
    [InlineData("MoveLayer")]
    [InlineData("SetLayerVisible")]
    public void LayerOps_WhileDrawing_EndStrokeFirst(string op)
    {
        ArtEditorSession session = NewSession();
        session.AddLayer("top");
        session.SelectLayer(ArtCanvas.DefaultLayerName);
        session.PointerDown(2, 2);

        switch (op)
        {
            case "SelectLayer": session.SelectLayer("top"); break;
            case "AddLayer": session.AddLayer("extra"); break;
            case "RemoveLayer": session.RemoveLayer("top"); break;
            case "RenameLayer": session.RenameLayer("renamed", "top"); break;
            case "MoveLayer": session.MoveLayer(LayerMove.Up, ArtCanvas.DefaultLayerName); break;
            case "SetLayerVisible": session.SetLayerVisible(false, "top"); break;
        }

        Assert.False(session.IsDrawing);
        Assert.Equal(Red, session.Canvas.SampleLayer(ArtCanvas.DefaultLayerName, 2, 2));
    }

    [Fact]
    public void Close_WhileDrawing_EndsStroke_CanvasEditableAfter()
    {
        ArtEditorSession session = NewSession();
        session.PointerDown(1, 1);

        session.Close();

        Assert.False(session.IsDrawing);
        Assert.True(session.Canvas.Paint(7, 7, Blue));
        Assert.Equal(2, session.Canvas.UndoCount);
    }

    [Fact]
    public void ReplaceCanvas_WhileDrawing_EndsStrokeOnOldCanvasThenSwaps()
    {
        ArtEditorSession session = NewSession();
        session.SetTool(ArtEditorTool.Eraser);
        session.SetColor(Blue);
        ArtCanvas old = session.Canvas;
        session.PointerDown(1, 1);
        ArtCanvas replacement = new();

        session.ReplaceCanvas(replacement);

        Assert.Same(replacement, session.Canvas);
        Assert.False(session.IsDrawing);
        old.BeginStroke(ArtTool.Paint, Red).End();
        Assert.Equal(ArtEditorTool.Eraser, session.Tool);
        Assert.Equal(Blue, session.Color);
    }

    [Fact]
    public void UnendedStrokeRegression_Issue10_RecoversOnNextPointerDown()
    {
        ArtEditorSession session = NewSession();

        session.PointerDown(1, 1);
        // フォーカス喪失などで離しが来なかった状況。
        session.PointerDown(8, 8);

        Assert.True(session.IsDrawing);
        session.ReleasePointer();
        Assert.Equal(2, session.Canvas.UndoCount);
        Assert.Equal(Red, session.Canvas.Sample(1, 1));
        Assert.Equal(Red, session.Canvas.Sample(8, 8));
    }
}
