using SandBox.Core;
using Xunit;

namespace Core.Tests;

// 看板の文字の検査（設計: docs/superpowers/specs/2027-01-05-sign-text-design.md §3）。
// 上限は 60 文字（コードポイント数、改行も数える）、最大 4 行、制御文字は不可。
public class SignTextValidationTests
{
    [Fact]
    public void Validate_Accepts_ExactlySixtyCharacters()
    {
        var text = new string('あ', 60);
        Assert.True(SignText.Validate(text).Ok);
    }

    [Fact]
    public void Validate_Rejects_SixtyOneCharacters()
    {
        var text = new string('あ', 61);
        var result = SignText.Validate(text);
        Assert.False(result.Ok);
        Assert.False(string.IsNullOrEmpty(result.Error));
    }

    [Fact]
    public void Validate_Accepts_FourLines()
    {
        Assert.True(SignText.Validate("一行目\n二行目\n三行目\n四行目").Ok);
    }

    [Fact]
    public void Validate_Rejects_FiveLines()
    {
        var result = SignText.Validate("一\n二\n三\n四\n五");
        Assert.False(result.Ok);
        Assert.False(string.IsNullOrEmpty(result.Error));
    }

    [Fact]
    public void Validate_Rejects_ControlCharacter()
    {
        var result = SignText.Validate("abc\u0007def");
        Assert.False(result.Ok);
        Assert.False(string.IsNullOrEmpty(result.Error));
    }

    [Fact]
    public void Validate_Accepts_EmptyString()
    {
        Assert.True(SignText.Validate(string.Empty).Ok);
    }

    [Fact]
    public void Validate_CountsCodePoints_NotUtf16Units()
    {
        // 絵文字 1 個は UTF-16 で 2 単位、コードポイントでは 1 文字。60 個は通り、61 個は通らない。
        var sixty = string.Concat(Enumerable.Repeat("\U0001F600", 60));
        var sixtyOne = string.Concat(Enumerable.Repeat("\U0001F600", 61));
        Assert.True(SignText.Validate(sixty).Ok);
        Assert.False(SignText.Validate(sixtyOne).Ok);
    }

    [Fact]
    public void Validate_CountsNewlines_TowardSixtyLimit()
    {
        // 改行 3 つ + 文字 58 個 = 61 → 拒否。
        var text = "\n\n\n" + new string('a', 58);
        Assert.False(SignText.Validate(text).Ok);
    }

    [Fact]
    public void Validate_Rejects_UnpairedSurrogate()
    {
        Assert.False(SignText.Validate("a\uD800b").Ok);
    }
}
