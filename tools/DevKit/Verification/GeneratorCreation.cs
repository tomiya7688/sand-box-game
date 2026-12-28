namespace SandBox.Core;

/// <summary>
/// 生成器の作成結果。作れたときは Error が null。作れなかったときは代替の生成器を入れ、
/// 理由を Error に入れる。呼び出し側は Error を result.json に残し、合格にしない（#500）。
/// </summary>
public sealed record GeneratorCreation<T>(T Generator, string? Error) where T : class
{
    /// <summary>create を試し、InvalidOperationException なら fallback を使って理由を残す。</summary>
    public static GeneratorCreation<T> Try(Func<T> create, Func<T> fallback)
    {
        try
        {
            return new GeneratorCreation<T>(create(), null);
        }
        catch (InvalidOperationException e)
        {
            return new GeneratorCreation<T>(fallback(), "地形の生成に失敗: " + e.Message);
        }
    }
}
