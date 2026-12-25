using SandBox.Core.Art;

namespace Core.Tests;

// 未保存の編集の判定（Issue #189）。閉じるときに、保存していない絵があるかを Core が答える。
public class ArtEditorSessionUnsavedTests
{
    private static readonly ArtColor Red = new(255, 0, 0, 255);

    private static ArtEditorSession NewSession()
    {
        ArtEditorSession session = new(new ArtCanvas(16));
        session.SetColor(Red);
        return session;
    }

    private static void PaintOne(ArtEditorSession session, int x, int y)
    {
        session.PointerDown(x, y);
        session.ReleasePointer();
    }

    [Fact]
    public void NewSession_HasNoUnsavedChanges()
    {
        Assert.False(NewSession().HasUnsavedChanges);
    }

    [Fact]
    public void Paint_MakesUnsaved()
    {
        ArtEditorSession session = NewSession();

        PaintOne(session, 1, 1);

        Assert.True(session.HasUnsavedChanges);
    }

    [Fact]
    public void MarkSaved_ClearsUnsaved()
    {
        ArtEditorSession session = NewSession();
        PaintOne(session, 1, 1);

        session.MarkSaved();

        Assert.False(session.HasUnsavedChanges);
    }

    [Fact]
    public void Paint_AfterSave_MakesUnsavedAgain()
    {
        ArtEditorSession session = NewSession();
        PaintOne(session, 1, 1);
        session.MarkSaved();

        PaintOne(session, 2, 2);

        Assert.True(session.HasUnsavedChanges);
    }

    [Fact]
    public void UndoBackToSavedState_IsClean()
    {
        ArtEditorSession session = NewSession();
        PaintOne(session, 1, 1);
        session.MarkSaved();
        PaintOne(session, 2, 2);

        Assert.True(session.Undo());

        Assert.False(session.HasUnsavedChanges);
    }

    [Fact]
    public void Load_ThenMarkSaved_IsClean()
    {
        ArtEditorSession session = NewSession();
        PaintOne(session, 1, 1);
        ArtEditorSession source = NewSession();
        PaintOne(source, 5, 5);

        session.ReplaceCanvas(source.Canvas);
        session.MarkSaved();

        Assert.False(session.HasUnsavedChanges);
    }

    [Fact]
    public void NewCanvas_WhenPaintedAndSaved_IsUnsaved()
    {
        ArtEditorSession session = NewSession();
        PaintOne(session, 1, 1);
        session.MarkSaved();

        session.NewCanvas(16);

        Assert.True(session.HasUnsavedChanges);
    }
}
