namespace SandBox.Core;

/// <summary>
/// --visual-check の撮影で使うグラフィック設定を、環境変数 SANDBOX_GRAPHICS から読む。
/// 既定は Medium（CI の合否に使う値）。出荷設定の High を撮るときだけ環境変数で切り替える。
/// </summary>
public static class VisualCheckGraphics
{
    /// <summary>環境変数の名前。</summary>
    public const string EnvName = "SANDBOX_GRAPHICS";

    /// <summary>
    /// 環境変数の値からプリセット ID を決める。
    /// null と空白は Medium（警告なし）。読めない値は Medium にして warning に理由を入れる。
    /// </summary>
    public static GraphicsPresetId Resolve(string? envValue, out string? warning)
    {
        warning = null;
        if (string.IsNullOrWhiteSpace(envValue))
            return GraphicsPresets.Default;

        if (GraphicsPresets.TryParse(envValue, out var id))
            return id;

        warning = $"{EnvName} の値 '{envValue}' は使えないため Medium で撮影する";
        return GraphicsPresets.Default;
    }
}
