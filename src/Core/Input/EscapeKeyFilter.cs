namespace SandBox.Core;

/// <summary>
/// Esc キーの入力を処理するかどうかの判定。Godot 非依存。
/// 押しっぱなしによる繰り返し入力（echo）は処理せず、押下の最初の一回だけ扱う。
/// </summary>
public static class EscapeKeyFilter
{
    /// <summary>押下かつ繰り返しでないときだけ true。</summary>
    public static bool ShouldHandle(bool pressed, bool echo) => pressed && !echo;
}
