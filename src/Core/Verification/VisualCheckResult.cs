using System.Text.Encodings.Web;
using System.Text.Json;

namespace SandBox.Core;

/// <summary>1 回の SnapStep の結果。Image は保存した画像のファイル名（無ければ null）。</summary>
public sealed record SnapResult(int Index, string Name, string? Image, bool Passed, IReadOnlyList<CheckOutcome> Checks);

/// <summary>
/// 台本全体の結果。Passed は Error が無く、全スナップが合格のときだけ true。
/// </summary>
public sealed record VisualCheckResult(string Scenario, IReadOnlyList<SnapResult> Snaps, string? Error)
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public bool Passed => Error is null && Snaps.All(s => s.Passed);

    /// <summary>インデント付きの JSON。キーは snake_case。日本語は \u エスケープしない。</summary>
    public string ToJson() => JsonSerializer.Serialize(new Dto(Scenario, Passed, Error, Snaps), JsonOptions);

    // 出力の並びを仕様どおり（scenario, passed, error, snaps）にするための写し
    private sealed record Dto(string Scenario, bool Passed, string? Error, IReadOnlyList<SnapResult> Snaps);
}
