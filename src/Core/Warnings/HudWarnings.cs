using System.Collections.Generic;

namespace SandBox.Core;

/// <summary>
/// 警告を画面（HUD）に出す文を決める。Godot 非依存。
/// 同じ文は一度だけ画面に出す（定期保存の失敗が 30 秒ごとに続いても、出すのは初回だけ。#228）。
/// 出す前の警告（MOD の読み込みなど、HUD が無い時期のもの）は溜めておき、HUD ができたときに TakeMessage でまとめて出す（#83）。
/// ログ（GD.PushWarning）は呼び出し側が毎回出す。ここは画面だけを決める。
/// </summary>
public sealed class HudWarnings
{
    /// <summary>一度に画面へ出す件数。残りは件数だけ示す（画面に収めるため）。</summary>
    public const int MaxShownLines = 3;

    private readonly HashSet<string> _seen = new();
    private readonly List<string> _pending = new();

    /// <summary>画面に出す警告として溜める。同じ文を以前に溜めた（出した）ことがあれば何もしない。</summary>
    public void Add(string text)
    {
        if (_seen.Add(text)) _pending.Add(text);
    }

    /// <summary>
    /// 溜めた警告を 1 つの文にして取り出す（取り出したものは溜めから消える）。無ければ null。
    /// 先頭 MaxShownLines 件を改行で並べ、残りは「ほか N 件の警告（ログを見る）」で示す。
    /// </summary>
    public string? TakeMessage()
    {
        if (_pending.Count == 0) return null;
        var shown = new List<string>(_pending.Count < MaxShownLines ? _pending.Count : MaxShownLines + 1);
        for (int i = 0; i < _pending.Count && i < MaxShownLines; i++) shown.Add(_pending[i]);
        if (_pending.Count > MaxShownLines) shown.Add($"ほか {_pending.Count - MaxShownLines} 件の警告（ログを見る）");
        _pending.Clear();
        return string.Join("\n", shown);
    }
}
