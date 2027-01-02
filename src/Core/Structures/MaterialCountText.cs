namespace SandBox.Core;

/// <summary>材料数の結果を、HUD の 1 行の文字列にする。Godot 非依存。</summary>
public static class MaterialCountText
{
    private const string BasePrefix = "base:";

    /// <summary>
    /// 成功時: 「材料 幅5×高4×奥6・合計 74 個: stone 40, planks 22, ...」。上位 maxEntries 種だけ出し、残りは「他 N 種 M 個」。
    /// 空のとき: 「材料 幅5×高4×奥6・合計 0 個」。未読み込み: 「材料: 未読み込みあり（{Message}）」。失敗時: 「材料: {Message}」（いずれも数は出さない）。
    /// base: の名前空間だけ省き、他の名前空間は ID のまま出す。
    /// </summary>
    public static string Format(MaterialCountResult result, int maxEntries = 4)
    {
        ArgumentNullException.ThrowIfNull(result);

        // 未読み込みの範囲は数が欠けているので、数を出さず「未読み込みあり」と理由だけ出す（#51 (b)）
        if (result.Reason == MaterialReason.ChunkNotLoaded)
            return $"材料: 未読み込みあり（{result.Message}）";
        if (result.Reason != MaterialReason.Ok)
            return $"材料: {result.Message}";

        var size = result.Size;
        var head = $"材料 幅{size.X}×高{size.Y}×奥{size.Z}・合計 {result.Total} 個";
        if (result.Entries.Count == 0) return head;

        var shown = result.Entries.Take(Math.Max(0, maxEntries))
            .Select(e => $"{ShortName(e.Block)} {e.Count}");
        var parts = shown.ToList();

        var rest = result.Entries.Skip(Math.Max(0, maxEntries)).ToList();
        if (rest.Count > 0)
            parts.Add($"他 {rest.Count} 種 {rest.Sum(e => e.Count)} 個");

        return $"{head}: {string.Join(", ", parts)}";
    }

    private static string ShortName(string block) =>
        block.StartsWith(BasePrefix, StringComparison.Ordinal) ? block[BasePrefix.Length..] : block;
}
