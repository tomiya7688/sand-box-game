using SandBox.Core;

namespace Core.Tests;

/// <summary>
/// 見た目の台本（tests/visual/scenarios/*.json）が、すべて読み込みの段階で通ることを確かめる（#382・#437）。
/// Godot を起動しないので、CI の core-tests で走る。台本の書式の誤りは、実際の画面確認を待たずに見つかる。
/// 画面の中身（画像）は、この試験では見ない（tools/visual-check/run.sh で確かめる）。
/// </summary>
public class VisualScenarioParseTests
{
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "project.godot"))) dir = dir.Parent;
        Assert.NotNull(dir);
        return dir!.FullName;
    }

    public static IEnumerable<object[]> ScenarioFiles()
    {
        var dir = Path.Combine(RepoRoot(), "tests", "visual", "scenarios");
        foreach (var path in Directory.EnumerateFiles(dir, "*.json").OrderBy(p => p, StringComparer.Ordinal))
            yield return new object[] { Path.GetFileName(path) };
    }

    [Fact]
    public void ScenarioFolderIsNotEmpty()
    {
        Assert.NotEmpty(ScenarioFiles());
    }

    [Theory]
    [MemberData(nameof(ScenarioFiles))]
    public void ScenarioFileParses(string fileName)
    {
        var json = File.ReadAllText(Path.Combine(RepoRoot(), "tests", "visual", "scenarios", fileName));

        var scenario = ScenarioJson.Parse(json, out var error);

        Assert.True(scenario is not null, $"{fileName} が読めない: {error}");
    }
}
