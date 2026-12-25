namespace SandBox.Core;

/// <summary>画面に出すブロック名の選び方。Godot 非依存。</summary>
public static class BlockDisplayName
{
    /// <summary>
    /// mod JSON の表示名（name）を返す。無い・空白だけのときは ID（"base:stone" など）を返す。
    /// 前後の空白は取り除く。
    /// </summary>
    public static string Choose(string? displayName, string id)
    {
        var trimmed = displayName?.Trim();
        return string.IsNullOrEmpty(trimmed) ? id : trimmed;
    }
}
