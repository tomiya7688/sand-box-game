namespace SandBox.Core;

/// <summary>world.json の "Generator" に書ける生成器の名前。選べるのは flat と terrain-1。</summary>
public static class WorldGeneratorNames
{
    /// <summary>平らな地形（既定）。</summary>
    public const string Flat = "flat";

    /// <summary>平原 1 種の地形と水・鉱石（<see cref="TerrainOneGenerator"/>）。出力が変わる変更は次の版の名前にする。</summary>
    public const string TerrainOne = "terrain-1";

    /// <summary>名前が使える生成器として登録済みかどうか（大文字小文字を区別する）。</summary>
    public static bool IsKnown(string name) => string.Equals(name, Flat, StringComparison.Ordinal)
        || string.Equals(name, TerrainOne, StringComparison.Ordinal);

    /// <summary>
    /// 起動に使う生成器の名前を返す。省略（null）と未知の名前は flat になる。
    /// world.json の値そのものは変えない（呼び出し側は保存時に元の値を使う）。
    /// </summary>
    public static string Resolve(string? name) => name != null && IsKnown(name) ? name : Flat;
}
