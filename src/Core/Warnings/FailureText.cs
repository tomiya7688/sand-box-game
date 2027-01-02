using System;

namespace SandBox.Core;

/// <summary>
/// 読み込み・保存の失敗を、画面と log に出す 1 つの文にする（Godot 非依存）。原因（例外の種類と文）とファイルのパスを必ず含める（#228）。
/// 例: 「ワールド情報の保存に失敗した。理由: IOException: ...\nファイル: /…/world.json」
/// </summary>
public static class FailureText
{
    /// <summary>例外による失敗。理由は <see cref="Reason"/> の文。</summary>
    public static string Describe(string what, Exception e, string path) =>
        Describe(what, Reason(e), path);

    /// <summary>理由が文字列で分かっている失敗（保存の結果など）。</summary>
    public static string Describe(string what, string reason, string path) =>
        $"{what}。理由: {reason}\nファイル: {path}";

    /// <summary>
    /// 例外の理由の文。書き込みを拒否されたとき（UnauthorizedAccessException。読み取り専用の場所・権限が無い場所）は、
    /// 日本語の説明を先に付ける（#511）。どの場合も例外の型名と文を残す。
    /// </summary>
    public static string Reason(Exception e)
    {
        var detail = $"{e.GetType().Name}: {e.Message}";
        return e is UnauthorizedAccessException
            ? $"読み取り専用の場所か、書き込みが許可されていない（保存先を変えるか、権限を直す）。{detail}"
            : detail;
    }
}
