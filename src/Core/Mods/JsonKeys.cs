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

    /// <summary>
    /// 同じキーが 2 つ以上ある最初のキーを dup に入れて true を返す。
    /// System.Text.Json は重複を後勝ちで読んで片方を黙って捨てるため、読み込みの前にここで拒否する。
    /// </summary>
    public static bool TryFindDuplicate(JsonElement obj, out string dup)
    {
        var seen = new HashSet<string>();
        foreach (var p in obj.EnumerateObject())
        {
            if (!seen.Add(p.Name)) { dup = p.Name; return true; }
        }
        dup = "";
        return false;
    }
}
