using SandBox.Core.Art;

namespace Core.Tests;

// ArtColorHex（色の 16 進表現、保存形式の一部）を守る。
public class ArtColorHexTests
{
    [Theory]
    [InlineData(0, 0, 0, 0, null)]
    [InlineData(255, 0, 0, 255, "#FF0000")]
    [InlineData(0, 20, 30, 255, "#00141E")]
    [InlineData(10, 20, 30, 128, "#0A141E80")]
    [InlineData(1, 2, 3, 128, "#01020380")]
    [InlineData(0, 0, 255, 128, "#0000FF80")]
    [InlineData(0, 0, 0, 255, "#000000")]
    public void Encode_MatchesReference(byte r, byte g, byte b, byte a, string? expected)
    {
        // 移植元 project_json.rs の encoded_color と同じ値。
        string? actual = ArtColorHex.Encode(new ArtColor(r, g, b, a));

        Assert.Equal(expected, actual);
    }

    [Fact]
    public void Encode_AlphaZeroWithNonZeroRgb_IsNull()
    {
        // A=0 は RGB が何でも透明。null で書かれ、RGB は残らない。
        string? actual = ArtColorHex.Encode(new ArtColor(255, 0, 0, 0));

        Assert.Null(actual);
    }

    [Theory]
    [InlineData("#112233", 17, 34, 51, 255)]
    [InlineData("#FF000080", 255, 0, 0, 128)]
    [InlineData("#0000FF80", 0, 0, 255, 128)]
    [InlineData("#00FF00", 0, 255, 0, 255)]
    [InlineData("#ff0000", 255, 0, 0, 255)]
    [InlineData("#0A141EFF", 10, 20, 30, 255)]
    [InlineData("#11223300", 0, 0, 0, 0)]
    [InlineData(null, 0, 0, 0, 0)]
    public void TryDecode_Valid(string? text, byte r, byte g, byte b, byte a)
    {
        // 移植元 project_json_import.rs と同じ値。#RRGGBB00 は透明に正規化される。
        bool ok = ArtColorHex.TryDecode(text, out ArtColor color);

        Assert.True(ok);
        Assert.Equal(new ArtColor(r, g, b, a), color);
    }

    [Theory]
    [InlineData("#12345Z")]
    [InlineData("#FFF")]
    [InlineData("#FFFFF")]
    [InlineData("#FFFFFFF")]
    [InlineData("FF0000")]
    [InlineData("#FF00000")]
    [InlineData("")]
    [InlineData("#")]
    [InlineData("#FF0000 ")]
    [InlineData("#１２３４５６")]
    public void TryDecode_Invalid(string text)
    {
        bool ok = ArtColorHex.TryDecode(text, out ArtColor color);

        Assert.False(ok);
        Assert.Equal(ArtColor.Transparent, color);
    }

    [Fact]
    public void EncodeDecode_RoundTrips()
    {
        byte[] channels = { 0, 1, 127, 128, 255 };
        byte[] alphas = { 1, 128, 254, 255 };

        foreach (byte r in channels)
        {
            foreach (byte g in channels)
            {
                foreach (byte b in channels)
                {
                    foreach (byte a in alphas)
                    {
                        var color = new ArtColor(r, g, b, a);
                        string? text = ArtColorHex.Encode(color);

                        bool ok = ArtColorHex.TryDecode(text, out ArtColor decoded);

                        Assert.True(ok);
                        Assert.Equal(color, decoded);
                    }
                }
            }
        }
    }
}
