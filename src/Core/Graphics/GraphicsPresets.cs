namespace SandBox.Core;

/// <summary>グラフィック設定のプリセット表と検証。値は仕様書 第 4 章の表どおり。</summary>
public static class GraphicsPresets
{
    private const int ViewDistanceMin = 2;
    private const int ViewDistanceMax = 16;
    private const float RenderScaleMin = 0.5f;
    private const float RenderScaleMax = 1.0f;
    private const int PerFrameMin = 1;
    private const int PerFrameMax = 16;
    private static readonly int[] AllowedMsaa = { 0, 2, 4 };
    private static readonly int[] AllowedShadowAtlasSizes = { 1024, 2048, 4096 };

    private static readonly GraphicsPreset[] _all =
    {
        new(GraphicsPresetId.Low, 4, false, 2048, 64, 0, false, 0.75f, 2, 2, false),
        new(GraphicsPresetId.Medium, 8, false, 2048, 64, 2, false, 1.0f, 4, 4, false),
        // 影は一時的に無効（#21 の地平線の帯のため。後で入れ直す）
        // MSAA 4 は High の品質のため。草の横線（#21）はこの環境（ソフト描画）でのみ確認、実機は未確認。
        new(GraphicsPresetId.High, 12, false, 2048, 64, 4, true, 1.0f, 6, 6, false),
    };

    /// <summary>全プリセット。Low, Medium, High の順。</summary>
    public static IReadOnlyList<GraphicsPreset> All { get; } = _all;

    /// <summary>既定のプリセット（Medium）。</summary>
    public static GraphicsPresetId Default { get; } = GraphicsPresetId.Medium;

    /// <summary>ID に対応するプリセットを返す。</summary>
    public static GraphicsPreset Get(GraphicsPresetId id)
    {
        foreach (var p in _all)
        {
            if (p.Id == id)
                return p;
        }
        throw new ArgumentOutOfRangeException(nameof(id), id, "未知のグラフィックプリセットです。");
    }

    /// <summary>次のプリセット。Low→Medium→High→Low の順に巡回する。</summary>
    public static GraphicsPresetId Next(GraphicsPresetId id)
    {
        for (var i = 0; i < _all.Length; i++)
        {
            if (_all[i].Id == id)
                return _all[(i + 1) % _all.Length].Id;
        }
        throw new ArgumentOutOfRangeException(nameof(id), id, "未知のグラフィックプリセットです。");
    }

    /// <summary>
    /// 名前からプリセット ID を読む。大文字小文字は区別しない。
    /// null、空、空白、未知の名前は false を返す。
    /// </summary>
    public static bool TryParse(string? text, out GraphicsPresetId id)
    {
        id = default;
        if (string.IsNullOrWhiteSpace(text))
            return false;

        foreach (var candidate in Enum.GetValues<GraphicsPresetId>())
        {
            if (string.Equals(candidate.ToString(), text, StringComparison.OrdinalIgnoreCase))
            {
                id = candidate;
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// 値が検証範囲にあるかを調べ、範囲外の項目名を含む文の一覧を返す。
    /// 空なら正常。
    /// </summary>
    public static IReadOnlyList<string> Validate(GraphicsPreset p)
    {
        var errors = new List<string>();

        if (p.ViewDistanceChunks < ViewDistanceMin || p.ViewDistanceChunks > ViewDistanceMax)
            errors.Add($"ViewDistanceChunks は {ViewDistanceMin}〜{ViewDistanceMax} の範囲で指定してください（現在 {p.ViewDistanceChunks}）。");

        if (Array.IndexOf(AllowedShadowAtlasSizes, p.ShadowAtlasSize) < 0)
            errors.Add($"ShadowAtlasSize は 1024, 2048, 4096 のいずれかで指定してください（現在 {p.ShadowAtlasSize}）。");

        if (Array.IndexOf(AllowedMsaa, p.Msaa) < 0)
            errors.Add($"Msaa は 0, 2, 4 のいずれかで指定してください（現在 {p.Msaa}）。");

        if (!(p.RenderScale >= RenderScaleMin && p.RenderScale <= RenderScaleMax))
            errors.Add($"RenderScale は {RenderScaleMin}〜{RenderScaleMax} の範囲で指定してください（現在 {p.RenderScale}）。");

        if (!(p.ShadowMaxDistance > 0f && float.IsFinite(p.ShadowMaxDistance)))
            errors.Add($"ShadowMaxDistance は 0 より大きく有限の値で指定してください（現在 {p.ShadowMaxDistance}）。");

        if (p.MaxRebuildPerFrame < PerFrameMin || p.MaxRebuildPerFrame > PerFrameMax)
            errors.Add($"MaxRebuildPerFrame は {PerFrameMin}〜{PerFrameMax} の範囲で指定してください（現在 {p.MaxRebuildPerFrame}）。");

        if (p.MaxGeneratePerFrame < PerFrameMin || p.MaxGeneratePerFrame > PerFrameMax)
            errors.Add($"MaxGeneratePerFrame は {PerFrameMin}〜{PerFrameMax} の範囲で指定してください（現在 {p.MaxGeneratePerFrame}）。");

        return errors;
    }
}
