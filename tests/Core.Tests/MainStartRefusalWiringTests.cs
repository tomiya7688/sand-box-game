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
    [InlineData(@"void _Process\(double delta\)\s*\{\s*if \(_startRefused\) return;")]
    [InlineData(@"void _UnhandledInput\(InputEvent @event\)\s*\{\s*if \(_startRefused\) return;")]
    [InlineData(@"if \(what != NotificationWMCloseRequest\) return;\s*(//[^\n]*\s*)*if \(_startRefused\) \{ GetTree\(\)\.Quit\(\); return; \}")]
    public void RefusedStart_IsGuarded(string pattern) => Assert.Matches(pattern, Source());
}
