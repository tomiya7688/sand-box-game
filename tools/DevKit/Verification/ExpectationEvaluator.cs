namespace SandBox.Core;

/// <summary>1 つの検査の結果。Kind は selected_block / look_block / block_at / state_at のいずれか。</summary>
public sealed record CheckOutcome(string Kind, bool Passed, string Expected, string? Actual);

/// <summary>Expectation を IGameProbe の値と照らして、結果を返す。</summary>
public static class ExpectationEvaluator
{
    private const string NothingText = "（なし）";

    public static CheckOutcome Evaluate(IGameProbe probe, Expectation e) => e switch
    {
        SelectedBlockExpect s => EvaluateSelected(probe, s),
        LookBlockExpect l => EvaluateLook(probe, l),
        BlockAtExpect b => EvaluateBlockAt(probe, b),
        BlockCountExpect bc => EvaluateBlockCount(probe, bc),
        StateAtExpect st => EvaluateStateAt(probe, st),
        PlayerInExpect p => EvaluatePlayerIn(probe, p),
        FlyingExpect f => new CheckOutcome("flying", probe.Flying() == f.Value, f.Value.ToString(), probe.Flying()?.ToString()),
        _ => throw new InvalidOperationException($"未対応の検査です: {e.GetType().Name}"),
    };

    private const int PointWindowHalf = 2; // 5x5 窓

    /// <summary>画素の期待値か。呼び出し側はこれで Evaluate と EvaluateImage を振り分ける。</summary>
    public static bool IsImageExpectation(Expectation e) =>
        e is BandLuminanceDeltaExpect or BandBlueRedDeltaExpect or ImageMeanColorExpect
            or PointLuminanceRatioExpect or PointFogDistanceExpect or RegionVariationExpect
            or FrameDiffRatioExpect or PointFoamBrightnessExpect or PointColorDistanceExpect or PointBlueRedDeltaExpect;

    /// <summary>画素の期待値を評価する。例外は外へ出さず、Passed=false と Actual の理由で返す。</summary>
    public static CheckOutcome EvaluateImage(IImageProbe probe, Expectation e)
    {
        var kind = ImageKind(e);
        var expected = ImageExpected(e);
        try
        {
            var img = probe.Screen();
            if (img is null) return new CheckOutcome(kind, false, expected, "画像がありません");
            return e switch
            {
                BandLuminanceDeltaExpect b => BandDelta(kind, expected, img, b.A, b.B, b.MinDelta, false),
                BandBlueRedDeltaExpect b => BandDelta(kind, expected, img, b.A, b.B, b.MinDelta, true),
                ImageMeanColorExpect m => MeanColor(kind, expected, img, m),
                PointLuminanceRatioExpect r => LuminanceRatio(kind, expected, probe, img, r),
                PointFogDistanceExpect f => FogDistance(kind, expected, probe, img, f),
                RegionVariationExpect v => Variation(kind, expected, probe, img, v),
                FrameDiffRatioExpect f => FrameDiff(kind, expected, probe, img, f),
                PointFoamBrightnessExpect f => FoamBrightness(kind, expected, probe, img, f),
                PointColorDistanceExpect c => ColorDistance(kind, expected, probe, img, c),
                PointBlueRedDeltaExpect d => PointBlueRed(kind, expected, probe, img, d),
                _ => throw new InvalidOperationException($"未対応の検査です: {e.GetType().Name}"),
            };
        }
        catch (Exception ex)
        {
            return new CheckOutcome(kind, false, expected, "評価に失敗: " + ex.Message);
        }
    }

    private static string ImageKind(Expectation e) => e switch
    {
        BandLuminanceDeltaExpect => "band_luminance_delta",
        BandBlueRedDeltaExpect => "band_blue_red_delta",
        ImageMeanColorExpect => "image_mean_color",
        PointLuminanceRatioExpect => "point_luminance_ratio",
        PointFogDistanceExpect => "point_fog_distance",
        RegionVariationExpect => "region_variation",
        FrameDiffRatioExpect => "frame_diff_ratio",
        PointFoamBrightnessExpect => "point_foam_brightness",
        PointColorDistanceExpect => "point_color_distance",
        PointBlueRedDeltaExpect => "point_blue_red_delta",
        _ => throw new InvalidOperationException($"未対応の検査です: {e.GetType().Name}"),
    };

