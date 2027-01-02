using SandBox.Core;
using Xunit;

namespace Core.Tests;

// レシピ JSON（mods/<ns>/recipes/*.json）の読み込みと検証。仕様は docs/superpowers/specs/2027-01-04-workbench-craft-design.md §3〜§4。
public class RecipeJsonTests
{
    private const string Valid =
        "{\"id\":\"base:planks\",\"station\":\"base:workbench\"," +
        "\"ingredients\":[{\"item\":\"base:oak_log_item\",\"count\":1}]," +
        "\"result\":{\"item\":\"base:planks_item\",\"count\":4}}";

    // 1 か所だけを差し替えた JSON を作る（置換元は Valid に必ず含まれる文字列）
    private static string With(string from, string to)
    {
        Assert.Contains(from, Valid);
        return Valid.Replace(from, to);
    }

    [Fact]
    public void ValidRecipe_Parses_WithIdStationIngredientsAndResult()
    {
        var raw = RecipeJson.Parse(Valid, out var error);

        Assert.NotNull(raw);
        Assert.Equal("", error);
        Assert.Equal("base:planks", raw!.Value.Id);
        Assert.Equal("base:workbench", raw.Value.Station);
        var ingredient = Assert.Single(raw.Value.Ingredients);
        Assert.Equal("base:oak_log_item", ingredient.Item);
        Assert.Equal(1, ingredient.Count);
        Assert.Equal("base:planks_item", raw.Value.Result.Item);
        Assert.Equal(4, raw.Value.Result.Count);
    }

    [Fact]
    public void UnknownTopLevelKey_IsRejected_NamingTheKey()
    {
        var raw = RecipeJson.Parse(With("\"id\":\"base:planks\",", "\"id\":\"base:planks\",\"colour\":\"red\","), out var error);

        Assert.Null(raw);
        Assert.Contains("colour", error);
    }

    [Fact]
    public void DuplicateTopLevelKey_IsRejected_NamingTheKey()
    {
        var raw = RecipeJson.Parse(With("\"id\":\"base:planks\",", "\"id\":\"base:planks\",\"id\":\"base:other\","), out var error);

        Assert.Null(raw);
        Assert.Contains("id", error);
    }

    [Fact]
    public void IdWithoutNamespace_IsRejected_NamingTheKey()
    {
        var raw = RecipeJson.Parse(With("\"id\":\"base:planks\"", "\"id\":\"planks\""), out var error);

        Assert.Null(raw);
        Assert.Contains("id", error);
        Assert.Contains("planks", error);
    }

    [Fact]
    public void MissingStation_IsRejected_NamingTheKey()
    {
        var raw = RecipeJson.Parse(With("\"station\":\"base:workbench\",", ""), out var error);

        Assert.Null(raw);
        Assert.Contains("station", error);
    }

    [Fact]
    public void StationWithoutNamespace_IsRejected_NamingTheKey()
    {
        var raw = RecipeJson.Parse(With("\"station\":\"base:workbench\"", "\"station\":\"workbench\""), out var error);

        Assert.Null(raw);
        Assert.Contains("station", error);
    }

    [Fact]
    public void MissingIngredients_IsRejected_NamingTheKey()
    {
        var raw = RecipeJson.Parse(With("\"ingredients\":[{\"item\":\"base:oak_log_item\",\"count\":1}],", ""), out var error);

        Assert.Null(raw);
        Assert.Contains("ingredients", error);
    }

    [Fact]
    public void EmptyIngredients_IsRejected_NamingTheKey()
    {
        var raw = RecipeJson.Parse(With("[{\"item\":\"base:oak_log_item\",\"count\":1}]", "[]"), out var error);

        Assert.Null(raw);
        Assert.Contains("ingredients", error);
    }

    [Fact]
    public void IngredientUnknownKey_IsRejected_NamingTheKey()
    {
        var raw = RecipeJson.Parse(With("\"count\":1}]", "\"count\":1,\"slot\":2}]"), out var error);

        Assert.Null(raw);
        Assert.Contains("slot", error);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(10000)]
    public void IngredientCountOutOfRange_IsRejected_NamingTheKey(int count)
    {
        var raw = RecipeJson.Parse(With("\"count\":1}]", $"\"count\":{count}}}]"), out var error);

        Assert.Null(raw);
        Assert.Contains("count", error);
    }

    [Fact]
    public void IngredientWithoutItem_IsRejected_NamingTheKey()
    {
        var raw = RecipeJson.Parse(With("{\"item\":\"base:oak_log_item\",\"count\":1}", "{\"count\":1}"), out var error);

        Assert.Null(raw);
        Assert.Contains("item", error);
    }

    [Fact]
    public void IngredientItemWithoutNamespace_IsRejected_NamingTheKey()
    {
        var raw = RecipeJson.Parse(With("\"item\":\"base:oak_log_item\"", "\"item\":\"oak_log\""), out var error);

        Assert.Null(raw);
        Assert.Contains("item", error);
        Assert.Contains("oak_log", error);
    }

    [Fact]
    public void DuplicateIngredientItem_IsRejected_NamingTheKey()
    {
        var raw = RecipeJson.Parse(With(
            "[{\"item\":\"base:oak_log_item\",\"count\":1}]",
            "[{\"item\":\"base:oak_log_item\",\"count\":1},{\"item\":\"base:oak_log_item\",\"count\":2}]"), out var error);

        Assert.Null(raw);
        Assert.Contains("item", error);
    }

    [Fact]
    public void MissingResult_IsRejected_NamingTheKey()
    {
        var raw = RecipeJson.Parse(With(",\"result\":{\"item\":\"base:planks_item\",\"count\":4}", ""), out var error);

        Assert.Null(raw);
        Assert.Contains("result", error);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(10000)]
    public void ResultCountOutOfRange_IsRejected_NamingTheKey(int count)
    {
        var raw = RecipeJson.Parse(With("\"count\":4}", $"\"count\":{count}}}"), out var error);

        Assert.Null(raw);
        Assert.Contains("count", error);
    }

    [Fact]
    public void RootNotAnObject_IsRejected()
    {
        var raw = RecipeJson.Parse("[]", out var error);

        Assert.Null(raw);
        Assert.NotEqual("", error);
    }
}
