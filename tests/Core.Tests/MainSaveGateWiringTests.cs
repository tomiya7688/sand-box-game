using System.Text.RegularExpressions;
using Xunit;

namespace Core.Tests;

// #160: Main.cs は Godot に依存して実行できないため、保存の配線はソースの文で確かめる（Main 自体は実行しない）
public class MainSaveGateWiringTests
{
    private const string SaveGateCall = @"var saved = WorldInfoStore\.SaveIfAllowed\([^;]*\);";

    private static string MainSourceRaw()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "src", "Godot", "Main.cs"))) dir = dir.Parent;
        Assert.NotNull(dir);
        return File.ReadAllText(Path.Combine(dir!.FullName, "src", "Godot", "Main.cs"));
    }

    // コメント（// 行末まで、/* */ 範囲）を除いて、コードだけを見る。文字列リテラル内の // や /* は残す
    internal static string Code(string raw)
    {
        var sb = new System.Text.StringBuilder(raw.Length);
        int i = 0;
        while (i < raw.Length)
        {
            char c = raw[i];
            char next = i + 1 < raw.Length ? raw[i + 1] : '\0';
            if (c == '/' && next == '/')
            {
                // 行末まで読み捨てる（改行は残す）
                while (i < raw.Length && raw[i] != '\n') i++;
                continue;
            }
            if (c == '/' && next == '*')
            {
                int end = raw.IndexOf("*/", i + 2, StringComparison.Ordinal);
                i = end < 0 ? raw.Length : end + 2;
                sb.Append(' ');
                continue;
            }
            if (c == '"' || c == '\'')
            {
                // 文字列・文字リテラルはそのまま写す（@ の逐語文字列は "" がエスケープ、通常は \ がエスケープ）
                bool verbatim = c == '"' && i > 0 && raw[i - 1] == '@';
                sb.Append(c);
                i++;
                while (i < raw.Length)
                {
                    char d = raw[i];
                    if (verbatim && d == '"' && i + 1 < raw.Length && raw[i + 1] == '"') { sb.Append("\"\""); i += 2; continue; }
                    sb.Append(d);
                    i++;
                    if (!verbatim && d == '\\' && i < raw.Length) { sb.Append(raw[i]); i++; continue; }
                    if (d == c) break;
                }
                continue;
            }
            sb.Append(c);
            i++;
        }
        return sb.ToString();
    }

    [Fact]
    public void Main_SavesWorldInfoOnlyThroughSaveIfAllowed()
    {
        var source = Code(MainSourceRaw());

        Assert.Matches(@"WorldInfoStore\.SaveIfAllowed\(\s*_worldInfoPath,\s*_worldInfoLoadStatus,\s*info,\s*result,\s*_autosave\.GaveUpCount\s*\)", source);
        // 判定や書き込みを Main から直接呼ばない
        Assert.DoesNotMatch(@"\b(MayWriteAfterLoad|MayWriteWorldInfo|SaveAfterChunks)\b", source);
        // 起動時の新規作成（Missing）は Save を直接呼ぶので、定期保存のメソッドに限って見る
        int start = source.IndexOf("private WorldInfoSaveOutcome SaveWorldInfo(", StringComparison.Ordinal);
        Assert.True(start >= 0, "Main.SaveWorldInfo が見つからない");
        Assert.DoesNotMatch(@"WorldInfoStore\.Save\(", source[start..]);
    }

    [Theory]
    [InlineData("/* ", " */")]
    [InlineData("// ", "")]
    public void CommentedOutSaveGateCall_FailsTheCheck(string open, string close)
    {
        var raw = MainSourceRaw();
        var commented = Regex.Replace(raw, SaveGateCall, m => open + m.Value + close);
        Assert.NotEqual(raw, commented); // 書き換えが実際に起きたことを確かめる

        // コメントアウトされた保存呼び出しは、コードとして数えてはいけない
        Assert.DoesNotMatch(SaveGateCall, Code(commented));
    }
}