    private static string ImageExpected(Expectation e) => e switch
    {
        BandLuminanceDeltaExpect b => $"輝度差 >= {F(b.MinDelta)}",
        BandBlueRedDeltaExpect b => $"青赤差 >= {F(b.MinDelta)}",
        ImageMeanColorExpect m => $"R{R(m.R)} G{R(m.G)} B{R(m.B)} 彩度{R(m.Saturation)}",
        PointLuminanceRatioExpect r => $"輝度比 {(r.Min is null ? "" : ">= " + F(r.Min.Value))}{(r.Min is not null && r.Max is not null ? " かつ " : "")}{(r.Max is null ? "" : "<= " + F(r.Max.Value))}",
        PointFogDistanceExpect f => $"霧距離の差 >= {F(f.MinGain)}",
        RegionVariationExpect v => $"輝度の標準偏差 >= {F(v.MinStdDev)}",
        FrameDiffRatioExpect f => $"前の撮影（{f.Against}）との差の割合 {RangeText(f.Min, f.Max)}",
        PointFoamBrightnessExpect f => $"泡の輝度差 >= {F(f.MinDelta)}",
        PointColorDistanceExpect c => $"平均色の距離 {RangeText(c.Min, c.Max)}",
        PointBlueRedDeltaExpect d => $"青赤差の差 >= {F(d.MinDelta)}",
        _ => "",
    };

    private static string F(double v) => v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
    private static string R(Range r) => $"[{F(r.Min)},{F(r.Max)}]";

    private static string RangeText(double? min, double? max) =>
        $"{(min is null ? "" : ">= " + F(min.Value))}{(min is not null && max is not null ? " かつ " : "")}{(max is null ? "" : "<= " + F(max.Value))}";

    private static CheckOutcome BandDelta(string kind, string expected, PixelBuffer img, Band a, Band b, double min, bool blueRed)
    {
        double Value(Band band)
        {
            var m = ImageMetrics.MeanColor(img, ImageMetrics.Band(img, band.Top, band.Bottom));
            return blueRed ? m.B - m.R : ImageMetrics.Luminance(m.R, m.G, m.B);
        }
        var delta = Value(a) - Value(b);
        return new CheckOutcome(kind, delta >= min, expected, F(delta));
    }

    private static CheckOutcome MeanColor(string kind, string expected, PixelBuffer img, ImageMeanColorExpect e)
    {
        var m = ImageMetrics.MeanColor(img, new PixelRect(0, 0, img.Width, img.Height));
        var sat = ImageMetrics.Saturation(m);
        bool In(Range r, double v) => v >= r.Min && v <= r.Max;
        var passed = In(e.R, m.R) && In(e.G, m.G) && In(e.B, m.B) && In(e.Saturation, sat);
        return new CheckOutcome(kind, passed, expected, $"R={F(m.R)} G={F(m.G)} B={F(m.B)} 彩度={F(sat)}");
    }

    private static PixelRect? PointWindow(IImageProbe probe, PixelBuffer img, WorldPoint p)
    {
        var s = probe.ProjectToScreen(p);
        if (s is null || s.Value.X < 0 || s.Value.Y < 0 || s.Value.X >= img.Width || s.Value.Y >= img.Height) return null;
        return ImageMetrics.WindowAround(img, s.Value.X, s.Value.Y, PointWindowHalf);
    }

    private static CheckOutcome LuminanceRatio(string kind, string expected, IImageProbe probe, PixelBuffer img, PointLuminanceRatioExpect e)
    {
        var a = PointWindow(probe, img, e.A);
        var b = PointWindow(probe, img, e.B);
        if (a is null || b is null) return new CheckOutcome(kind, false, expected, "投影できません（カメラの後ろか画面外）");
        var lb = ImageMetrics.MeanLuminance(img, b.Value);
        if (lb <= 0) return new CheckOutcome(kind, false, expected, "B の輝度が 0 のため比を計算できません");
        var ratio = ImageMetrics.MeanLuminance(img, a.Value) / lb;
        var passed = (e.Min is null || ratio >= e.Min) && (e.Max is null || ratio <= e.Max);
        return new CheckOutcome(kind, passed, expected, F(ratio));
    }

