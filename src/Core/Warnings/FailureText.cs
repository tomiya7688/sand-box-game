using System;

namespace SandBox.Core;

/// <summary>
/// 読み込み・保存の失敗を、画面と log に出す 1 つの文にする（Godot 非依存）。原因（例外の種類と文）とファイルのパスを必ず含める（#228）。
/// 例: 「ワールド情報の保存に失敗した。理由: IOException: ...\nファイル: /…/world.json」
/// </summary>
public static class FailureText
{
    /// <summary>例外による失敗。理由は例外の型名と文。</summary>
    public static string Describe(string what, Exception e, string path) =>
        Describe(what, $"{e.GetType().Name}: {e.Message}", path);

    /// <summary>理由が文字列で分かっている失敗（保存の結果など）。</summary>
    public static string Describe(string what, string reason, string path) =>
        $"{what}。理由: {reason}\nファイル: {path}";
}
