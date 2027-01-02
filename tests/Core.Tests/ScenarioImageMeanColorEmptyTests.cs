using SandBox.Core;

namespace Core.Tests;

/// <summary>
/// 画像の平均色（image_mean_color）の検査で、条件が 1 つも無い空のオブジェクトを読み込みの時点で拒否することを確かめる（#195）。
/// 空の検査は既定の範囲が全ての値を含むため、何を検査しても合格になっていた。
/// また、同じキーが重複した台本は、黙って片方を捨てずに拒否されることも確かめる（#195 の 2）。
/// </summary>
public class ScenarioImageMeanColorEmptyTests
{
    private static string SnapWith(string expectJson) =>
        "{\"name\":\"n\",\"setup\":{},\"steps\":[{\"snap\":\"a\",\"expect\":[" + expectJson + "]}]}";

    [Fact]
    public void EmptyImageMeanColorObjectIsRejectedAtParse()
    {
        var s = ScenarioJson.Parse(SnapWith("{\"image_mean_color\":{}}"), out var error);

        Assert.Null(s);
        Assert.Contains("image_mean_color", error);
    }

    [Fact]
    public void ImageMeanColorWithOneConditionStillParses()
    {
        var s = ScenarioJson.Parse(SnapWith("{\"image_mean_color\":{\"g\":[0,255]}}"), out var error);

        Assert.NotNull(s);
        Assert.True(string.IsNullOrEmpty(error), error);
    }

    [Fact]
    public void DuplicateKeyInImageMeanColorIsRejectedNotSilentlyDropped()
    {
        var s = ScenarioJson.Parse(SnapWith("{\"image_mean_color\":{\"r\":[0,10],\"r\":[200,255]}}"), out var error);

        Assert.Null(s);
        Assert.False(string.IsNullOrEmpty(error));
    }
}