    private static CheckOutcome Variation(string kind, string expected, IImageProbe probe, PixelBuffer img, RegionVariationExpect e)
    {
        var s = probe.ProjectToScreen(e.At);
        if (s is null || s.Value.X < 0 || s.Value.Y < 0 || s.Value.X >= img.Width || s.Value.Y >= img.Height)
            return new CheckOutcome(kind, false, expected, "投影できません（カメラの後ろか画面外）");
        var window = ImageMetrics.WindowAround(img, s.Value.X, s.Value.Y, e.Half);
        var sd = ImageMetrics.LuminanceStdDev(img, window);
        return new CheckOutcome(kind, sd >= e.MinStdDev, expected, F(sd));
    }

    private static CheckOutcome FrameDiff(string kind, string expected, IImageProbe probe, PixelBuffer img, FrameDiffRatioExpect e)
    {
        var before = probe.Previous(e.Against);
        if (before is null) return new CheckOutcome(kind, false, expected, $"前の撮影がありません: {e.Against}");
        if (before.Width != img.Width || before.Height != img.Height)
            return new CheckOutcome(kind, false, expected, $"画像の大きさが違います: {before.Width}x{before.Height} と {img.Width}x{img.Height}");
        var rect = RegionRect(img, e.Region);
        var ratio = ImageMetrics.DiffRatio(before, img, rect, e.Tolerance);
        var passed = (e.Min is null || ratio >= e.Min) && (e.Max is null || ratio <= e.Max);
        return new CheckOutcome(kind, passed, expected, F(ratio));
    }

    /// <summary>画面の 0..1 の割合（x0,y0,x1,y1）を画素の矩形へ変換する。右下は含まない。</summary>
    private static PixelRect RegionRect(PixelBuffer img, double[] region)
    {
        var x0 = (int)Math.Floor(region[0] * img.Width);
        var y0 = (int)Math.Floor(region[1] * img.Height);
        var x1 = Math.Min(img.Width, (int)Math.Ceiling(region[2] * img.Width));
        var y1 = Math.Min(img.Height, (int)Math.Ceiling(region[3] * img.Height));
        return new PixelRect(x0, y0, x1 - x0, y1 - y0);
    }

    private static CheckOutcome FoamBrightness(string kind, string expected, IImageProbe probe, PixelBuffer img, PointFoamBrightnessExpect e)
    {
        var shore = PointWindow(probe, img, e.Shore);
        var center = PointWindow(probe, img, e.Center);
        if (shore is null || center is null) return new CheckOutcome(kind, false, expected, "投影できません（カメラの後ろか画面外）");
        var delta = ImageMetrics.MeanLuminance(img, shore.Value) - ImageMetrics.MeanLuminance(img, center.Value);
        return new CheckOutcome(kind, delta >= e.MinDelta, expected, F(delta));
    }

    private static CheckOutcome ColorDistance(string kind, string expected, IImageProbe probe, PixelBuffer img, PointColorDistanceExpect e)
    {
        var a = PointWindow(probe, img, e.A);
        var b = PointWindow(probe, img, e.B);
        if (a is null || b is null) return new CheckOutcome(kind, false, expected, "投影できません（カメラの後ろか画面外）");
        var ma = ImageMetrics.MeanColor(img, a.Value);
        var mb = ImageMetrics.MeanColor(img, b.Value);
        var dist = Math.Sqrt(Math.Pow(ma.R - mb.R, 2) + Math.Pow(ma.G - mb.G, 2) + Math.Pow(ma.B - mb.B, 2));
        var passed = (e.Min is null || dist >= e.Min) && (e.Max is null || dist <= e.Max);
        return new CheckOutcome(kind, passed, expected, F(dist));
    }

