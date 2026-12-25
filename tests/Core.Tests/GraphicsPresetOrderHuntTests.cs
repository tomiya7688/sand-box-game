using SandBox.Core;
using Xunit;

namespace Core.Tests;

// 画質設定の順序の探索。High ≥ Medium ≥ Low を全項目で確かめ、未知・欠落の名前で落ちないことを確かめる。
// 「高いほど良い」は、描画距離・MSAA・倍率・影・FXAA・Glow・影の品質・予算（再構築・生成の件数）で読む。
public class GraphicsPresetOrderHuntTests
{
    private static GraphicsPreset Low => GraphicsPresets.Get(GraphicsPresetId.Low);
    private static GraphicsPreset Medium => GraphicsPresets.Get(GraphicsPresetId.Medium);
    private static GraphicsPreset High => GraphicsPresets.Get(GraphicsPresetId.High);

    private static void AssertOrdered(string axis, Func<GraphicsPreset, double> value)
    {
        var low = value(Low);
        var medium = value(Medium);
        var high = value(High);

        Assert.True(medium >= low, $"{axis}: Medium({medium}) が Low({low}) より低い");
        Assert.True(high >= medium, $"{axis}: High({high}) が Medium({medium}) より低い");
    }

    private static double B(bool v) => v ? 1 : 0;

    [Fact]
    public void ViewDistance_HighAtLeastMediumAtLeastLow()
        => AssertOrdered("ViewDistanceChunks", p => p.ViewDistanceChunks);

    [Fact]
    public void Msaa_HighAtLeastMediumAtLeastLow()
        => AssertOrdered("Msaa", p => p.Msaa);

    [Fact]
    public void RenderScale_HighAtLeastMediumAtLeastLow()
        => AssertOrdered("RenderScale", p => p.RenderScale);

    [Fact]
    public void ShadowsEnabled_HighAtLeastMediumAtLeastLow()
        => AssertOrdered("ShadowsEnabled", p => B(p.ShadowsEnabled));

    [Fact]
    public void ShadowAtlasSize_HighAtLeastMediumAtLeastLow()
        => AssertOrdered("ShadowAtlasSize", p => p.ShadowAtlasSize);

    [Fact]
    public void ShadowMaxDistance_HighAtLeastMediumAtLeastLow()
        => AssertOrdered("ShadowMaxDistance", p => p.ShadowMaxDistance);

    [Fact]
    public void Fxaa_HighAtLeastMediumAtLeastLow()
        => AssertOrdered("Fxaa", p => B(p.Fxaa));

    [Fact]
    public void GlowEnabled_HighAtLeastMediumAtLeastLow()
        => AssertOrdered("GlowEnabled", p => B(p.GlowEnabled));

    [Fact]
    public void MaxRebuildPerFrame_HighAtLeastMediumAtLeastLow()
        => AssertOrdered("MaxRebuildPerFrame", p => p.MaxRebuildPerFrame);

    [Fact]
    public void MaxGeneratePerFrame_HighAtLeastMediumAtLeastLow()
        => AssertOrdered("MaxGeneratePerFrame", p => p.MaxGeneratePerFrame);

    [Fact]
    public void Default_IsNotLowerThanLowAndNotHigherThanHigh()
    {
        var def = GraphicsPresets.Get(GraphicsPresets.Default);
        Assert.True(def.ViewDistanceChunks >= Low.ViewDistanceChunks && def.ViewDistanceChunks <= High.ViewDistanceChunks);
        Assert.True(def.Msaa >= Low.Msaa && def.Msaa <= High.Msaa);
    }

    [Fact]
    public void Get_UnknownEnumValue_ThrowsDocumentedArgumentOutOfRange()
    {
        // Get の XML コメントに「未知」とあり、例外で知らせる作り。Main.cs は保存値からしか呼ばない。
        Assert.Throws<ArgumentOutOfRangeException>(() => GraphicsPresets.Get((GraphicsPresetId)99));
    }

    [Fact]
    public void Next_UnknownEnumValue_ThrowsDocumentedArgumentOutOfRange()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => GraphicsPresets.Next((GraphicsPresetId)99));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Ultra")]
    [InlineData("Medium ")]
    public void TryParse_MissingOrUnknownName_ReturnsFalseWithoutThrowing(string? text)
    {
        var ok = GraphicsPresets.TryParse(text, out var id);

        Assert.False(ok);
        Assert.Equal(default, id);
    }

    [Fact]
    public void GraphicsSettingsStore_PresetKeyMissing_LoadsDefaultWithoutThrowing()
    {
        var dir = Path.Combine(Path.GetTempPath(), "bhgfx-order-hunt-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var path = Path.Combine(dir, "graphics.json");
            File.WriteAllText(path, "{\"version\":1}");

            var result = GraphicsSettingsStore.Load(path, new DateTime(2026, 12, 25));

            Assert.Equal(GraphicsPresets.Default, result.Preset);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }
}
