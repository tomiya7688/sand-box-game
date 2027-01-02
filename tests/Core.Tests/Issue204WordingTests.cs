using Xunit;

namespace Core.Tests;

// #204: 画面と警告の文言に、崩れた日本語（「読み込みめる」「読み込みんだ」など）や、同じ文の中の「した」と「しました」の混在を残さない。
// 文言の中身は src のソースを読んで確かめる（Main.cs の配線テストと同じ方法）。
public class Issue204WordingTests
{
    private static string SourceRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "src", "Godot", "Main.cs"))) dir = dir.Parent;
        Assert.NotNull(dir);
        return Path.Combine(dir!.FullName, "src");
    }

    [Fact]
    public void NoBrokenJapaneseReadingForms_InSource()
    {
        // 「読み込む」「読み込んだ」「読み込める」の崩れた形。意味の通らない活用を 1 つも残さない
        string[] broken = { "読み込みめ", "読み込みん", "読み込みむ", "読込ん", "読込め", "読込み" };
        var hits = new List<string>();
        foreach (var file in Directory.EnumerateFiles(SourceRoot(), "*.cs", SearchOption.AllDirectories))
        {
            var lines = File.ReadAllLines(file);
            for (int i = 0; i < lines.Length; i++)
                foreach (var b in broken)
                    if (lines[i].Contains(b)) hits.Add($"{file}:{i + 1}: {b}");
        }
        Assert.Empty(hits);
    }

    [Fact]
    public void ArtLoadMessage_UsesPlainPastTense()
    {
        var text = File.ReadAllText(Path.Combine(SourceRoot(), "Godot", "Art", "ArtSavePanel.cs"));
        Assert.Contains("ShowMessage($\"読み込んだ: {name}\");", text);
    }

    [Fact]
    public void BackupNotice_UsesSameTenseAsOtherBackupNotices()
    {
        // 同じ文の「読み飛ばした。… 退避しました」は、他の退避の文（「退避した」）と揃える
        var text = File.ReadAllText(Path.Combine(SourceRoot(), "Core", "Structures", "StructureStore.cs"));
        Assert.DoesNotContain("に退避しました", text);
    }
}
