using Xunit;

namespace Core.Tests;

// #366: Main.cs は Godot に依存して実行できないため、起動中止後のガードはソースの文で確かめる（Main 自体は実行しない）
public class MainStartRefusalWiringTests
{
    private static string Source()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "src", "Godot", "Main.cs"))) dir = dir.Parent;
        Assert.NotNull(dir);
        return File.ReadAllText(Path.Combine(dir!.FullName, "src", "Godot", "Main.cs"));
    }

    [Fact]
    public void Refusal_SetsFlagBeforeQuit()
        => Assert.Matches(@"_startRefused = true;\s*GetTree\(\)\.Quit\(\);\s*return;", Source());

    [Theory]
    [InlineData(@"void ProcessBody\(double delta\)\s*\{\s*if \(_startRefused\) return;")]
    [InlineData(@"void _UnhandledInput\(InputEvent @event\)\s*\{\s*if \(_startRefused\) return;")]
    [InlineData(@"if \(what != NotificationWMCloseRequest\) return;\s*(//[^\n]*\s*)*if \(_startRefused\) \{ GetTree\(\)\.Quit\(\); return; \}")]
    public void RefusedStart_IsGuarded(string pattern) => Assert.Matches(pattern, Source());

    /// <summary>未捕捉の例外は log に残してから投げ直す（Issue #322）。_Ready と _Process の両方。</summary>
    [Theory]
    [InlineData("ReadyBody", "_Ready")]
    [InlineData("ProcessBody", "_Process")]
    public void UnhandledException_IsLoggedAndRethrown(string body, string where)
    {
        var pattern = $@"{body}\((?:delta)?\);\s*\}}\s*catch \(System\.Exception e\)\s*\{{\s*GameLog\.RecordUnhandled\(""{where}"", e\);\s*throw;";
        Assert.Matches(pattern, Source());
    }
}
