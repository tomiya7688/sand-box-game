using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #486: ネストしたオブジェクトの中で同じキーが 2 つあれば、後勝ちで黙って使わず拒否する（トップレベルと同じ扱い）。
public class NestedDuplicateKeyRejectTests
{
    // #486: RecipeJson — 材料の中の重複した item は拒否する
    [Fact]
    public void RecipeJson_DuplicateItemInIngredient_IsRejected()
    {
        const string json =
            "{\"id\":\"base:planks\",\"station\":\"base:workbench\"," +
            "\"ingredients\":[{\"item\":\"base:a\",\"item\":\"base:b\",\"count\":1}]," +
            "\"result\":{\"item\":\"base:planks_item\",\"count\":4}}";

        var raw = RecipeJson.Parse(json, out var error);

        Assert.Null(raw);
        Assert.Contains("重複", error);
        Assert.Contains("item", error);
    }

    // #486: RecipeJson — 完成品（result）の中の重複した count は拒否する
    [Fact]
    public void RecipeJson_DuplicateCountInResult_IsRejected()
    {
        const string json =
            "{\"id\":\"base:planks\",\"station\":\"base:workbench\"," +
            "\"ingredients\":[{\"item\":\"base:a\",\"count\":1}]," +
            "\"result\":{\"item\":\"base:planks_item\",\"count\":4,\"count\":8}}";

        var raw = RecipeJson.Parse(json, out var error);

        Assert.Null(raw);
        Assert.Contains("重複", error);
        Assert.Contains("count", error);
    }

    // #486: WorldGenJson — caves の中の重複した carve は拒否する（黙って後の配列だけを使わない）
    [Fact]
    public void WorldGenJson_DuplicateCarveInCaves_IsRejected()
    {
        const string json = """
        {"stone":"base:stone","water":"base:water","water_bed":"base:sand","sea_level":60,"noise_cell":32,
         "caves":{"carve":["base:stone"],"carve":["base:dirt"]}}
        """;

        var def = WorldGenJson.Parse(json, "base:default", out var error);

        Assert.Null(def);
        Assert.Contains("重複", error);
        Assert.Contains("carve", error);
    }
}
