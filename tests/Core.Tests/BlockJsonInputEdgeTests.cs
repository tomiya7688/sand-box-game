using SandBox.Core;
using Xunit;

namespace Core.Tests;

// BlockJson の入力の境界（テストのみ）。既存テストが触れていない組み合わせを、
// 読込の文書化された挙動（エラー文・警告文・後勝ち）どおりに確かめる。
public class BlockJsonInputEdgeTests
{
    private const string Ok = "\"id\":\"t:b\",\"color\":[1,2,3]";

    private static string Block(string extra) => "{" + Ok + "," + extra + "}";

    // ---- id ----

    [Theory]
    [InlineData("Base:stone")]
    [InlineData("base:Stone")]
    [InlineData("BASE:STONE")]
    [InlineData(" base:stone")]
    [InlineData("base:stone ")]
    public void Id_UppercaseOrSurroundingSpace_RejectedWithIdMessage(string id)
    {
        var def = BlockJson.Parse("{\"id\":\"" + id + "\",\"color\":[1,2,3]}", out var error);
        Assert.Null(def);
        Assert.Equal("不正な ID です: " + id, error);
    }

    [Fact]
    public void Id_Empty_RejectedWithIdMessage()
    {
        Assert.Null(BlockJson.Parse("{\"id\":\"\",\"color\":[1,2,3]}", out var error));
        Assert.Equal("不正な ID です: ", error);
    }

    [Fact]
    public void Id_DuplicateKey_WarnsAndKeepsLastValue()
    {
        var notes = new List<string>();
        var def = BlockJson.Parse("{\"id\":\"t:a\",\"id\":\"t:b\",\"color\":[1,2,3]}", out var error, null, notes);
        Assert.NotNull(def);
        Assert.Equal("", error);
        Assert.Equal("t:b", def!.Name);
        Assert.Contains(notes, n => n.Contains("キーが重複しています") && n.Contains("id"));
    }

    // ---- behavior ----

    [Fact]
    public void Behavior_UppercaseId_RejectedWithBehaviorMessage()
    {
        Assert.Null(BlockJson.Parse(Block("\"behavior\":\"Mod:Spin\""), out var error));
        Assert.Equal("不正な behavior ID です: Mod:Spin", error);
    }

    // ---- color ----

    [Fact]
    public void Color_SixDigitHexString_RejectedAsNotArray()
    {
        Assert.Null(BlockJson.Parse("{\"id\":\"t:b\",\"color\":\"#ffffff\"}", out var error));
        Assert.Equal("color が無いか配列ではありません", error);
    }

    [Fact]
    public void Color_Bounds0And255_Accepted()
    {
        var lo = BlockJson.Parse("{\"id\":\"t:lo\",\"color\":[0,0,0]}", out var e1);
        Assert.Equal("", e1);
        Assert.Equal(new Color32(0, 0, 0), lo!.Color);

        var hi = BlockJson.Parse("{\"id\":\"t:hi\",\"color\":[255,255,255]}", out var e2);
        Assert.Equal("", e2);
        Assert.Equal(new Color32(255, 255, 255), hi!.Color);
    }

    [Theory]
    [InlineData("[1,2,-1]")]
    [InlineData("[1,2,256]")]
    [InlineData("[1,2,1.5]")]
    [InlineData("[1,2,2147483648]")]
    public void Color_OutOfRangeOrNonInteger_RejectedWithElementMessage(string color)
    {
        Assert.Null(BlockJson.Parse("{\"id\":\"t:b\",\"color\":" + color + "}", out var error));
        Assert.Equal("color の要素は 0〜255 の整数である必要があります", error);
    }

    [Fact]
    public void Color_BooleanElement_RejectedWithElementMessage()
    {
        Assert.Null(BlockJson.Parse("{\"id\":\"t:b\",\"color\":[true,2,3]}", out var error));
        Assert.Equal("color の要素は 0〜255 の整数である必要があります", error);
    }

    [Fact]
    public void Color_DuplicateKey_WarnsAndKeepsLastValue()
    {
        var notes = new List<string>();
        var def = BlockJson.Parse("{\"id\":\"t:b\",\"color\":[1,2,3],\"color\":[7,8,9]}", out var error, null, notes);
        Assert.NotNull(def);
        Assert.Equal("", error);
        Assert.Equal(new Color32(7, 8, 9), def!.Color);
        Assert.Contains(notes, n => n.Contains("キーが重複しています") && n.Contains("color"));
    }

    // ---- 未知のキー（大文字・小文字の違いも別のキーとして拒否する） ----

    [Theory]
    [InlineData("ID")]
    [InlineData("Color")]
    [InlineData("Opaque")]
    public void Key_DifferentCase_RejectedAsUnknown(string key)
    {
        Assert.Null(BlockJson.Parse(Block("\"" + key + "\":true"), out var error));
        Assert.Equal("未知のキーです: " + key, error);
    }

    // ---- 真偽値に文字列を入れた場合 ----

    [Fact]
    public void Opaque_StringTrue_RejectedAsNotBoolean()
    {
        Assert.Null(BlockJson.Parse(Block("\"opaque\":\"true\""), out var error));
        Assert.Equal("opaque が真偽値ではありません", error);
    }

    [Fact]
    public void Translucent_StringTrue_RejectedAsNotBoolean()
    {
        Assert.Null(BlockJson.Parse(Block("\"translucent\":\"true\""), out var error));
        Assert.Equal("translucent が真偽値ではありません", error);
    }

    // ---- null は省略と同じ（警告は 1 件残す） ----

    [Fact]
    public void Translucent_Null_SameAsOmittedAndNotes()
    {
        var notes = new List<string>();
        var def = BlockJson.Parse(Block("\"translucent\":null"), out var error, null, notes);
        Assert.NotNull(def);
        Assert.Equal("", error);
        Assert.Null(def!.Translucent);
        Assert.False(def.IsTranslucent);
        Assert.Contains(notes, n => n.Contains("translucent"));
    }

    [Fact]
    public void Name_Null_SameAsOmittedAndNotes()
    {
        var notes = new List<string>();
        var def = BlockJson.Parse(Block("\"name\":null"), out var error, null, notes);
        Assert.NotNull(def);
        Assert.Equal("", error);
        Assert.Null(def!.DisplayName);
        Assert.Contains(notes, n => n.Contains("name"));
    }

    // ---- 重複キー（opaque は後勝ち） ----

    [Fact]
    public void Opaque_DuplicateKey_WarnsAndKeepsLastValue()
    {
        var notes = new List<string>();
        var def = BlockJson.Parse(Block("\"opaque\":true,\"opaque\":false"), out var error, null, notes);
        Assert.NotNull(def);
        Assert.Equal("", error);
        Assert.False(def!.IsOpaque);
        Assert.Contains(notes, n => n.Contains("キーが重複しています") && n.Contains("opaque"));
    }

    // ---- 空の入力・ルートの型 ----

    [Fact]
    public void EmptyText_RejectedAsJsonError()
    {
        Assert.Null(BlockJson.Parse("", out var error));
        Assert.StartsWith("JSON 不正", error);
    }

    [Fact]
    public void RootArray_RejectedAsNotObject()
    {
        Assert.Null(BlockJson.Parse("[{\"id\":\"t:b\",\"color\":[1,2,3]}]", out var error));
        Assert.Equal("ルートがオブジェクトではありません", error);
    }
}
