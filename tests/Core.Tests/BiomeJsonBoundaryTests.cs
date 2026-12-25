using SandBox.Core;
using Xunit;

namespace Core.Tests;

// BiomeJson の未カバー分岐（ルートが配列、未知のキー、top が null、humidity の範囲外、base_height が負）。
// テストのみ。src/ は変更しない。意図と違う挙動は FAIL のまま残す。
public class BiomeJsonBoundaryTests
{
    private const string Valid = "\"temperature\":0,\"humidity\":0,\"base_height\":64,\"top\":\"t:a\",\"filler\":\"t:b\"";

    private static string Biome(string extra) => "{" + Valid + "," + extra + "}";

    [Fact]
    public void RootArray_RejectedAsNotObject()
    {
        // 現状: RootElement が Object でなければ（BiomeJson.cs:19）、
        // error に「ルートがオブジェクトではありません」を入れて null を返す。
        var def = BiomeJson.Parse("[" + "{" + Valid + "}" + "]", "t:x", out var error);
        Assert.Null(def);
        Assert.Equal("ルートがオブジェクトではありません", error);
    }

    [Fact]
    public void UnknownKey_RejectedWithKeyName()
    {
        // 現状: Allowed に無いキーが root にあると（BiomeJson.cs:20-21）、
        // error に「未知のキーです: <キー名>」を入れて null を返す。
        var def = BiomeJson.Parse(Biome("\"colour\":1"), "t:x", out var error);
        Assert.Null(def);
        Assert.Equal("未知のキーです: colour", error);
    }

    [Fact]
    public void TopNull_RejectedAsMissingRequiredKey()
    {
        // 現状: top は Required に含まれる（BiomeJson.cs:9）。
        // 値が null のとき TryGetProperty は成功しても ValueKind == Null なので（BiomeJson.cs:30-31）、
        // 「必須のキーがありません: top」を error に入れて null を返す。
        var json = "{\"temperature\":0,\"humidity\":0,\"base_height\":64,\"top\":null,\"filler\":\"t:b\"}";
        var def = BiomeJson.Parse(json, "t:x", out var error);
        Assert.Null(def);
        Assert.Equal("必須のキーがありません: top", error);
    }

    [Theory]
    [InlineData("1.5")]
    [InlineData("-1.5")]
    [InlineData("2")]
    public void HumidityOutOfRange_Rejected(string value)
    {
        // 現状: humidity は TryNumber で -1〜1 に制限される（BiomeJson.cs:35、TryNumber は 83 行目）。
        // 範囲外なら「humidity は -1 以上 1 以下 である必要があります: <値>」を error に入れて null を返す。
        var json = "{\"temperature\":0,\"humidity\":" + value + ",\"base_height\":64,\"top\":\"t:a\",\"filler\":\"t:b\"}";
        var def = BiomeJson.Parse(json, "t:x", out var error);
        Assert.Null(def);
        Assert.Contains("humidity", error);
        Assert.Contains("-1 以上 1 以下", error);
    }

    [Fact]
    public void BaseHeightNegative_RejectedAsOutOfRange()
    {
        // 現状: base_height は TryInt（BiomeJson.cs:36）で整数かだけを見る。
        // 範囲の検査が無いため、-1 は受け入れられ BaseHeight = -1 の定義が返る（BiomeJson.cs:62）。
        // 意図: 高さは 0〜255（docs/superpowers/plans/2026-12-27-world-generation-v1.md:18）なので、
        // 負の値は拒否し error に base_height を含むこと。このテストは現状では FAIL する（src/ は未修正）。
        var json = "{\"temperature\":0,\"humidity\":0,\"base_height\":-1,\"top\":\"t:a\",\"filler\":\"t:b\"}";
        var def = BiomeJson.Parse(json, "t:x", out var error);
        Assert.Null(def);
        Assert.Contains("base_height", error);
    }
}
