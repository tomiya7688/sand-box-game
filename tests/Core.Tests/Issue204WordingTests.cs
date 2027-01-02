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

    // 画面・警告・ツールの出力の文言を、src/ と tools/ のソースから集める（コメント行は除く）。
    private static IEnumerable<(string File, int Line, string Text)> UserTextLines(bool includeComments = false)
    {
        var root = Path.GetDirectoryName(SourceRoot())!;
        var exts = new HashSet<string>(StringComparer.Ordinal) { ".cs", ".sh", ".py" };
        foreach (var dir in new[] { "src", "tools" })
        {
            foreach (var file in Directory.EnumerateFiles(Path.Combine(root, dir), "*.*", SearchOption.AllDirectories))
            {
                if (!exts.Contains(Path.GetExtension(file))) continue;
                if (file.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar)
                    || file.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar)) continue;
                var lines = File.ReadAllLines(file);
                for (int i = 0; i < lines.Length; i++)
                {
                    var t = lines[i].TrimStart();
                    bool comment = t.StartsWith("//") || t.StartsWith("#");
                    if (comment && !includeComments) continue;
                    yield return (Path.GetRelativePath(root, file), i + 1, lines[i]);
                }
            }
        }
    }

    [Fact]
    public void UserText_UsesPlainPastTense_NotShimashita()
    {
        // 完了・失敗の文は「した」に揃える（「しました」の丁寧形を画面・警告・ツールの出力に残さない）
        var hits = UserTextLines().Where(l => l.Text.Contains("しました")).Select(l => $"{l.File}:{l.Line}").ToList();
        Assert.Empty(hits);
    }

    [Fact]
    public void UserText_UsesYomikomi_NotYomikomiKomi()
    {
        // 「読み込み」に統一する（「読込」は使わない）。コメントも同じ
        var hits = UserTextLines(includeComments: true).Where(l => l.Text.Contains("読込")).Select(l => $"{l.File}:{l.Line}").ToList();
        Assert.Empty(hits);
    }

    [Fact]
    public void UserText_UsesFullWidthParentheses_NextToJapanese()
    {
        // 日本語の文に付く括弧は全角（）にする。半角の括弧は、日本語を含まない座標・ID・コードだけを囲む（「チャンク (0, 0)」は可）。
        // 文字列の中身だけを見る（コードの中の括弧は対象外）
        var literal = new System.Text.RegularExpressions.Regex(@"""((?:[^""\\]|\\.)*)""");
        var jp = @"[ぁ-んァ-ヶ一-龠ー々]";
        var bad = new System.Text.RegularExpressions.Regex($@"{jp}\(|\([^)]*{jp}[^)]*\)");
        var hits = new List<string>();
        foreach (var l in UserTextLines().Where(x => !x.Text.Contains("re.compile")))  // 正規表現の (a|b) は文言ではない
            foreach (System.Text.RegularExpressions.Match m in literal.Matches(l.Text))
                if (bad.IsMatch(m.Groups[1].Value)) hits.Add($"{l.File}:{l.Line}");
        Assert.Empty(hits);
    }

    [Fact]
    public void UserText_PutsASpaceBeforeId()
    {
        // 文言の中で、日本語の直後に ID を続けない（「ブロック ID」のように空白を入れる）
        var rx = new System.Text.RegularExpressions.Regex(@"[ぁ-んァ-ヶ一-龠ー々]ID\b");
        var hits = UserTextLines().Where(l => rx.IsMatch(l.Text)).Select(l => $"{l.File}:{l.Line}").ToList();
        Assert.Empty(hits);
    }
}
