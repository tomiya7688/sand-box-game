namespace SandBox.Core;

/// <summary>定義 JSON の誤りの場所（ルートからの JSON パス）を組み立てる。</summary>
internal static class JsonPath
{
    /// <summary>親のパスの下にあるプロパティのパスを返す。親が空ならプロパティ名そのもの。</summary>
    public static string Prop(string path, string name) => path.Length == 0 ? name : $"{path}.{name}";

    /// <summary>配列の要素のパスを返す（例: keyframes[1]）。</summary>
    public static string Index(string path, int i) => $"{path}[{i}]";

    /// <summary>場所つきの警告文を返す。パスが空ならメッセージだけを返す（ルートの誤り）。</summary>
    public static string Error(string path, string message) => path.Length == 0 ? message : $"{path}: {message}";
}
