using SandBox.Core.Art;

namespace Core.Tests;

// 未保存の絵を捨てる操作（閉じる・読み込み・新規）は、一度警告し、二度目で実行する（Issue #189）。
public class ArtEditorSessionDiscardTests
{
    private static ArtEditorSession PaintedSession()
    {
        ArtEditorSession session = new(new ArtCanvas(16));
        session.SetColor(new ArtColor(255, 0, 0, 255));
        Paint(session, 1, 1);
        return session;
    }

    private static void Paint(ArtEditorSession session, int x, int y)
    {
        session.PointerDown(x, y);
        session.ReleasePointer();
    }

    [Fact]
    public void Clean_ProceedsWithoutWarning()
    {
        ArtEditorSession session = new(new ArtCanvas(16));

        Assert.True(session.ConfirmDiscard(ArtDiscardAction.Close));
        Assert.False(session.IsDiscardWarned(ArtDiscardAction.Close));
    }

    [Theory]
    [InlineData(ArtDiscardAction.Close)]
    [InlineData(ArtDiscardAction.Load)]
    [InlineData(ArtDiscardAction.New)]
    public void Unsaved_WarnsOnceThenProceeds(ArtDiscardAction action)
    {
        ArtEditorSession session = PaintedSession();

        Assert.False(session.ConfirmDiscard(action));
        Assert.True(session.IsDiscardWarned(action));
        Assert.True(session.ConfirmDiscard(action));
    }

    [Fact]
    public void Save_ResetsWarning_SoNewDrawingWarnsAgain()
    {
        ArtEditorSession session = PaintedSession();
        session.ConfirmDiscard(ArtDiscardAction.Close);

        session.MarkSaved();
        Assert.False(session.IsDiscardWarned(ArtDiscardAction.Close));
        Paint(session, 2, 2);

        Assert.False(session.ConfirmDiscard(ArtDiscardAction.Close));
    }

    [Fact]
    public void DrawingAfterWarning_WarnsAgain()
    {
        ArtEditorSession session = PaintedSession();
        session.ConfirmDiscard(ArtDiscardAction.Close);

        Paint(session, 2, 2);

        Assert.False(session.ConfirmDiscard(ArtDiscardAction.Close));
    }

    [Fact]
    public void WarningForOneAction_DoesNotAllowAnother()
    {
        ArtEditorSession session = PaintedSession();
        session.ConfirmDiscard(ArtDiscardAction.Load);

        Assert.False(session.ConfirmDiscard(ArtDiscardAction.New));
    }

    [Fact]
    public void ResetDiscardWarning_WarnsAgain()
    {
        ArtEditorSession session = PaintedSession();
        session.ConfirmDiscard(ArtDiscardAction.Close);

        session.ResetDiscardWarning();

        Assert.False(session.ConfirmDiscard(ArtDiscardAction.Close));
    }

    // 作りたての空のキャンバスは、辺や直前の絵に関係なく未保存ではない。1 画描いたら未保存になる。
    [Theory]
    [InlineData(16)]
    [InlineData(32)]
    [InlineData(64)]
    public void NewCanvas_IsNotUnsaved_UntilDrawn(int size)
    {
        ArtEditorSession session = new(new ArtCanvas(size == 32 ? 16 : 32));
        Paint(session, 1, 1);

        session.NewCanvas(size);

        Assert.False(session.HasUnsavedChanges);
        Assert.True(session.ConfirmDiscard(ArtDiscardAction.New));
        Assert.True(session.ConfirmDiscard(ArtDiscardAction.Close));

        Paint(session, 1, 1);

        Assert.True(session.HasUnsavedChanges);
        Assert.False(session.ConfirmDiscard(ArtDiscardAction.Close));
    }
}
