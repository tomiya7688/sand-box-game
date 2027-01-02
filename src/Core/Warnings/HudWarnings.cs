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
    /// <summary>起動の読み込みが終わった（操作できる）時点から、起動の警告を出す秒数（#228）。</summary>
    public const double StartupShowSeconds = 15.0;
    /// <summary>起動の後に出す警告の秒数。</summary>
    public const double RuntimeShowSeconds = 8.0;

    /// <summary>画面に出す文と、出す秒数。秒数が無限大のときは消えない（読み込みの間）。</summary>
    public readonly record struct ScreenMessage(string Text, double Seconds);

    /// <summary>起動の読み込みの間は true。FinishLoading で false になる。</summary>
    public bool Loading { get; private set; } = true;
    // 読み込みの間に画面へ出した文。消さずに残し、新しい文は後ろに足して並べる（#228）
    private readonly List<string> _loadingLines = new();

    private readonly HashSet<string> _seen = new();
    private readonly List<string> _pending = new();
    // 定期保存のような「ラウンド」の中で出た文。次のラウンドで出なければ（成功した）記憶を消す（#228）
    private HashSet<string>? _round;
    private HashSet<string> _lastRound = new();

    /// <summary>画面に出す警告として溜める。同じ文を以前に溜めた（出した）ことがあれば何もしない。</summary>
    public void Add(string text)
    {
        _round?.Add(text);
        if (_seen.Add(text) && !_pending.Contains(text)) _pending.Add(text);
    }

    /// <summary>
    /// 保存などの一回の処理（ラウンド）を始める。ラウンドの中で Add した文を覚え、EndRound で比べる。
    /// </summary>
    public void BeginRound() => _round = new HashSet<string>();

    /// <summary>
    /// ラウンドを終える。前のラウンドで出た文が今回は出なかったなら（成功したなら）記憶を消し、
    /// 次に同じ失敗が起きたときにもう一度画面に出す（#228）。
    /// </summary>
    public void EndRound()
    {
        if (_round is null) return;
        foreach (var text in _lastRound)
            if (!_round.Contains(text)) _seen.Remove(text);
        _lastRound = _round;
        _round = null;
    }

    /// <summary>
    /// 溜めた警告を 1 つの文にして取り出す（取り出したものは溜めから消える）。無ければ null。
    /// 先頭 MaxShownLines 件を改行で並べ、残りは「ほか N 件の警告（ログを見る）」で示す。
    /// </summary>
    public string? TakeMessage()
    {
        var lines = TakePendingLines();
        return lines.Count == 0 ? null : Format(lines);
    }

    /// <summary>
    /// 画面に出す文と秒数を決める。新しく溜まった文が無ければ null。
    /// 読み込みの間は、前に出した文も残したまま秒数は無限大（消えない）。読み込みの後は RuntimeShowSeconds。
    /// </summary>
    public ScreenMessage? TakeScreen()
    {
        var fresh = TakePendingLines();
        if (fresh.Count == 0) return null;
        if (!Loading) return new ScreenMessage(Format(fresh), RuntimeShowSeconds);
        AddLoadingLines(fresh);
        return new ScreenMessage(Format(_loadingLines), double.PositiveInfinity);
    }

    /// <summary>
    /// 起動の読み込みが終わった（操作できる）ことを伝える。読み込みの間に出した文を、ここから StartupShowSeconds 秒出す文として返す。
    /// 2 回目以降と、出す文が無いときは null。
    /// </summary>
    public ScreenMessage? FinishLoading()
    {
        if (!Loading) return null;
        AddLoadingLines(TakePendingLines());
        Loading = false;
        if (_loadingLines.Count == 0) return null;
        var text = Format(_loadingLines);
        _loadingLines.Clear();
        return new ScreenMessage(text, StartupShowSeconds);
    }

    private void AddLoadingLines(List<string> lines)
    {
        foreach (var text in lines)
            if (!_loadingLines.Contains(text)) _loadingLines.Add(text);
    }

    private List<string> TakePendingLines()
    {
        var lines = new List<string>(_pending);
        _pending.Clear();
        return lines;
    }

    private static string Format(IReadOnlyList<string> lines)
    {
        var shown = new List<string>(lines.Count < MaxShownLines ? lines.Count : MaxShownLines + 1);
        for (int i = 0; i < lines.Count && i < MaxShownLines; i++) shown.Add(lines[i]);
        if (lines.Count > MaxShownLines) shown.Add($"ほか {lines.Count - MaxShownLines} 件の警告（ログを見る）");
        return string.Join("\n", shown);
    }
}
