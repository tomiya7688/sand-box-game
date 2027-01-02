using System.Text.Json;
using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class VisualCheckResultTests
{
    private static SnapResult PassingSnap() => new(
        3, "start", "01-start.png", true,
        new[] { new CheckOutcome("selected_block", true, "base:stone", "base:stone") });

    private static SnapResult FailingSnap() => new(
        4, "look", "02-look.png", false,
        new[] { new CheckOutcome("look_block", false, "(なし)", "base:stone") });

    [Fact]
    public void Passed_False_WhenAnySnapFails()
    {
        var r = new VisualCheckResult("door", new[] { PassingSnap(), FailingSnap() }, null);
        Assert.False(r.Passed);
    }

    [Fact]
    public void Passed_True_WhenAllSnapsPassAndNoError()
    {
        var r = new VisualCheckResult("door", new[] { PassingSnap() }, null);
        Assert.True(r.Passed);
    }

    [Fact]
    public void Passed_False_WhenErrorSet()
    {
        var r = new VisualCheckResult("door", new[] { PassingSnap() }, "台本の読み込みに失敗");
        Assert.False(r.Passed);
    }

    [Fact]
    public void ToJson_RoundTrips_KeysAndValues()
    {
        var r = new VisualCheckResult("door", new[] { PassingSnap(), FailingSnap() }, null);
        using var doc = JsonDocument.Parse(r.ToJson());
        var root = doc.RootElement;

        Assert.Equal("door", root.GetProperty("scenario").GetString());
        Assert.False(root.GetProperty("passed").GetBoolean());
        Assert.Equal(JsonValueKind.Null, root.GetProperty("error").ValueKind);

        var snaps = root.GetProperty("snaps");
        Assert.Equal(2, snaps.GetArrayLength());
        Assert.Equal(3, snaps[0].GetProperty("index").GetInt32());
        Assert.Equal("01-start.png", snaps[0].GetProperty("image").GetString());
        Assert.Equal("selected_block", snaps[0].GetProperty("checks")[0].GetProperty("kind").GetString());
        Assert.Equal("base:stone", snaps[1].GetProperty("checks")[0].GetProperty("actual").GetString());
    }

    [Fact]
    public void ToJson_NullActual_IsJsonNull()
    {
        var snap = new SnapResult(0, "s", null, false,
            new[] { new CheckOutcome("look_block", false, "(なし)", null) });
        var r = new VisualCheckResult("door", new[] { snap }, null);
        using var doc = JsonDocument.Parse(r.ToJson());
        var check = doc.RootElement.GetProperty("snaps")[0].GetProperty("checks")[0];
        Assert.Equal(JsonValueKind.Null, check.GetProperty("actual").ValueKind);
    }

    [Fact]
    public void ToJson_ErrorSet_WritesErrorAndFailsPassed()
    {
        var r = new VisualCheckResult("door", Array.Empty<SnapResult>(), "台本の読み込みに失敗");
        using var doc = JsonDocument.Parse(r.ToJson());
        Assert.False(doc.RootElement.GetProperty("passed").GetBoolean());
        Assert.Equal("台本の読み込みに失敗", doc.RootElement.GetProperty("error").GetString());
    }

    [Fact]
    public void ToJson_DoesNotEscapeJapanese()
    {
        var snap = new SnapResult(0, "s", null, false,
            new[] { new CheckOutcome("look_block", false, "(なし)", null) });
        var r = new VisualCheckResult("扉", new[] { snap }, null);
        var json = r.ToJson();
        Assert.Contains("(なし)", json);
        Assert.Contains("扉", json);
        Assert.DoesNotContain("\\u", json);
    }

    [Fact]
    public void ToJson_IsIndented_AndSnakeCase()
    {
        var r = new VisualCheckResult("door", Array.Empty<SnapResult>(), null);
        var json = r.ToJson();
        Assert.Contains("\n", json);
        Assert.Contains("\"scenario\"", json);
    }
}
