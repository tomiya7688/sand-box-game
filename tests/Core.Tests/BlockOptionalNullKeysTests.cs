using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>任意キーに null を書いたとき、キーを省略した場合と同じブロック定義になること（#36）。</summary>
public class BlockOptionalNullKeysTests
{
    private const string Base = "{\"id\":\"t:b\",\"color\":[1,2,3]";

    [Theory]
    [InlineData("shape")]
    [InlineData("textures")]
    [InlineData("opaque")]
    [InlineData("liquid")]
    [InlineData("movable")]
    public void NullOptionalKey_IsSameAsOmitted(string key)
    {
        var omitted = BlockJson.Parse(Base + "}", out var omittedError);
        var withNull = BlockJson.Parse(Base + ",\"" + key + "\":null}", out var nullError);

        Assert.Equal("", omittedError);
        Assert.Equal("", nullError);
        Assert.NotNull(omitted);
        Assert.NotNull(withNull);
        Assert.Equal(omitted, withNull);
    }
}
