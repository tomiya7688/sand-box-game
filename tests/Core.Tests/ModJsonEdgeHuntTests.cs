using System.Linq;
using SandBox.Core;
using Xunit;

namespace Core.Tests;

// 境界入力の探索（テストのみ）。既存の挙動が文書化どおりであることを確かめる。
// 実際のバグは [Fact(Skip = "bug: ...")] の失敗テストとして残す（修正はしない）。
public class ModJsonEdgeHuntTests
{
    private const string BlockOk = "\"id\":\"t:b\",\"color\":[1,2,3]";

    private static string Block(string extra) => "{" + BlockOk + "," + extra + "}";

    // ---- BlockJson: 必須キー・型・空の ID ----

    [Fact]
    public void Block_EmptyObject_RejectedWithoutThrowing()
    {
        var def = BlockJson.Parse("{}", out var error);
        Assert.Null(def);
        Assert.Contains("id", error);
    }

    [Fact]
    public void Block_NullRoot_RejectedAsNotObject()
    {
        var def = BlockJson.Parse("null", out var error);
        Assert.Null(def);
        Assert.Equal("ルートがオブジェクトではありません", error);
    }

    [Theory]
    [InlineData("{\"id\":null,\"color\":[1,2,3]}")]
    [InlineData("{\"id\":5,\"color\":[1,2,3]}")]
    [InlineData("{\"id\":\"\",\"color\":[1,2,3]}")]
    [InlineData("{\"id\":\"nocolon\",\"color\":[1,2,3]}")]
    public void Block_BadId_Rejected(string json)
    {
        Assert.Null(BlockJson.Parse(json, out var error));
        Assert.NotEqual("", error);
    }

    [Theory]
    [InlineData("[1,2]")]          // 2 成分
    [InlineData("[1,2,3,4]")]      // 4 成分
    [InlineData("[]")]             // 空
    [InlineData("\"#fff\"")]       // 文字列
    [InlineData("[1,2,\"3\"]")]    // 文字列の要素
    [InlineData("[1,2,256]")]      // 範囲外
    [InlineData("[1,2,-1]")]       // 負
    [InlineData("[1,2,1.5]")]      // 小数
    [InlineData("[1,2,1e400]")]    // 溢れ
    public void Block_BadColour_Rejected(string color)
    {
        var def = BlockJson.Parse("{\"id\":\"t:b\",\"color\":" + color + "}", out var error);
        Assert.Null(def);
        Assert.NotEqual("", error);
    }

    [Fact]
    public void Block_NumberWhereStringExpected_Rejected()
    {
        Assert.Null(BlockJson.Parse("{\"id\":\"t:b\",\"color\":[1,2,3],\"texture\":7}", out var error));
        Assert.Equal("texture が文字列ではありません", error);
    }

    [Fact]
    public void Block_NameNumber_Rejected()
    {
        Assert.Null(BlockJson.Parse(Block("\"name\":3"), out var error));
        Assert.Equal("name が文字列ではありません", error);
    }

    [Fact]
    public void Block_TexturesEmptyObject_Rejected()
    {
        Assert.Null(BlockJson.Parse(Block("\"textures\":{}"), out var error));
        Assert.Contains("少なくとも 1 つ", error);
    }

    [Fact]
    public void Block_TexturesNumericFace_Rejected()
    {
        Assert.Null(BlockJson.Parse(Block("\"textures\":{\"top\":5}"), out var error));
        Assert.Contains("top", error);
    }

    [Fact]
    public void Block_TexturesUnknownFace_Rejected()
    {
        Assert.Null(BlockJson.Parse(Block("\"textures\":{\"front\":\"x\"}"), out var error));
        Assert.Contains("未知のキー", error);
    }

    // ---- BlockJson: shape ----

    [Fact]
    public void Shape_EmptyArms_AcceptedAsDocumented()
    {
        // 仕様: arms は省略時 空。空の配列も同じ扱いで受け入れる。
        var def = BlockJson.Parse(Block("\"shape\":{\"group\":\"g\",\"center\":{\"min\":[0,0,0],\"max\":[1,1,1]},\"arms\":[]}"), out var error);
        Assert.NotNull(def);
        Assert.Equal("", error);
        Assert.Empty(def!.Shape!.Arms);
    }

