namespace SandBox.Core;

/// <summary>
/// 定義 JSON の誤りの場所（ルートからの JSON パス）を組み立てる。
/// 名前が「.」「[」「]」「"」を含む、空、制御文字を含むときは [\"...\"] で囲み、ドットや添字の区切りと見分けがつくようにする（#169）。
/// </summary>
internal static class JsonPath
{
    /// <summary>親のパスの下にあるプロパティのパスを返す。親が空ならプロパティ名そのもの（名前を囲むときは [\"...\"]）。</summary>
    public static string Prop(string path, string name)
    {
        if (IsPlainName(name)) return path.Length == 0 ? name : $"{path}.{name}";
        return $"{path}[{Quote(name)}]";
    }

    /// <summary>配列の要素のパスを返す（例: keyframes[1]）。</summary>
    public static string Index(string path, int i) => $"{path}[{i}]";

    /// <summary>場所つきの警告文を返す。パスが空ならメッセージだけを返す（ルートの誤り）。</summary>
    public static string Error(string path, string message) => path.Length == 0 ? message : $"{path}: {message}";

    /// <summary>ドットや括弧で区切らずに書ける名前か。空・「.」「[」「]」「"」「\」・制御文字を含むものは囲む。</summary>
    private static bool IsPlainName(string name)
    {
        if (name.Length == 0) return false;
        foreach (var c in name)
        {
            if (c < 0x20 || c == '.' || c == '[' || c == ']' || c == '"' || c == '\\') return false;
        }
        return true;
    }

    /// <summary>名前を二重引用符で囲む。\ と " と制御文字だけをエスケープし、日本語などはそのまま読めるようにする。</summary>
    private static string Quote(string name)
    {
        var sb = new System.Text.StringBuilder(name.Length + 2);
        sb.Append('"');
        foreach (var c in name)
        {
            switch (c)
            {
                case '"': sb.Append("\\\""); break;
                case '\\': sb.Append("\\\\"); break;
                default:
                    if (c < 0x20) sb.Append($"\\u{(int)c:x4}");
                    else sb.Append(c);
                    break;
            }
        }
        sb.Append('"');
        return sb.ToString();
    }
}
