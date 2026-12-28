using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class GeneratorCreationTests
{
    [Fact]
    public void Try_Success_ReturnsCreatedGenerator_WithoutError()
    {
        var r = GeneratorCreation<string>.Try(() => "real", () => "fallback");
        Assert.Equal("real", r.Generator);
        Assert.Null(r.Error);
    }

    [Fact]
    public void Try_Failure_ReturnsFallback_AndReportsError()
    {
        var r = GeneratorCreation<string>.Try(
            () => throw new InvalidOperationException("地形の生成に失敗: seed 12345"),
            () => "fallback");
        Assert.Equal("fallback", r.Generator);
        Assert.NotNull(r.Error);
        Assert.Contains("地形の生成に失敗", r.Error);
    }

    [Fact]
    public void Try_Failure_ResultPassedIsFalse_WhenErrorGoesToVisualCheckResult()
    {
        var created = GeneratorCreation<string>.Try(
            () => throw new InvalidOperationException("boom"),
            () => "fallback");
        var result = new VisualCheckResult("door", Array.Empty<SnapResult>(), created.Error);
        Assert.False(result.Passed);
    }
}
