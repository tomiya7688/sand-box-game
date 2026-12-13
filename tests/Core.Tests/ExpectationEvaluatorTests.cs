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
        public Dictionary<string, PixelBuffer> Shots { get; } = new();
        public PixelBuffer? Previous(string snapName) => Shots.TryGetValue(snapName, out var b) ? b : null;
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
        public PixelBuffer? Previous(string snapName) => null;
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

    /// <summary>列ごとの色を指定して作る 10x10 の画像。</summary>
    private static PixelBuffer Columns(Func<int, (byte R, byte G, byte B)> colorOfColumn)
    {
        const int size = 10;
        var rgba = new byte[size * size * 4];
        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                var (r, g, b) = colorOfColumn(x);
                var i = (y * size + x) * 4;
                rgba[i] = r; rgba[i + 1] = g; rgba[i + 2] = b; rgba[i + 3] = 255;
            }
        }
        return new PixelBuffer(size, size, rgba);
    }

    // ---- 前の撮影との比較・新しい画素の期待値 ----

    private static readonly double[] WholeScreen = { 0, 0, 1, 1 };

    [Fact]
    public void FrameDiffRatio_HalfChanged_IsHalf()
    {
        var before = Columns(x => ((byte)100, (byte)100, (byte)100));
        var after = Columns(x => x >= 5 ? ((byte)140, (byte)100, (byte)100) : ((byte)100, (byte)100, (byte)100));
        var probe = new FakeImageProbe { Image = after };
        probe.Shots["a"] = before;
        var r = ExpectationEvaluator.EvaluateImage(probe, new FrameDiffRatioExpect("a", WholeScreen, 3, 0.5, 0.5));
        Assert.Equal("frame_diff_ratio", r.Kind);
        Assert.True(r.Passed);
        Assert.Equal("0.5", r.Actual);
    }

    [Fact]
    public void FrameDiffRatio_LeftHalfRegion_IsZero()
    {
        var before = Columns(x => ((byte)100, (byte)100, (byte)100));
        var after = Columns(x => x >= 5 ? ((byte)140, (byte)100, (byte)100) : ((byte)100, (byte)100, (byte)100));
        var probe = new FakeImageProbe { Image = after };
        probe.Shots["a"] = before;
        var r = ExpectationEvaluator.EvaluateImage(probe, new FrameDiffRatioExpect("a", new double[] { 0, 0, 0.5, 1 }, 3, null, 0.0));
        Assert.True(r.Passed);
        Assert.Equal("0", r.Actual);
    }

    [Fact]
    public void FrameDiffRatio_DiffWithinTolerance_CountsAsSame()
    {
        // 差は 2。Tolerance 3 では変化なし、Tolerance 1 では全面が変化
        var before = Columns(x => ((byte)100, (byte)100, (byte)100));
        var after = Columns(x => ((byte)102, (byte)100, (byte)100));
        var probe = new FakeImageProbe { Image = after };
        probe.Shots["a"] = before;
        Assert.Equal("0", ExpectationEvaluator.EvaluateImage(probe, new FrameDiffRatioExpect("a", WholeScreen, 3, null, 0.0)).Actual);
        Assert.Equal("1", ExpectationEvaluator.EvaluateImage(probe, new FrameDiffRatioExpect("a", WholeScreen, 1, 1.0, null)).Actual);
    }

    [Fact]
    public void FrameDiffRatio_NoPreviousShot_Fails()
    {
        var probe = new FakeImageProbe { Image = Columns(x => ((byte)1, (byte)1, (byte)1)) };
        var r = ExpectationEvaluator.EvaluateImage(probe, new FrameDiffRatioExpect("a", WholeScreen, 3, 0.1, null));
        Assert.False(r.Passed);
        Assert.Contains("前の撮影がありません", r.Actual);
    }

    [Fact]
    public void FrameDiffRatio_SizeMismatch_Fails()
    {
        var probe = new FakeImageProbe { Image = Columns(x => ((byte)1, (byte)1, (byte)1)) };
        probe.Shots["a"] = new PixelBuffer(4, 4, new byte[4 * 4 * 4]);
        var r = ExpectationEvaluator.EvaluateImage(probe, new FrameDiffRatioExpect("a", WholeScreen, 3, 0.1, null));
        Assert.False(r.Passed);
        Assert.Contains("大きさ", r.Actual);
    }

    [Fact]
    public void PointFoamBrightness_BrightShoreOverDarkCenter_Passes()
    {
        // 上 5 行は 200、下 5 行は 50
        var probe = new FakeImageProbe { Image = BrightTop() };
        probe.Projections[new WorldPoint(1, 0, 0)] = (2, 2);
        probe.Projections[new WorldPoint(2, 0, 0)] = (2, 7);
        var r = ExpectationEvaluator.EvaluateImage(probe, new PointFoamBrightnessExpect(new WorldPoint(1, 0, 0), new WorldPoint(2, 0, 0), 149));
        Assert.Equal("point_foam_brightness", r.Kind);
        Assert.True(r.Passed);
        Assert.Equal("150", r.Actual);
    }

    [Fact]
    public void PointFoamBrightness_BelowMin_Fails()
    {
        var probe = new FakeImageProbe { Image = BrightTop() };
        probe.Projections[new WorldPoint(1, 0, 0)] = (2, 2);
        probe.Projections[new WorldPoint(2, 0, 0)] = (2, 7);
        var r = ExpectationEvaluator.EvaluateImage(probe, new PointFoamBrightnessExpect(new WorldPoint(1, 0, 0), new WorldPoint(2, 0, 0), 151));
        Assert.False(r.Passed);
        Assert.Equal("150", r.Actual);
    }

    [Fact]
    public void PointColorDistance_SameColor_IsZero()
    {
        var probe = new FakeImageProbe { Image = Rows(y => ((byte)30, (byte)40, (byte)0)) };
        probe.Projections[new WorldPoint(1, 0, 0)] = (2, 2);
        probe.Projections[new WorldPoint(2, 0, 0)] = (5, 5);
        var r = ExpectationEvaluator.EvaluateImage(probe, new PointColorDistanceExpect(new WorldPoint(1, 0, 0), new WorldPoint(2, 0, 0), null, 0));
        Assert.Equal("point_color_distance", r.Kind);
        Assert.True(r.Passed);
        Assert.Equal("0", r.Actual);
    }

    [Fact]
    public void PointColorDistance_BlackAndThirtyFortyZero_IsFifty()
    {
        var probe = new FakeImageProbe { Image = Rows(y => y < 5 ? ((byte)0, (byte)0, (byte)0) : ((byte)30, (byte)40, (byte)0)) };
        probe.Projections[new WorldPoint(1, 0, 0)] = (2, 2);
        probe.Projections[new WorldPoint(2, 0, 0)] = (2, 7);
        var inside = ExpectationEvaluator.EvaluateImage(probe, new PointColorDistanceExpect(new WorldPoint(1, 0, 0), new WorldPoint(2, 0, 0), 50, 50));
        Assert.True(inside.Passed);
        Assert.Equal("50", inside.Actual);
        var outside = ExpectationEvaluator.EvaluateImage(probe, new PointColorDistanceExpect(new WorldPoint(1, 0, 0), new WorldPoint(2, 0, 0), null, 49));
        Assert.False(outside.Passed);
    }

    [Fact]
    public void PointBlueRedDelta_DifferenceOfThirty_Passes()
    {
        // 上は B-R = 90、下は B-R = 60
        var probe = new FakeImageProbe { Image = Rows(y => y < 5 ? ((byte)10, (byte)0, (byte)100) : ((byte)40, (byte)0, (byte)100)) };
        probe.Projections[new WorldPoint(1, 0, 0)] = (2, 2);
        probe.Projections[new WorldPoint(2, 0, 0)] = (2, 7);
        var pass = ExpectationEvaluator.EvaluateImage(probe, new PointBlueRedDeltaExpect(new WorldPoint(1, 0, 0), new WorldPoint(2, 0, 0), 30));
        Assert.Equal("point_blue_red_delta", pass.Kind);
        Assert.True(pass.Passed);
        Assert.Equal("30", pass.Actual);
        var fail = ExpectationEvaluator.EvaluateImage(probe, new PointBlueRedDeltaExpect(new WorldPoint(1, 0, 0), new WorldPoint(2, 0, 0), 31));
        Assert.False(fail.Passed);
    }

    [Fact]
    public void NewPointExpectations_NotProjectable_FailWithReason()
    {
        var probe = new FakeImageProbe { Image = BrightTop() };
        var p = new WorldPoint(9, 9, 9);
        var results = new[]
        {
            ExpectationEvaluator.EvaluateImage(probe, new PointFoamBrightnessExpect(p, p, 0)),
            ExpectationEvaluator.EvaluateImage(probe, new PointColorDistanceExpect(p, p, 0, null)),
            ExpectationEvaluator.EvaluateImage(probe, new PointBlueRedDeltaExpect(p, p, 0)),
        };
        foreach (var r in results)
        {
            Assert.False(r.Passed);
            Assert.Equal("投影できません（カメラの後ろか画面外）", r.Actual);
        }
    }

    [Fact]
    public void NewExpectations_AreImageExpectations()
    {
        Assert.True(ExpectationEvaluator.IsImageExpectation(new FrameDiffRatioExpect("a", WholeScreen, 3, 0, null)));
        Assert.True(ExpectationEvaluator.IsImageExpectation(new PointFoamBrightnessExpect(default, default, 0)));
        Assert.True(ExpectationEvaluator.IsImageExpectation(new PointColorDistanceExpect(default, default, 0, null)));
        Assert.True(ExpectationEvaluator.IsImageExpectation(new PointBlueRedDeltaExpect(default, default, 0)));
    }
}
