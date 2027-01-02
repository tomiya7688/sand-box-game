using SandBox.Core;
using Xunit;

namespace Core.Tests;

// ブロック JSON の "textures"（面ごとの texture）の読み込みと形の検証。
public class BlockFacesJsonTests
{
    private static string Json(string? entry) =>
        "{\"id\":\"t:b\",\"color\":[1,2,3]" + (entry is null ? "" : "," + entry) + "}";

    [Fact]
    public void Textures_AllThreeFaces_AreParsed()
    {
        var def = BlockJson.Parse(Json("\"textures\":{\"top\":\"art:a\",\"side\":\"art:b\",\"bottom\":\"grain\"}"), out _);
        Assert.NotNull(def);
        Assert.Equal(new BlockFaceTextures("art:a", "art:b", "grain"), def!.Faces);
        Assert.Null(def.Texture);
    }

    [Fact]
    public void Textures_Omitted_FacesIsNull()
    {
        var def = BlockJson.Parse(Json(null), out _);
        Assert.NotNull(def);
        Assert.Null(def!.Faces);
    }

    [Fact]
    public void Textures_PartialAndTexture_KeepBoth()
    {
        var def = BlockJson.Parse(Json("\"texture\":\"grain\",\"textures\":{\"top\":\"art:a\"}"), out _);
        Assert.NotNull(def);
        Assert.NotNull(def!.Faces);
        Assert.Equal("art:a", def.Faces!.Top);
        Assert.Null(def.Faces.Side);
        Assert.Null(def.Faces.Bottom);
        Assert.Equal("grain", def.Texture);
    }

    [Fact]
    public void Textures_UnknownFaceName_Rejected()
    {
        var def = BlockJson.Parse(Json("\"textures\":{\"front\":\"art:a\"}"), out var error);
        Assert.Null(def);
        Assert.Contains("未知のキーです: front", error);
    }

    [Fact]
    public void Textures_NotObject_Rejected()
    {
        var def = BlockJson.Parse(Json("\"textures\":\"art:a\""), out var error);
        Assert.Null(def);
        Assert.Contains("textures", error);
    }

    [Fact]
    public void Textures_EmptyObject_Rejected()
    {
        var def = BlockJson.Parse(Json("\"textures\":{}"), out _);
        Assert.Null(def);
    }

    [Fact]
    public void Textures_ValueNotString_Rejected()
    {
        var def = BlockJson.Parse(Json("\"textures\":{\"top\":5}"), out _);
        Assert.Null(def);
    }

    [Fact]
    public void Textures_NullValue_TreatedAsOmitted()
    {
        var def = BlockJson.Parse(Json("\"textures\":{\"top\":null,\"side\":\"art:b\"}"), out _);
        Assert.NotNull(def);
        Assert.NotNull(def!.Faces);
        Assert.Null(def.Faces!.Top);
        Assert.Equal("art:b", def.Faces.Side);
    }

    [Fact]
    public void Textures_WithLiquid_Rejected()
    {
        var def = BlockJson.Parse("{\"id\":\"t:b\",\"color\":[1,2,3],\"liquid\":true,\"textures\":{\"top\":\"art:a\"}}", out var error);
        Assert.Null(def);
        Assert.Contains("liquid", error);
        Assert.Contains("textures", error);
    }

    [Fact]
    public void Textures_AllValuesNull_Rejected()
    {
        var def = BlockJson.Parse(Json("\"textures\":{\"top\":null}"), out _);
        Assert.Null(def);
    }
}
