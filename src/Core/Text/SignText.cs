namespace SandBox.Core;

/// <summary>看板の文字の検査結果。Ok のとき Error は null。</summary>
public readonly record struct SignTextResult(bool Ok, string? Error)
{
    public static SignTextResult Success { get; } = new(true, null);

    public static SignTextResult Fail(string error) => new(false, error);
}

/// <summary>
/// 看板の文字の検査（設計: docs/superpowers/specs/2027-01-05-sign-text-design.md §3）。
/// 上限は 60 文字（Unicode のコードポイント数、改行も数える）、最大 4 行。
/// 改行 '\n' は使える。その他の制御文字と、対になっていないサロゲートは使えない。
/// </summary>
public static class SignText
{
    public const int MaxCodePoints = 60;
    public const int MaxLines = 4;

    public static SignTextResult Validate(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        int codePoints = 0;
        int lines = 1;
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];

            if (char.IsHighSurrogate(c))
            {
                if (i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
                {
                    codePoints++;
                    i++;
                    continue;
                }
                return SignTextResult.Fail("対になっていないサロゲート文字は使えません。");
            }

            if (char.IsLowSurrogate(c))
                return SignTextResult.Fail("対になっていないサロゲート文字は使えません。");

            if (c == '\n')
            {
                lines++;
                if (lines > MaxLines)
                    return SignTextResult.Fail($"看板の文字は最大{MaxLines}行までです。");
                codePoints++;
                continue;
            }

            if (char.IsControl(c))
                return SignTextResult.Fail("制御文字は使えません。");

            codePoints++;
        }

        if (codePoints > MaxCodePoints)
            return SignTextResult.Fail($"看板の文字は最大{MaxCodePoints}文字までです。");

        return SignTextResult.Success;
    }
}