    [Fact]
    public void Shape_NullArms_AcceptedWithNote()
    {
        var notes = new List<string>();
        var def = BlockJson.Parse(Block("\"shape\":{\"group\":\"g\",\"center\":{\"min\":[0,0,0],\"max\":[1,1,1]},\"arms\":null}"), out var error, null, notes);
        Assert.NotNull(def);
        Assert.Empty(def!.Shape!.Arms);
        Assert.Contains(notes, n => n.Contains("shape.arms") && n.Contains("null"));
    }

    [Fact]
    public void Shape_EmptyGroup_Rejected()
    {
        Assert.Null(BlockJson.Parse(Block("\"shape\":{\"group\":\"\",\"center\":{\"min\":[0,0,0],\"max\":[1,1,1]}}"), out var error));
        Assert.Contains("shape.group", error);
    }

    [Theory]
    [InlineData("[0,0]")]
    [InlineData("[0,0,0,0]")]
    [InlineData("[0,0,\"0\"]")]
    [InlineData("[0,0,1e400]")]
    public void Shape_BadVector_Rejected(string vec)
    {
        var json = Block("\"shape\":{\"group\":\"g\",\"center\":{\"min\":" + vec + ",\"max\":[1,1,1]}}");
        Assert.Null(BlockJson.Parse(json, out var error));
        Assert.Contains("shape.center.min", error);
    }

    [Fact]
    public void Shape_CenterMinNotLessThanMax_Rejected()
    {
        Assert.Null(BlockJson.Parse(Block("\"shape\":{\"group\":\"g\",\"center\":{\"min\":[0,0,0],\"max\":[0,1,1]}}"), out var error));
        Assert.Contains("min < max", error);
    }

    [Fact]
    public void Shape_ArmsNotArray_Rejected()
    {
        Assert.Null(BlockJson.Parse(Block("\"shape\":{\"group\":\"g\",\"center\":{\"min\":[0,0,0],\"max\":[1,1,1]},\"arms\":{}}"), out var error));
        Assert.Contains("配列", error);
    }

    [Fact]
    public void Shape_DeepUnknownKeyInsideArmWhen_Rejected()
    {
        var json = Block("\"shape\":{\"group\":\"g\",\"center\":{\"min\":[0,0,0],\"max\":[1,1,1]}," +
            "\"arms\":[{\"min\":[0,0,0],\"max\":[1,1,1],\"when\":{\"neighbor_group\":\"g\",\"dir\":\"up\",\"extra\":{\"deep\":[1,{\"x\":2}]}}}]}");
        Assert.Null(BlockJson.Parse(json, out var error));
        Assert.Contains("extra", error);
    }

    [Fact]
    public void Shape_ArmWhenDirInvalid_Rejected()
    {
        var json = Block("\"shape\":{\"group\":\"g\",\"center\":{\"min\":[0,0,0],\"max\":[1,1,1]}," +
            "\"arms\":[{\"min\":[0,0,0],\"max\":[1,1,1],\"when\":{\"neighbor_group\":\"g\",\"dir\":\"forward\"}}]}");
        Assert.Null(BlockJson.Parse(json, out var error));
        Assert.Contains("when.dir", error);
    }

    [Fact]
    public void Shape_NonObjectShape_Rejected()
    {
        Assert.Null(BlockJson.Parse(Block("\"shape\":\"cube\""), out var error));
        Assert.Contains("shape", error);
    }

    [Fact]
    public void Shape_FacingNumber_Rejected()
    {
        Assert.Null(BlockJson.Parse(Block("\"shape\":{\"group\":\"g\",\"facing\":1,\"center\":{\"min\":[0,0,0],\"max\":[1,1,1]}}"), out var error));
        Assert.Contains("真偽値", error);
    }

    // ---- 深いネスト・壊れた文字列 ----

