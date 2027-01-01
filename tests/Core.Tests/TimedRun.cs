using System.Threading;
using Xunit;

namespace Core.Tests;

/// <summary>
/// f を別スレッドで走らせ、時間内に戻らなければ失敗にする（無限ループの検出用）。
/// 制限: .NET は走っている処理を止められない。時間切れのときは、そのスレッドが残って CPU を使い続けうる
/// （IsBackground のため、テストプロセスの終了は妨げない）。止める仕組みは src に入れていない（src は不具合修正のみ）。
/// </summary>
internal static class TimedRun
{
    public static T Run<T>(Func<T> f, int milliseconds, string hint)
    {
        T? result = default;
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try { result = f(); }
            catch (Exception e) { error = e; }
        }) { IsBackground = true };
        thread.Start();
        if (!thread.Join(milliseconds))
            Assert.Fail($"{milliseconds} ms 以内に戻らなかった（{hint}）");
        if (error is not null) throw error;
        return result!;
    }
}