    private static CheckOutcome PointBlueRed(string kind, string expected, IImageProbe probe, PixelBuffer img, PointBlueRedDeltaExpect e)
    {
        var a = PointWindow(probe, img, e.A);
        var b = PointWindow(probe, img, e.B);
        if (a is null || b is null) return new CheckOutcome(kind, false, expected, "投影できません（カメラの後ろか画面外）");
        var ma = ImageMetrics.MeanColor(img, a.Value);
        var mb = ImageMetrics.MeanColor(img, b.Value);
        var delta = (ma.B - ma.R) - (mb.B - mb.R);
        return new CheckOutcome(kind, delta >= e.MinDelta, expected, F(delta));
    }

    private static CheckOutcome FogDistance(string kind, string expected, IImageProbe probe, PixelBuffer img, PointFogDistanceExpect e)
    {
        var nearRect = PointWindow(probe, img, e.Near);
        var farRect = PointWindow(probe, img, e.Far);
        if (nearRect is null || farRect is null) return new CheckOutcome(kind, false, expected, "投影できません（カメラの後ろか画面外）");
        var near = ImageMetrics.MeanColor(img, nearRect.Value);
        var far = ImageMetrics.MeanColor(img, farRect.Value);
        var fog = VisualPalette.Fog;
        double Dist(RgbMean m) => Math.Sqrt(Math.Pow(m.R - fog.R, 2) + Math.Pow(m.G - fog.G, 2) + Math.Pow(m.B - fog.B, 2));
        var gain = Dist(near) - Dist(far);
        return new CheckOutcome(kind, gain >= e.MinGain, expected, F(gain));
    }

    private static CheckOutcome EvaluateSelected(IGameProbe probe, SelectedBlockExpect s)
    {
        var actual = probe.SelectedBlock();
        return new CheckOutcome("selected_block", actual == s.Block, s.Block, actual);
    }

    private static CheckOutcome EvaluateLook(IGameProbe probe, LookBlockExpect l)
    {
        var actual = probe.LookBlock();
        var expected = l.Block ?? NothingText;
        var passed = l.Block is null ? actual is null : actual == l.Block;
        return new CheckOutcome("look_block", passed, expected, actual);
    }

    private static CheckOutcome EvaluateBlockCount(IGameProbe probe, BlockCountExpect b)
    {
        int n = 0;
        for (int x = b.From.X; x <= b.To.X; x++)
            for (int y = b.From.Y; y <= b.To.Y; y++)
                for (int z = b.From.Z; z <= b.To.Z; z++)
                    if (probe.BlockAt(new WorldPos(x, y, z)) == b.Block) n++;
        return new CheckOutcome("block_count", n == b.Count, $"{FormatPos(b.From)}〜{FormatPos(b.To)} の {b.Block} = {b.Count}", n.ToString());
    }

    private static CheckOutcome EvaluateBlockAt(IGameProbe probe, BlockAtExpect b)
    {
        var actual = probe.BlockAt(b.Pos);
        return new CheckOutcome("block_at", actual == b.Block, $"{FormatPos(b.Pos)}={b.Block}", actual);
    }

    private static CheckOutcome EvaluatePlayerIn(IGameProbe probe, PlayerInExpect e)
    {
        var expected = FormattableString.Invariant($"({e.From.X}, {e.From.Y}, {e.From.Z})〜({e.To.X}, {e.To.Y}, {e.To.Z})");
        if (probe.PlayerPosition() is not { } p) return new CheckOutcome("player_in", false, expected, null);
        bool inside = p.X >= e.From.X && p.X <= e.To.X && p.Y >= e.From.Y && p.Y <= e.To.Y && p.Z >= e.From.Z && p.Z <= e.To.Z;
        return new CheckOutcome("player_in", inside, expected, FormattableString.Invariant($"({p.X:0.###}, {p.Y:0.###}, {p.Z:0.###})"));
    }

    private static CheckOutcome EvaluateStateAt(IGameProbe probe, StateAtExpect st)
    {
        var actual = probe.StateAt(st.Pos);
        return new CheckOutcome("state_at", actual == st.State, $"{FormatPos(st.Pos)}={st.State}", actual);
    }

    private static string FormatPos(WorldPos p) => $"({p.X},{p.Y},{p.Z})";
}
