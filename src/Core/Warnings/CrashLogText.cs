using System;
using System.Text;

namespace SandBox.Core;

/// <summary>
/// 捕まらずに Godot の呼び出し口（_Ready・_Process など）から出た例外を、log に残す 1 つの文にする（Godot 非依存。Issue #322）。
/// 時刻・発生場所・例外の型と文・内側の例外・スタックを含む。画面には出さない（落ちる直前の記録のため）。
/// 例: 「[2027-01-02T03:04:05Z] 未捕捉の例外: _Process\nInvalidOperationException: …\nスタック:\n   at …」
/// </summary>
public static class CrashLogText
{
    /// <param name="where">発生場所（例: "_Process"）。</param>
    /// <param name="e">捕まえた例外。</param>
    /// <param name="at">記録する時刻（UTC 推奨）。</param>
    public static string Describe(string where, Exception e, DateTime at)
    {
        var sb = new StringBuilder();
        sb.Append('[').Append(at.ToString("yyyy-MM-ddTHH:mm:ssZ", System.Globalization.CultureInfo.InvariantCulture)).Append("] ");
        sb.Append("未捕捉の例外: ").Append(where).Append('\n');
        sb.Append(e.GetType().Name).Append(": ").Append(e.Message).Append('\n');
        if (e.InnerException is { } inner)
            sb.Append("内側の例外: ").Append(inner.GetType().Name).Append(": ").Append(inner.Message).Append('\n');
        if (!string.IsNullOrEmpty(e.StackTrace))
            sb.Append("スタック:\n").Append(e.StackTrace).Append('\n');
        return sb.ToString();
    }
}
