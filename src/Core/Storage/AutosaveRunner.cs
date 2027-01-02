using System.Collections.Generic;
using System.Linq;

namespace SandBox.Core;

/// <summary>
/// 定期保存1回分の結果。
/// Failed は今回失敗したチャンク、GaveUp は今回の失敗で再試行を止めたチャンク（連続失敗が上限に達した）。
/// Message は画面（HUD）に出す文。失敗が無ければ null。
/// Warnings はログに出す警告（失敗したチャンクごとに1件、例外の型と内容を含む。保存できたが捨てた状態の警告も入る。#142）。
/// Pending は今回の保存で試さず、ダーティなまま残したチャンクの数（上限や保存停止による。#198）。0 でなければ、ディスク上のチャンクは world.json と揃っていない。
/// </summary>
public sealed record AutosaveResult(IReadOnlyList<ChunkPos> Failed, IReadOnlyList<ChunkPos> GaveUp, string? Message,
    IReadOnlyList<string> Warnings, int Pending = 0)
{
    /// <summary>
    /// 保存で起きた内部エラー（プログラムの不具合の可能性。失敗したチャンクごとに1件）。Warnings には入れず、
    /// 呼び出し側はエラーとして出す（#379）。該当チャンクは Failed にも入り、保存は次のチャンクへ続く。
    /// </summary>
    public IReadOnlyList<string> InternalErrors { get; init; } = Array.Empty<string>();
}

/// <summary>
/// 定期保存の1回分を行い、失敗を画面に出す文を組み立てる。Godot に依存しない。
/// ダーティなチャンクを1つずつ保存し、失敗したチャンクは SaveDirty を残したまま次へ進む。
/// チャンクごとに連続失敗を数え、上限（既定 5 回）に達したら、それ以後の定期保存では試さない。
/// 保存に成功すると、そのチャンクの回数はリセットされる。
/// </summary>
/// <summary>終了時などの world.json の保存の結果。Skipped は失敗ではなく、チャンクの保存が残っていて書かなかったこと（#365）。</summary>
public enum WorldInfoSaveOutcome
{
    Written,
    Skipped,
    Failed,
}

public sealed class AutosaveRunner
{
    /// <summary>連続失敗の上限（この回数に達したチャンクは再試行を止める）。</summary>
    public const int DefaultMaxConsecutiveFailures = 5;

    private readonly int _maxConsecutiveFailures;
    // チャンクごとの連続失敗回数（保存に成功したら消す）
    private readonly Dictionary<ChunkPos, int> _streak = new();
    // 再試行を止めたチャンク。ダーティなまま残るが、定期保存では試さない
    private readonly HashSet<ChunkPos> _gaveUp = new();
    // 前回の保存が最後に扱ったチャンク（次回はその次から巡回する。#327）
    private ChunkPos? _cursor;

    public AutosaveRunner(int maxConsecutiveFailures = DefaultMaxConsecutiveFailures)
    {
        if (maxConsecutiveFailures < 1) throw new ArgumentOutOfRangeException(nameof(maxConsecutiveFailures));
        _maxConsecutiveFailures = maxConsecutiveFailures;
    }

    /// <summary>再試行を止めているチャンクの数。0 になるまで画面の表示を消さない。</summary>
    public int GaveUpCount => _gaveUp.Count;

