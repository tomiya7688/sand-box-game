using SandBox.Core;
using Xunit;

namespace Core.Tests;

// RecipeRegistry.Register への直接登録（JSON を経由しない経路）の拒否。
// 期待: 材料が無い・個数が 1 未満のレシピは登録時に拒否する（無言で通ると、材料なしで完成品が出る、または材料だけ消えて完成品が出ない）。
public class RecipeRegistryRefusalBugHuntTests
{
    private const string Station = "base:workbench";

    [Fact]
    public void Register_RecipeWithNoIngredients_IsRefused()
    {
        var recipes = new RecipeRegistry();
        var def = new RecipeDefinition("base:free_planks", Station, Array.Empty<RecipeIngredient>(), new RecipeIngredient(1, 4));

        Assert.Throws<InvalidOperationException>(() => recipes.Register(def));
        Assert.Equal(0, recipes.Count);
    }

    [Fact]
    public void Register_ResultCountZero_IsRefused()
    {
        var recipes = new RecipeRegistry();
        // 完成品 0 個なら、材料だけ減って何も出ない（無言の損失）
        var def = new RecipeDefinition("base:nothing", Station, new[] { new RecipeIngredient(0, 1) }, new RecipeIngredient(1, 0));

        Assert.Throws<InvalidOperationException>(() => recipes.Register(def));
        Assert.Equal(0, recipes.Count);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    public void Register_IngredientCountZeroOrNegative_IsRefused(int count)
    {
        var recipes = new RecipeRegistry();
        // 材料 0 個なら只で作れ、負の個数なら材料が増える
        var def = new RecipeDefinition("base:bad_ingredient", Station, new[] { new RecipeIngredient(0, count) }, new RecipeIngredient(1, 1));

        Assert.Throws<InvalidOperationException>(() => recipes.Register(def));
        Assert.Equal(0, recipes.Count);
    }
}
