using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #455: 色の欄は、整数値を表す JSON の数（指数表記・小数点つき）を受け入れる。
// 整数値でない数、0〜255 の外の数は拒否する。
public class ColorNumberFormatTests
{
    private static string Json(string color) =>
        "{\"id\":\"t:b\",\"color\":[" + color + "]}";

    [Theory]
    [InlineData("1e2,0,0", 100)]
    [InlineData("1E2,0,0", 100)]
    [InlineData("2.5e2,0,0", 250)]
    [InlineData("255.0,0,0", 255)]
    [InlineData("2.0,0,0", 2)]
    public void IntegerValuedExponentOrDecimal_Loads(string color, int expectedR)
    {
        var def = BlockJson.Parse(Json(color), out var error);
        Assert.NotNull(def);
        Assert.True(string.IsNullOrEmpty(error));
        Assert.Equal((byte)expectedR, def!.Color.R);
    }

    [Theory]
    [InlineData("256.0,0,0")]
    [InlineData("1e3,0,0")]
    [InlineData("-1.0,0,0")]
    [InlineData("1e-1,0,0")]
    [InlineData("0.5,0,0")]
    public void NonIntegerOrOutOfRange_IsRejected(string color)
    {
        var def = BlockJson.Parse(Json(color), out var error);
        Assert.Null(def);
        Assert.False(string.IsNullOrEmpty(error));
    }
}
