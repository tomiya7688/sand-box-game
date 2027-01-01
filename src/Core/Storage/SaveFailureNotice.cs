namespace SandBox.Core;

/// <summary>
/// 定期保存の失敗を画面に出すかの決まり（#228）。同じ失敗の文が続くときは初回だけ出し、成功（null）で記憶を消す。
/// 次の失敗はもう一度出す。ログ（GD.PushWarning）は Main が毎回出すので、ここは画面だけを決める。Godot 非依存。
/// </summary>
public sealed class SaveFailureNotice
{
    private string? _lastShown;

    /// <summary>今回の保存結果の文を画面に出すなら true。message が null（失敗なし）なら false で記憶を消す。</summary>
    public bool ShouldShow(string? message)
    {
        if (message is null)
        {
            _lastShown = null;
            return false;
        }
        if (message == _lastShown) return false;
        _lastShown = message;
        return true;
    }
}
