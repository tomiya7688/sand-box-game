namespace SandBox.Core;

/// <summary>レシピの材料または完成品。項目は ItemRegistry の ID で表す。</summary>
public readonly record struct RecipeIngredient(ushort Item, int Count);

/// <summary>読み込み済みのレシピ。Station は作業台の名前（ID 形式）、Ingredients は材料の一覧。</summary>
public sealed record RecipeDefinition(string Id, string Station, IReadOnlyList<RecipeIngredient> Ingredients, RecipeIngredient Result);

/// <summary>レシピ ID から定義を引く登録簿。同じ ID は 2 回登録できない。</summary>
public class RecipeRegistry
{
    private readonly Dictionary<string, RecipeDefinition> _byId = new(StringComparer.Ordinal);

    /// <summary>登録済みレシピ数。</summary>
    public int Count => _byId.Count;

    /// <summary>定義を登録する。ID が重複する、材料が無い、完成品の個数が 0 以下、材料の個数が 0 以下のいずれかなら例外。</summary>
    public void Register(RecipeDefinition def)
    {
        if (def.Ingredients.Count == 0)
            throw new InvalidOperationException($"レシピに材料がありません: {def.Id}");
        if (def.Result.Count < 1)
            throw new InvalidOperationException($"レシピの完成品は 1 個以上が必要です: {def.Id}（個数 {def.Result.Count}）");
        foreach (var ingredient in def.Ingredients)
        {
            if (ingredient.Count < 1)
                throw new InvalidOperationException($"レシピの材料の個数は 1 以上が必要です: {def.Id}（項目 {ingredient.Item}、個数 {ingredient.Count}）");
        }
        if (!_byId.TryAdd(def.Id, def))
            throw new InvalidOperationException($"レシピ ID が重複しています: {def.Id}");
    }

    /// <summary>ID でレシピを引く。未登録なら例外。</summary>
    public RecipeDefinition Get(string id) =>
        _byId.TryGetValue(id, out var def)
            ? def
            : throw new InvalidOperationException($"未登録のレシピ ID です: {id}");

    /// <summary>ID でレシピを引く。未登録なら false。</summary>
    public bool TryGet(string id, out RecipeDefinition? def) => _byId.TryGetValue(id, out def);

    /// <summary>全レシピを ID の順（ordinal）で返す。</summary>
    public IEnumerable<RecipeDefinition> All =>
        _byId.Values.OrderBy(d => d.Id, StringComparer.Ordinal);
}
