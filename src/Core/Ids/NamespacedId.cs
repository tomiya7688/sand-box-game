using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;

namespace SandBox.Core;

/// <summary>
/// 「名前空間:名前」形式の ID。小文字英字・数字・_ のみ。
/// </summary>
public readonly record struct NamespacedId
{
    // 形式の検証用パターン
    private static readonly Regex Pattern = new(@"^[a-z0-9_]+:[a-z0-9_]+\z", RegexOptions.Compiled);

    public string Namespace { get; }
    public string Name { get; }

    private NamespacedId(string ns, string name)
    {
        Namespace = ns;
        Name = name;
    }

    /// <summary>不正な形式なら FormatException を投げる。</summary>
    public static NamespacedId Parse(string text)
    {
        if (!TryParse(text, out var id))
            throw new FormatException($"Invalid namespaced id: '{text}'");
        return id;
    }

    public static bool TryParse([NotNullWhen(true)] string? text, out NamespacedId id)
    {
        id = default;
        if (text is null || !Pattern.IsMatch(text)) return false;
        int colon = text.IndexOf(':');
        id = new NamespacedId(text.Substring(0, colon), text.Substring(colon + 1));
        return true;
    }

    /// <summary>
    /// "名前空間:名前" を返す。default(NamespacedId)（検証を通っていない値）は ":" にせず例外にする（#150）。
    /// </summary>
    public override string ToString()
    {
        if (Namespace is null || Name is null)
            throw new InvalidOperationException("未初期化の NamespacedId は文字列にできません。");
        return $"{Namespace}:{Name}";
    }
}
