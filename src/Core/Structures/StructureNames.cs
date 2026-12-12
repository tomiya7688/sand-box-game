using System.Globalization;
using System.Text.RegularExpressions;

namespace SandBox.Core;

/// <summary>構造物の名前の規則と、名前の組み立て。</summary>
public static class StructureNames
{
    // \z を使う。$ は末尾の改行にも一致してしまうため。
    private static readonly Regex NamePattern = new(@"^[a-z0-9_-]{1,32}\z", RegexOptions.CultureInvariant);

    /// <summary>名前が規則（小文字英数字、_、-、1〜32 文字）に合うか。</summary>
    public static bool IsValidName(string? name) => name is not null && NamePattern.IsMatch(name);

    /// <summary>ユーザーが付けた名前の ID。</summary>
    public static string UserId(string name) => "user:" + name;

    /// <summary>名前を付けないときの自動名。</summary>
    public static string AutoName(DateTime now) =>
        "structure-" + now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
}
