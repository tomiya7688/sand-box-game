namespace SandBox.Core;

/// <summary>world.json の "Generator" に書ける生成器の名前。選べるのは flat・terrain-1・terrain-2。</summary>
public static class WorldGeneratorNames
{
    /// <summary>平らな地形（既定）。</summary>
    public const string Flat = "flat";

    /// <summary>名前が使える生成器として登録済みかどうか（大文字小文字を区別する）。</summary>
    public static bool IsKnown(string name) => name is Flat or WorldGenSelection.Terrain1 or WorldGenSelection.Terrain2;

    /// <summary>
    /// 起動に使う生成器の名前を返す。省略（null）と未知の名前は flat になる。
    /// world.json の値そのものは変えない（呼び出し側は保存時に元の値を使う）。
    /// </summary>
    public static string Resolve(string? name) => name != null && IsKnown(name) ? name : Flat;
}