    /// <summary>
    /// 1回の保存を行う。maxChunks で1回の保存数を制限できる（残りは次回へ持ち越す）。
    /// retryGaveUp が true のとき（終了時の全件保存）は、再試行を止めたチャンクも試し、上限を無視する。
    /// </summary>
    public AutosaveResult Run(World world, WorldSaveService save, BlockRegistry registry, int maxChunks, bool retryGaveUp = false)
    {
        var dirty = world.LoadedChunks.Where(c => c.SaveDirty).ToList();

        // 保存を止めている間は試さない（連続失敗に数えない）。理由だけを返す（#396）
        if (save.SaveRefusedReason is { } reason)
        {
            var text = dirty.Count == 0 ? null : retryGaveUp ? reason + "もう一度閉じると、保存せずに終了する。" : reason;
            return new AutosaveResult(Array.Empty<ChunkPos>(), Array.Empty<ChunkPos>(), text, Array.Empty<string>(), dirty.Count);
        }

        // 解放や保存で既にダーティでなくなったチャンクの記録は忘れる
        var dirtyPos = new HashSet<ChunkPos>(dirty.Select(c => c.Pos));
        foreach (var pos in _streak.Keys.Where(p => !dirtyPos.Contains(p)).ToList()) _streak.Remove(pos);
        _gaveUp.RemoveWhere(p => !dirtyPos.Contains(p));

        // 並びは座標順に固定し、前回の保存が最後に扱ったチャンクの次から巡回する（先頭だけだと後ろが飢える。#327）
        var eligible = dirty.Where(c => retryGaveUp || !_gaveUp.Contains(c.Pos))
            .OrderBy(c => c.Pos.CZ).ThenBy(c => c.Pos.CX).ToList();
        int start = 0;
        if (_cursor is ChunkPos last)
        {
            int next = eligible.FindIndex(c => c.Pos.CZ > last.CZ || (c.Pos.CZ == last.CZ && c.Pos.CX > last.CX));
            start = next < 0 ? 0 : next;
        }
        var targets = new List<Chunk>();
        for (int i = 0; i < eligible.Count && targets.Count < maxChunks; i++)
            targets.Add(eligible[(start + i) % eligible.Count]);
        if (targets.Count > 0) _cursor = targets[^1].Pos;

        var failed = new List<ChunkPos>();
        var gaveUpNow = new List<ChunkPos>();
        var warnings = new List<string>();
        var internalErrors = new List<string>();
        foreach (var c in targets)
        {
            try
            {
                warnings.AddRange(save.SaveChunk(c, registry));
                _streak.Remove(c.Pos);
                _gaveUp.Remove(c.Pos);
            }
            catch (Exception e)
            {
                // 保存の失敗はどの型でも1回の失敗として数える（定期保存の巡回を止めない。#172）
                failed.Add(c.Pos);
                var next = retryGaveUp ? "終了後は再試行されないため、この変更は失われる可能性がある。" : "次回再試行する。";
                // ディスクや権限、形式の都合は警告。それ以外はプログラムの不具合の可能性があるので別の区分にする（#379）
                if (ChunkManager.IsSaveIoException(e))
                    warnings.Add($"チャンク {c.Pos} の保存に失敗した。{next}理由: {e.GetType().Name}: {e.Message}");
                else
                    internalErrors.Add($"チャンク {c.Pos} の保存で内部エラーが起きた。{next}{e}");
                int n = _streak.GetValueOrDefault(c.Pos) + 1;
                _streak[c.Pos] = n;
                // 上限に達した初回だけ「今回諦めた」に入れる（既に諦めていれば通知を重ねない）
                if (n >= _maxConsecutiveFailures && _gaveUp.Add(c.Pos)) gaveUpNow.Add(c.Pos);
            }
        }

        // 諦めた chunk の文に、今回だけ失敗した chunk の文を続ける（諦めの文で失敗を隠さない）
        var otherFailed = failed.Where(p => !gaveUpNow.Contains(p)).ToList();
        // 終了時は、今回上限に達したチャンクも「終了時の失敗」に含める（諦めの文には閉じ方と失われる旨が無い。#331）
        string? message = retryGaveUp
            ? ExitFailureMessage(failed)
            : (GiveUpMessage(gaveUpNow, _maxConsecutiveFailures) ?? "") + (FailureMessage(otherFailed) ?? "");
        if (message?.Length == 0) message = null;
        if (internalErrors.Count > 0) message = (message ?? "") + InternalErrorText;
        // 今回試さなかったダーティなチャンク（上限で次回へ持ち越した分）。world.json の判断に使う（#198）
        // 諦めたチャンクは今回の定期保存で試さないと決めたものなので、持ち越しに数えない（#495）
        return new AutosaveResult(failed, gaveUpNow, message, warnings, eligible.Count - targets.Count)
        {
            InternalErrors = internalErrors,
        };
    }

