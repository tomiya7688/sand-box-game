using SandBox.Core;

namespace Core.Tests;

public class VisualCheckArgsTests
{
    [Fact]
    public void NoArgs_IsNormalStart()
    {
        var a = VisualCheckArgs.Parse(Array.Empty<string>(), out var error);

        Assert.Null(a);
        Assert.Equal("", error);
    }

    [Fact]
    public void ScenarioOnly_UsesDefaultOutDir()
    {
        var a = VisualCheckArgs.Parse(new[] { "--visual-check", "s.json" }, out var error);

        Assert.Equal("", error);
        Assert.NotNull(a);
        Assert.Equal("s.json", a!.ScenarioPath);
        Assert.Equal("tests/visual/out", a.OutDir);
    }

    [Fact]
    public void OutDir_IsTaken()
    {
        var a = VisualCheckArgs.Parse(new[] { "--visual-check", "s.json", "--out", "o" }, out var error);

        Assert.Equal("", error);
        Assert.NotNull(a);
        Assert.Equal("o", a!.OutDir);
    }

    [Fact]
    public void MissingScenarioPath_IsError()
    {
        var a = VisualCheckArgs.Parse(new[] { "--visual-check" }, out var error);

        Assert.Null(a);
        Assert.False(string.IsNullOrEmpty(error));
    }

    [Fact]
    public void UnknownArg_IsErrorNamingIt()
    {
        var a = VisualCheckArgs.Parse(new[] { "--visual-check", "s.json", "--bogus" }, out var error);

        Assert.Null(a);
        Assert.Contains("--bogus", error);
    }

    [Fact]
    public void WithoutVisualCheck_IsNormalStart()
    {
        var a = VisualCheckArgs.Parse(new[] { "--other" }, out var error);

        Assert.Null(a);
        Assert.Equal("", error);
    }
}