    [Fact]
    public void Block_DeeplyNestedUnknownKey_RejectedWithoutThrowing()
    {
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < 100; i++) sb.Append('[');
        for (int i = 0; i < 100; i++) sb.Append(']');
        var def = BlockJson.Parse(Block("\"junk\":" + sb), out var error);
        Assert.Null(def);
        Assert.NotEqual("", error);
    }

    [Fact]
    public void Block_LoneSurrogateInId_RejectedWithoutThrowing()
    {
        var def = BlockJson.Parse("{\"id\":\"\\ud800\",\"color\":[1,2,3]}", out var error);
        Assert.Null(def);
        Assert.NotEqual("", error);
    }

    [Fact]
    public void Block_LoneSurrogateAsKey_RejectedWithoutThrowing()
    {
        var def = BlockJson.Parse("{\"id\":\"t:b\",\"color\":[1,2,3],\"\\ud800\":1}", out var error);
        Assert.Null(def);
        Assert.NotEqual("", error);
    }

    [Fact]
    public void Block_TrailingGarbage_RejectedAsJson()
    {
        Assert.Null(BlockJson.Parse("{\"id\":\"t:b\",\"color\":[1,2,3]} {}", out var error));
        Assert.StartsWith("JSON 不正", error);
    }

    // ---- ItemJson ----

    [Fact]
    public void Item_EmptyObject_Rejected()
    {
        Assert.Null(ItemJson.Parse("{}", out var error));
        Assert.Contains("id", error);
    }

    [Theory]
    [InlineData("{\"id\":\"t:i\",\"places_block\":5}")]
    [InlineData("{\"id\":\"t:i\",\"places_block\":\"\"}")]
    [InlineData("{\"id\":\"\"}")]
    [InlineData("{\"id\":[\"t:i\"]}")]
    public void Item_BadValues_Rejected(string json)
    {
        Assert.Null(ItemJson.Parse(json, out var error));
        Assert.NotEqual("", error);
    }

    [Fact]
    public void Item_NullPlacesBlock_AcceptedWithNote()
    {
        var notes = new List<string>();
        var raw = ItemJson.Parse("{\"id\":\"t:i\",\"places_block\":null}", out var error, notes);
        Assert.NotNull(raw);
        Assert.Null(raw!.Value.PlacesBlock);
        Assert.Contains(notes, n => n.Contains("places_block"));
    }

    // ---- BiomeJson / OreJson / WorldGenJson / EntityJson ----

    private const string BiomeOk = "\"temperature\":0,\"humidity\":0,\"base_height\":64,\"top\":\"t:a\",\"filler\":\"t:b\"";

    [Fact]
    public void Biome_EmptyObject_RejectedAsMissingKey()
    {
        Assert.Null(BiomeJson.Parse("{}", "t:x", out var error));
        Assert.Equal("必須のキーがありません: temperature", error);
    }

    [Theory]
    [InlineData("\"temperature\":\"0\"")]
    [InlineData("\"temperature\":2")]
    [InlineData("\"base_height\":1.5")]
    [InlineData("\"top\":5")]
    [InlineData("\"top\":\"Bad\"")]
    [InlineData("\"plants\":\"t:x\"")]
    [InlineData("\"plants\":[5]")]
    [InlineData("\"plants\":[\"\"]")]
    [InlineData("\"filler_depth\":-1")]
    public void Biome_BadValue_Rejected(string field)
    {
        // 同じキーの後勝ちを避けるため、BiomeOk の同名のキーを外してから書き足す
        var key = field.Split(':')[0];
        var json = "{" + string.Join(",", BiomeOk.Split(',').Where(p => !p.StartsWith(key + ":")).Append(field)) + "}";
        Assert.Null(BiomeJson.Parse(json, "t:x", out var error));
        Assert.NotEqual("", error);
    }

    [Fact]
    public void Biome_UnknownNestedPlantsObject_RejectedAsNotArray()
    {
        Assert.Null(BiomeJson.Parse("{" + BiomeOk + ",\"plants\":{\"a\":1}}", "t:x", out var error));
        Assert.Equal("plants が配列ではありません", error);
    }

    [Fact]
    public void Biome_LoneSurrogateInPlantId_RejectedWithoutThrowing()
    {
        var json = "{" + BiomeOk + ",\"plants\":[\"\\ud800\"]}";
        Assert.Null(BiomeJson.Parse(json, "t:x", out var error));
        Assert.NotEqual("", error);
    }

    [Fact]
    public void Biome_NumberOverflowInTemperature_RejectedAsOutOfRange()
    {
        // 1e400 は double の無限大として読まれ、範囲外として拒否される（例外にはならない）。
        var json = "{\"temperature\":1e400,\"humidity\":0,\"base_height\":64,\"top\":\"t:a\",\"filler\":\"t:b\"}";
        Assert.Null(BiomeJson.Parse(json, "t:x", out var error));
        Assert.Contains("temperature", error);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"block\":\"t:ore\"}")]
    [InlineData("{\"block\":\"t:ore\",\"min_y\":1,\"max_y\":10,\"attempts\":1}")]
    [InlineData("{\"block\":\"t:ore\",\"min_y\":0,\"max_y\":10,\"attempts\":1,\"size\":1}")]
    [InlineData("{\"block\":\"t:ore\",\"min_y\":10,\"max_y\":5,\"attempts\":1,\"size\":1}")]
    [InlineData("{\"block\":\"t:ore\",\"min_y\":1,\"max_y\":10,\"attempts\":2000,\"size\":1}")]
    [InlineData("{\"block\":\"t:ore\",\"min_y\":1,\"max_y\":10,\"attempts\":1,\"size\":1.0}")]
    public void Ore_BadValues_Rejected(string json)
    {
        Assert.Null(OreJson.Parse(json, "t:o", out var error));
        Assert.NotEqual("", error);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"stone\":\"t:s\",\"water\":\"t:w\",\"water_bed\":\"t:b\",\"sea_level\":0,\"noise_cell\":8}")]
    [InlineData("{\"stone\":\"t:s\",\"water\":\"t:w\",\"water_bed\":\"t:b\",\"sea_level\":60,\"noise_cell\":0}")]
    [InlineData("{\"stone\":\"t:s\",\"water\":\"t:w\",\"water_bed\":\"t:b\",\"sea_level\":60,\"noise_cell\":8,\"shore_band\":-1}")]
    [InlineData("{\"stone\":[],\"water\":\"t:w\",\"water_bed\":\"t:b\",\"sea_level\":60,\"noise_cell\":8}")]
    public void WorldGen_BadValues_Rejected(string json)
    {
        Assert.Null(WorldGenJson.Parse(json, "t:g", out var error));
        Assert.NotEqual("", error);
    }

    [Fact]
    public void WorldGen_CavesNull_WarnsAndLoads()
    {
        const string json = "{\"stone\":\"base:stone\",\"water\":\"base:water\",\"water_bed\":\"base:sand\",\"sea_level\":60,\"noise_cell\":32,\"caves\":null}";
        var notes = new List<string>();
        var def = WorldGenJson.Parse(json, "base:default", out var error, notes);
        Assert.NotNull(def);
        Assert.Equal("", error);
        Assert.Null(def!.CaveCarve);
        Assert.Contains(notes, n => n == "caves: null は省略と同じ扱いにします");
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("{\"id\":\"t:e\",\"health\":0,\"speed\":1}")]
    [InlineData("{\"id\":\"t:e\",\"health\":1.5,\"speed\":1}")]
    [InlineData("{\"id\":\"t:e\",\"health\":5,\"speed\":-1}")]
    [InlineData("{\"id\":\"t:e\",\"health\":5,\"speed\":1,\"spawn\":{\"light\":{\"min\":-1,\"max\":3}}}")]
    [InlineData("{\"id\":\"t:e\",\"health\":5,\"speed\":1,\"spawn\":{\"limit\":0}}")]
    [InlineData("{\"id\":\"t:e\",\"health\":5,\"speed\":1,\"spawn\":{\"light\":{\"min\":1,\"max\":3,\"avg\":2}}}")]
    [InlineData("{\"id\":\"t:e\",\"health\":5,\"speed\":1,\"spawn\":{\"on\":{\"x\":1}}}")]
    public void Entity_BadValues_Rejected(string json)
    {
        Assert.Null(EntityJson.Parse(json, out var error));
        Assert.NotEqual("", error);
    }

    [Fact]
    public void Entity_NestedDuplicateSpawnKey_Rejected()
    {
        var json = "{\"id\":\"t:e\",\"health\":5,\"speed\":1,\"spawn\":{\"limit\":1,\"limit\":2}}";
        Assert.Null(EntityJson.Parse(json, out var error));
        Assert.Contains("重複", error);
    }

    [Fact]
    public void Entity_ArrayRoot_RejectedWithoutThrowing()
    {
        Assert.Null(EntityJson.Parse("[{\"id\":\"t:e\"}]", out var error));
        Assert.NotEqual("", error);
    }

    [Fact]
    public void Bug_Entity_LightMinGreaterThanMax_Rejected()
    {
        var json = "{\"id\":\"t:e\",\"health\":5,\"speed\":1,\"spawn\":{\"light\":{\"min\":15,\"max\":0}}}";
        Assert.Null(EntityJson.Parse(json, out var error));
        Assert.NotEqual("", error);
    }
}