    /// <summary>内部エラー（プログラムの不具合の可能性）が起きたときに画面の文へ足す文（#379）。</summary>
    public const string InternalErrorText = "内部エラー（プログラムの不具合の可能性）が起きた。ログを確認してほしい。";

    /// <summary>諦めたチャンクの件数を画面に残す文。件数が 0 のときは呼ばない。</summary>
    public static string GaveUpStatusText(int count) =>
        $"保存を諦めたチャンク {count} 件。ディスクの空きを確認してほしい。";

    /// <summary>終了時に world.json の保存が失敗したときの文。終了後は再試行されないので、その旨を書く。</summary>
    public const string WorldInfoExitFailureText = "ワールド情報（world.json）の保存に失敗した。もう一度閉じると終了する。";

    /// <summary>終了時にチャンクの失敗で world.json を書かなかったときの文（失敗ではない。Issue #365）。</summary>
    public const string WorldInfoSkippedExitText = "ワールド情報（world.json）は、チャンクの保存が終わっていないため書かなかった。前の内容が残っている。";

    /// <summary>
    /// 保存全体の結果の文。終了時（retryGaveUp）に world.json の保存が失敗していたら、その文を足す。
    /// 失敗ではなくチャンクの失敗で書かなかった場合（worldInfoSkipped）は、別の文を足す（#365）。
    /// それ以外は saveMessage をそのまま返す。
    /// </summary>
    public static string? ResultMessage(string? saveMessage, bool retryGaveUp, bool worldInfoFailed, bool worldInfoSkipped = false)
    {
        if (!retryGaveUp) return saveMessage;
        if (worldInfoFailed) return (saveMessage ?? "") + WorldInfoExitFailureText;
        if (worldInfoSkipped) return (saveMessage ?? "") + WorldInfoSkippedExitText;
        return saveMessage;
    }

    // 今回、再試行を止めたチャンクがあるときの通知。位置と上限の回数を書く
    private static string? GiveUpMessage(IReadOnlyList<ChunkPos> gaveUp, int limit)
    {
        if (gaveUp.Count == 0) return null;
        var head = gaveUp.Count == 1
            ? $"チャンク {gaveUp[0]}"
            : $"チャンク {gaveUp[0]} など {gaveUp.Count} 件";
        return $"{head} の保存を {limit} 回続けて失敗したので、保存を諦めた。ディスクの空きを確認してほしい。";
    }

    // 終了時の保存の失敗。終了後は再試行されないので、その旨を書く。失敗が無ければ null
    private static string? ExitFailureMessage(IReadOnlyList<ChunkPos> failed)
    {
        if (failed.Count == 0) return null;
        // 未保存の変更が残ることを明記する（終了すると失われる。#495）
        if (failed.Count == 1) return $"終了時の保存に失敗した（チャンク {failed[0]}）。未保存の変更が残り、終了すると失われる。もう一度閉じると終了する。";
        return $"終了時の保存に失敗した（チャンク {failed[0]} など {failed.Count} 件）。未保存の変更が残り、終了すると失われる。もう一度閉じると終了する。";
    }

    // 失敗が1件なら位置を、複数なら先頭と件数を書く。失敗が無ければ null
    private static string? FailureMessage(IReadOnlyList<ChunkPos> failed)
    {
        if (failed.Count == 0) return null;
        if (failed.Count == 1) return $"チャンク {failed[0]} の保存に失敗した。次回再試行する。";
        return $"チャンク {failed[0]} など {failed.Count} 件の保存に失敗した。次回再試行する。";
    }
}
