using System.Text.Json;

namespace SandBox.Core;

/// <summary>定義 JSON の未知のキーを検出する（誤字を黙って無視しないため）。</summary>
internal static class JsonKeys
{
    /// <summary>許可されていないキーがあれば、その名前を unknown に入れて true を返す。</summary>
    public static bool TryFindUnknown(JsonElement obj, string[] allowed, out string unknown)
    {
        foreach (var p in obj.EnumerateObject())
        {
            if (Array.IndexOf(allowed, p.Name) < 0) { unknown = p.Name; return true; }
        }
        unknown = "";
        return false;
    }
}
