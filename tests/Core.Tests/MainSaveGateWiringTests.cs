using System.Text.RegularExpressions;
using Xunit;

namespace Core.Tests;

// #160: Main.cs は Godot に依存して実行できないため、保存の配線はソースの文で確かめる（Main 自体は実行しない）
public class MainSaveGateWiringTests
{
    private static string MainSource()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "src", "Godot", "Main.cs"))) dir = dir.Parent;
        Assert.NotNull(dir);
        // コメントを除いて、コードだけを見る
        return Regex.Replace(File.ReadAllText(Path.Combine(dir!.FullName, "src", "Godot", "Main.cs")), "//.*", "");
    }

    [Fact]
    public void Main_SavesWorldInfoOnlyThroughSaveIfAllowed()
    {
        var source = MainSource();

        Assert.Matches(@"WorldInfoStore\.SaveIfAllowed\(\s*_worldInfoPath,\s*_worldInfoLoadStatus,\s*info,\s*result,\s*_autosave\.GaveUpCount\s*\)", source);
        // 判定や書き込みを Main から直接呼ばない
        Assert.DoesNotMatch(@"\b(MayWriteAfterLoad|MayWriteWorldInfo|SaveAfterChunks)\b", source);
        // 起動時の新規作成（Missing）は Save を直接呼ぶので、定期保存のメソッドに限って見る
        int start = source.IndexOf("private bool SaveWorldInfo(", StringComparison.Ordinal);
        Assert.True(start >= 0, "Main.SaveWorldInfo が見つからない");
        Assert.DoesNotMatch(@"WorldInfoStore\.Save\(", source[start..]);
    }
}
