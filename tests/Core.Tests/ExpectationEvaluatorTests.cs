using Range = SandBox.Core.Range;
using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class ExpectationEvaluatorTests
{
    /// <summary>偽の IGameProbe。テストごとに値を設定する。</summary>
    private sealed class FakeProbe : IGameProbe
    {
        public string Selected { get; set; } = "base:stone";
        public string? Look { get; set; }
        public Dictionary<WorldPos, string> Blocks { get; } = new();
        public Dictionary<WorldPos, string> States { get; } = new();

        public string SelectedBlock() => Selected;
        public string? LookBlock() => Look;
        public string? BlockAt(WorldPos pos) => Blocks.TryGetValue(pos, out var b) ? b : null;
        public string? StateAt(WorldPos pos) => States.TryGetValue(pos, out var s) ? s : null;
    }

    private static readonly WorldPos Door = new(8, 9, 4);

    [Fact]
    public void SelectedBlock_Passes_WhenSame()
    {
        var probe = new FakeProbe { Selected = "base:stone" };
        var r = ExpectationEvaluator.Evaluate(probe, new SelectedBlockExpect("base:stone"));
        Assert.Equal("selected_block", r.Kind);
        Assert.True(r.Passed);
        Assert.Equal("base:stone", r.Expected);
        Assert.Equal("base:stone", r.Actual);
    }

    [Fact]
    public void SelectedBlock_Fails_WithActual()
    {
        var probe = new FakeProbe { Selected = "base:stone" };
        var r = ExpectationEvaluator.Evaluate(probe, new SelectedBlockExpect("base:door"));
        Assert.False(r.Passed);
        Assert.Equal("base:door", r.Expected);
        Assert.Equal("base:stone", r.Actual);
    }

    [Fact]
    public void LookBlock_NullExpected_PassesWhenProbeNull()
    {
        var probe = new FakeProbe { Look = null };
        var r = ExpectationEvaluator.Evaluate(probe, new LookBlockExpect(null));
        Assert.Equal("look_block", r.Kind);
        Assert.True(r.Passed);
        Assert.Equal("(なし)", r.Expected);
        Assert.Null(r.Actual);
    }

    [Fact]
    public void LookBlock_NullExpected_FailsWhenProbeHitsBlock()
    {
        var probe = new FakeProbe { Look = "base:stone" };
        var r = ExpectationEvaluator.Evaluate(probe, new LookBlockExpect(null));
        Assert.False(r.Passed);
        Assert.Equal("base:stone", r.Actual);
    }

    [Fact]
    public void LookBlock_Expected_FailsWhenProbeNull_ActualNull()
    {
        var probe = new FakeProbe { Look = null };
        var r = ExpectationEvaluator.Evaluate(probe, new LookBlockExpect("base:door"));
        Assert.False(r.Passed);
        Assert.Equal("base:door", r.Expected);
        Assert.Null(r.Actual);
    }

    [Fact]
    public void LookBlock_Expected_Passes_WhenSame()
    {
        var probe = new FakeProbe { Look = "base:door" };
        var r = ExpectationEvaluator.Evaluate(probe, new LookBlockExpect("base:door"));
        Assert.True(r.Passed);
        Assert.Equal("base:door", r.Actual);
    }

    [Fact]
    public void BlockAt_Passes_WhenSame()
    {
        var probe = new FakeProbe();
        probe.Blocks[Door] = "base:door";
        var r = ExpectationEvaluator.Evaluate(probe, new BlockAtExpect(Door, "base:door"));
        Assert.Equal("block_at", r.Kind);
        Assert.True(r.Passed);
        Assert.Equal("(8,9,4)=base:door", r.Expected);
        Assert.Equal("base:door", r.Actual);
    }

    [Fact]
    public void BlockAt_Fails_WithActual()
    {
        var probe = new FakeProbe();
        probe.Blocks[Door] = "base:stone";
        var r = ExpectationEvaluator.Evaluate(probe, new BlockAtExpect(Door, "base:door"));
        Assert.False(r.Passed);
        Assert.Equal("base:stone", r.Actual);
    }

    [Fact]
    public void BlockAt_Unloaded_FailsWithNullActual()
    {
        var probe = new FakeProbe();
        var r = ExpectationEvaluator.Evaluate(probe, new BlockAtExpect(Door, "base:door"));
        Assert.False(r.Passed);
        Assert.Null(r.Actual);
    }

    [Fact]
    public void StateAt_Passes_WhenSame()
    {
        var probe = new FakeProbe();
        probe.States[Door] = "open";
        var r = ExpectationEvaluator.Evaluate(probe, new StateAtExpect(Door, "open"));
        Assert.Equal("state_at", r.Kind);
        Assert.True(r.Passed);
        Assert.Equal("(8,9,4)=open", r.Expected);
        Assert.Equal("open", r.Actual);
    }

    [Fact]
    public void StateAt_Fails_WithActual()
    {
        var probe = new FakeProbe();
        probe.States[Door] = "closed";
        var r = ExpectationEvaluator.Evaluate(probe, new StateAtExpect(Door, "open"));
        Assert.False(r.Passed);
        Assert.Equal("closed", r.Actual);
    }

    [Fact]
    public void StateAt_NoState_FailsWithNullActual()
    {
        var probe = new FakeProbe();
        var r = ExpectationEvaluator.Evaluate(probe, new StateAtExpect(Door, "open"));
        Assert.False(r.Passed);
        Assert.Null(r.Actual);
    }

    // ---- 画素の期待値 ----

    private sealed class FakeImageProbe : IImageProbe
    {
        public PixelBuffer? Image { get; set; }
        public Dictionary<WorldPoint, (int X, int Y)> Projections { get; } = new();
        public PixelBuffer? Screen() => Image;
        public (int X, int Y)? ProjectToScreen(WorldPoint p) => Projections.TryGetValue(p, out var v) ? v : null;
    }

    /// <summary>行ごとの色を指定して作る 10x10 の画像。</summary>
    private static PixelBuffer Rows(Func<int, (byte R, byte G, byte B)> colorOfRow)
    {
        const int size = 10;
        var rgba = new byte[size * size * 4];
        for (var y = 0; y < size; y++)
        {
            var (r, g, b) = colorOfRow(y);
            for (var x = 0; x < size; x++)
            {
                var i = (y * size + x) * 4;
                rgba[i] = r; rgba[i + 1] = g; rgba[i + 2] = b; rgba[i + 3] = 255;
            }
        }
        return new PixelBuffer(size, size, rgba);
    }

    private static readonly Band Upper = new(0, 0.5);
    private static readonly Band Lower = new(0.5, 1);
    private static readonly Range Any = new(0, 255);

    private static PixelBuffer BrightTop() => Rows(y => y < 5 ? ((byte)200, (byte)200, (byte)200) : ((byte)50, (byte)50, (byte)50));

    [Fact]
    public void BandLuminanceDelta_Passes()
    {
        var probe = new FakeImageProbe { Image = BrightTop() };
        var r = ExpectationEvaluator.EvaluateImage(probe, new BandLuminanceDeltaExpect(Upper, Lower, 100));
        Assert.Equal("band_luminance_delta", r.Kind);
        Assert.True(r.Passed);
    }

    [Fact]
    public void BandLuminanceDelta_Fails()
    {
        var probe = new FakeImageProbe { Image = BrightTop() };
        var r = ExpectationEvaluator.EvaluateImage(probe, new BandLuminanceDeltaExpect(Upper, Lower, 200));
        Assert.False(r.Passed);
        Assert.NotNull(r.Actual);
    }

    [Fact]
    public void BandBlueRedDelta_Passes()
    {
        var probe = new FakeImageProbe { Image = Rows(y => y < 5 ? ((byte)50, (byte)100, (byte)200) : ((byte)200, (byte)100, (byte)50)) };
        var r = ExpectationEvaluator.EvaluateImage(probe, new BandBlueRedDeltaExpect(Upper, Lower, 200));
        Assert.Equal("band_blue_red_delta", r.Kind);
        Assert.True(r.Passed);
    }

    [Fact]
    public void BandBlueRedDelta_Fails_WhenDeltaBelowMin()
    {
        // 上: B-R = 150、下: B-R = -150 なので差は 300
        var probe = new FakeImageProbe { Image = Rows(y => y < 5 ? ((byte)50, (byte)100, (byte)200) : ((byte)200, (byte)100, (byte)50)) };
        var r = ExpectationEvaluator.EvaluateImage(probe, new BandBlueRedDeltaExpect(Upper, Lower, 301));
        Assert.False(r.Passed);
        Assert.Equal("300", r.Actual);
    }

    private sealed class ThrowingImageProbe : IImageProbe
    {
        public PixelBuffer? Screen() => throw new InvalidOperationException("boom");
        public (int X, int Y)? ProjectToScreen(WorldPoint p) => null;
    }

    [Fact]
    public void EvaluateImage_InvalidOperationFromProbe_ReturnsFailedWithReason()
    {
        var r = ExpectationEvaluator.EvaluateImage(new ThrowingImageProbe(), new BandLuminanceDeltaExpect(Upper, Lower, 1));
        Assert.False(r.Passed);
        Assert.Contains("boom", r.Actual);
    }

    [Fact]
    public void ImageMeanColor_Passes()
    {
        var probe = new FakeImageProbe { Image = Rows(_ => ((byte)100, (byte)150, (byte)200)) };
        var r = ExpectationEvaluator.EvaluateImage(probe,
            new ImageMeanColorExpect(new Range(90, 110), new Range(140, 160), new Range(190, 210), new Range(0.4, 0.6)));
        Assert.Equal("image_mean_color", r.Kind);
        Assert.True(r.Passed);
    }

    [Fact]
    public void ImageMeanColor_Fails()
    {
        var probe = new FakeImageProbe { Image = Rows(_ => ((byte)100, (byte)150, (byte)200)) };
        var r = ExpectationEvaluator.EvaluateImage(probe,
            new ImageMeanColorExpect(new Range(0, 50), Any, Any, new Range(0, 1)));
        Assert.False(r.Passed);
        Assert.NotNull(r.Actual);
    }

    private static readonly WorldPoint PA = new(1, 0, 0);
    private static readonly WorldPoint PB = new(2, 0, 0);

    private static FakeImageProbe TwoPointProbe(PixelBuffer img)
    {
        var p = new FakeImageProbe { Image = img };
        p.Projections[PA] = (5, 2);
        p.Projections[PB] = (5, 7);
        return p;
    }

    [Fact]
    public void PointLuminanceRatio_Passes()
    {
        var probe = TwoPointProbe(BrightTop());   // 200 / 50 = 4
        var r = ExpectationEvaluator.EvaluateImage(probe, new PointLuminanceRatioExpect(PA, PB, 3, 5));
        Assert.Equal("point_luminance_ratio", r.Kind);
        Assert.True(r.Passed);
    }

    [Fact]
    public void PointLuminanceRatio_Fails()
    {
        var probe = TwoPointProbe(BrightTop());
        var r = ExpectationEvaluator.EvaluateImage(probe, new PointLuminanceRatioExpect(PA, PB, 5, null));
        Assert.False(r.Passed);
    }

    [Fact]
    public void PointFogDistance_Passes()
    {
        // Fog = (238,214,182)。near は霧から遠く、far は霧に近い
        var img = Rows(y => y < 5 ? ((byte)40, (byte)40, (byte)40) : ((byte)230, (byte)210, (byte)180));
        var probe = TwoPointProbe(img);
        var r = ExpectationEvaluator.EvaluateImage(probe, new PointFogDistanceExpect(PA, PB, 100));
        Assert.Equal("point_fog_distance", r.Kind);
        Assert.True(r.Passed);
    }

    [Fact]
    public void PointExpect_ProjectionNull_FailsWithReason()
    {
        var probe = new FakeImageProbe { Image = BrightTop() };
        var r = ExpectationEvaluator.EvaluateImage(probe, new PointLuminanceRatioExpect(PA, PB, 1, null));
        Assert.False(r.Passed);
        Assert.Contains("投影", r.Actual);
    }

    [Fact]
    public void EvaluateImage_ScreenNull_Fails()
    {
        var probe = new FakeImageProbe { Image = null };
        var r = ExpectationEvaluator.EvaluateImage(probe, new BandLuminanceDeltaExpect(Upper, Lower, 1));
        Assert.False(r.Passed);
        Assert.NotNull(r.Actual);
    }

    [Fact]
    public void IsImageExpectation_TrueForImageKinds_FalseForOthers()
    {
        Assert.True(ExpectationEvaluator.IsImageExpectation(new BandLuminanceDeltaExpect(Upper, Lower, 1)));
        Assert.True(ExpectationEvaluator.IsImageExpectation(new PointFogDistanceExpect(PA, PB, 1)));
        Assert.False(ExpectationEvaluator.IsImageExpectation(new SelectedBlockExpect("base:stone")));
    }

    // ---- region_variation ----

    private static PixelBuffer Checker()
    {
        const int size = 10;
        var rgba = new byte[size * size * 4];
        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                var v = (byte)((x + y) % 2 == 0 ? 220 : 40);
                var i = (y * size + x) * 4;
                rgba[i] = v; rgba[i + 1] = v; rgba[i + 2] = v; rgba[i + 3] = 255;
            }
        }
        return new PixelBuffer(size, size, rgba);
    }

    [Fact]
    public void RegionVariation_Checkerboard_Passes()
    {
        var probe = new FakeImageProbe { Image = Checker() };
        probe.Projections[PA] = (5, 5);
        var r = ExpectationEvaluator.EvaluateImage(probe, new RegionVariationExpect(PA, 2, 1.0));
        Assert.Equal("region_variation", r.Kind);
        Assert.True(r.Passed);
    }

    [Fact]
    public void RegionVariation_Uniform_Fails()
    {
        var probe = new FakeImageProbe { Image = Rows(_ => ((byte)100, (byte)100, (byte)100)) };
        probe.Projections[PA] = (5, 5);
        var r = ExpectationEvaluator.EvaluateImage(probe, new RegionVariationExpect(PA, 2, 1.0));
        Assert.False(r.Passed);
    }

    [Fact]
    public void RegionVariation_ProjectionNull_FailsWithReason()
    {
        var probe = new FakeImageProbe { Image = Checker() };
        var r = ExpectationEvaluator.EvaluateImage(probe, new RegionVariationExpect(PA, 2, 1.0));
        Assert.False(r.Passed);
        Assert.Contains("投影", r.Actual);
    }

    [Fact]
    public void IsImageExpectation_TrueForRegionVariation()
    {
        Assert.True(ExpectationEvaluator.IsImageExpectation(new RegionVariationExpect(PA, 4, 1.0)));
    }
}
