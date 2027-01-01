using Xunit;

namespace Core.Tests;

// #59: ゲーム本体（src/Godot）から World.Journal を設定し、Ctrl+Z で Undo を呼ぶ配線が消えていないことを確かめる。
// Godot に依存して実行できないため、コメントを除いたソースの文で確かめる（Main と PlayerController は実行しない）。
public class UndoWiringTests
{
    private static string Source(string file)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "src", "Godot", file))) dir = dir.Parent;
        Assert.NotNull(dir);
        return MainSaveGateWiringTests.Code(File.ReadAllText(Path.Combine(dir!.FullName, "src", "Godot", file)));
    }

    [Fact]
    public void Game_SetsJournalAndUndoesOnCtrlZ()
    {
        var main = Source("Main.cs");
        var player = Source("PlayerController.cs");

        // 起動時に Undo の履歴を World に付ける
        Assert.Matches(@"_world\.Journal\s*=\s*new\s+UndoJournal\(\s*\)\s*;", main);
        // Ctrl+Z（主修飾キー付き）で UndoLast を呼ぶ
        Assert.Matches(@"Keycode:\s*Key\.Z\s*\}\s*undoKey\s*&&\s*ShortcutModifiers\.IsPrimaryAlone\(\s*undoKey\.CtrlPressed,\s*undoKey\.MetaPressed,\s*undoKey\.ShiftPressed,\s*undoKey\.AltPressed,\s*OS\.GetName\(\)\s*==\s*""macOS""\s*\)\s*\)\s*\{\s*UndoLast\(\)\s*;", player);
        // Ctrl+Y（主修飾キー付き）で RedoLast を呼び、RedoLast は Redo する
        Assert.Matches(@"Keycode:\s*Key\.Y\s*\}\s*redoKey\s*&&\s*ShortcutModifiers\.IsPrimaryAlone\(\s*redoKey\.CtrlPressed,\s*redoKey\.MetaPressed,\s*redoKey\.ShiftPressed,\s*redoKey\.AltPressed,\s*OS\.GetName\(\)\s*==\s*""macOS""\s*\)\s*\)\s*\{\s*RedoLast\(\)\s*;", player);
        Assert.Matches(@"private\s+void\s+RedoLast\(\)\s*\{[\s\S]{0,200}?journal\.Redo\(_world\)", player);
        // UndoLast は World の Journal で Undo する
        Assert.Matches(@"private\s+void\s+UndoLast\(\)\s*\{[\s\S]{0,200}?journal\.Undo\(_world\)", player);
    }
}
