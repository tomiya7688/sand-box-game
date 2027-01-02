using System.Text.RegularExpressions;
using Xunit;

namespace Core.Tests;

// Main.cs は Godot に依存して実行できないため、生成器の選択と開始位置の配線はソースの文で確かめる（Main 自体は実行しない）。
// 読み方は MainSaveGateWiringTests と同じ（コメントを除いてから数える）。
public class MainWorldGenWiringTests
{
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "src", "Godot", "Main.cs"))) dir = dir.Parent;
        Assert.NotNull(dir);
        return dir!.FullName;
    }

    private static string MainCode() =>
        MainSaveGateWiringTests.Code(File.ReadAllText(Path.Combine(RepoRoot(), "src", "Godot", "Main.cs")));

    // 位置 open（{ の位置）から対応する } までの終わりの位置を返す
    private static int ClosingBrace(string code, int open)
    {
        int depth = 0;
        for (int i = open; i < code.Length; i++)
        {
            if (code[i] == '{') depth++;
            else if (code[i] == '}' && --depth == 0) return i;
        }
        return -1;
    }

    private const string SpawnAssign = @"playerStart = new Vector3\(terrain\.Spawn\.X[^;]*terrain\.Spawn\.Y[^;]*terrain\.Spawn\.Z[^;]*\);";
    private const string MissingIf = @"if \(load\.Status == WorldInfoLoadStatus\.Missing\)";

    [Fact]
    public void Main_ChoosesGeneratorOnlyFromLoadResult()
    {
        var code = MainCode();

        Assert.Single(Regex.Matches(code, Regex.Escape("WorldGenSelection.Choose(load)")));
        // 生成器の名前を Main に直接書かない（選択は WorldGenSelection に任せる）
        Assert.DoesNotMatch(Regex.Escape("\"terrain-1\""), code);
    }

    [Fact]
    public void Game_HasNoOtherGeneratorSwitch()
    {
        var src = Path.Combine(RepoRoot(), "src");
        var files = Directory.GetFiles(src, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
                     && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
            .OrderBy(f => f, StringComparer.Ordinal)
            .ToList();

        var users = files
            .Where(f => MainSaveGateWiringTests.Code(File.ReadAllText(f)).Contains("WorldGeneratorFactory", StringComparison.Ordinal))
            .Select(f => Path.GetRelativePath(src, f).Replace('\\', '/'))
            .OrderBy(f => f, StringComparer.Ordinal)
            .ToList();

        // 開発用の上書き（GameConfig）と、その読み込み（Main）だけ。設定・画面・キーから別の生成器に切り替えられない
        Assert.Equal(new[] { "Godot/GameConfig.cs", "Godot/Main.cs" }, users);
    }

    [Fact]
    public void Main_UsesSpawnOnlyForMissingWorld()
    {
        var code = MainCode();

        var matches = Regex.Matches(code, SpawnAssign);
        Assert.Single(matches);

        // 直前にある Missing の if の中に入っていること（その if の閉じ括弧より前）
        int at = matches[0].Index;
        var ifs = Regex.Matches(code[..at], MissingIf);
        Assert.NotEmpty(ifs);
        var ifMatch = ifs[^1];
        int open = code.IndexOf('{', ifMatch.Index + ifMatch.Length);
        Assert.True(open >= 0 && open < at, "開始位置の代入が Missing の if の中に無い");
        int close = ClosingBrace(code, open);
        Assert.True(close > at, "開始位置の代入が Missing の if の閉じ括弧より後にある");
    }

    [Fact]
    public void Main_WritesFirstWorldInfoAfterSpawn()
    {
        var code = MainCode();

        int assign = Regex.Match(code, SpawnAssign).Index;
        int firstSave = code.IndexOf("WorldInfoStore.Save(_worldInfoPath", StringComparison.Ordinal);
        int playerSet = code.IndexOf("_player.Position = playerStart;", StringComparison.Ordinal);

        Assert.True(assign >= 0, "開始位置の代入が無い");
        Assert.True(firstSave > 0, "最初の world.json の書込が無い");
        Assert.True(playerSet > 0, "_player.Position = playerStart; が無い");
        Assert.True(assign < firstSave, "開始位置を決める前に world.json を書いている");
        Assert.True(assign < playerSet, "開始位置を決める前にプレイヤーを置いている");
    }
}
