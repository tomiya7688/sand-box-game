namespace SandBox.Core;

/// <summary>worldgen の定義（mods/&lt;ns&gt;/worldgen/*.json。設計 §4）。ID は "ns:stem"。
/// Stone は石、Water は水、WaterBed は水底と水辺の表面に使う砂（設計 §1 の 4 段）。
/// NoiseCell は地表ノイズの格子間隔、ShoreBand は水辺の帯の幅（0 なら水面より上は全部草）。</summary>
/// CaveCarve は洞窟が掘ってよいブロックの名前（caves.carve）。null なら洞窟の節が無い（洞窟なし）。
/// FlatSubstitutes は平らな地形の必須ブロックが欠けたときの代わり（flat_substitutes。役割 stone/dirt/grass → 代わりの ID の順）。null なら代わりを宣言していない。
/// Surface は地形ノイズ生成器が使う地表の石・土・草の名前（surface 節）。null なら節が無い。
public sealed record WorldGenDefinition(string Id, string Stone, string Water, string WaterBed, int SeaLevel, int NoiseCell, int ShoreBand,
    IReadOnlyList<string>? CaveCarve = null, IReadOnlyDictionary<string, IReadOnlyList<string>>? FlatSubstitutes = null,
    SurfaceBlockNames? Surface = null);

/// <summary>地表の石・土・草のブロック名（worldgen の surface 節）。C# は名前を決めず、JSON から受け取る。</summary>
public sealed record SurfaceBlockNames(string Stone, string Dirt, string Grass);

/// <summary>鉱石の定義（mods/&lt;ns&gt;/ores/*.json。設計 §4・§5.5）。石だけを置き換える。ID は "ns:stem"。</summary>
public sealed record OreDefinition(string Id, string Block, int MinY, int MaxY, int Attempts, int Size);

/// <summary>worldgen 定義の ID 引きレジストリ。</summary>
public sealed class WorldGenRegistry
{
    private readonly Dictionary<string, WorldGenDefinition> _byId = new(StringComparer.Ordinal);

    public int Count => _byId.Count;

    /// <summary>登録する。ID が重複していれば例外。</summary>
    public void Register(WorldGenDefinition def)
    {
        if (!_byId.TryAdd(def.Id, def))
            throw new InvalidOperationException($"worldgen の ID が重複しています: {def.Id}");
    }

    public bool TryGet(string id, out WorldGenDefinition def) => _byId.TryGetValue(id, out def!);
}

/// <summary>鉱石の定義のレジストリ。All は ID の序数順（読み込み順に依らない）。</summary>
public sealed class OreRegistry
{
    private readonly Dictionary<string, OreDefinition> _byId = new(StringComparer.Ordinal);

    public int Count => _byId.Count;

    /// <summary>ID の序数順に並んだ鉱石。</summary>
    public IEnumerable<OreDefinition> All => _byId.Values.OrderBy(o => o.Id, StringComparer.Ordinal);

    /// <summary>登録する。ID が重複していれば例外。</summary>
    public void Register(OreDefinition def)
    {
        if (!_byId.TryAdd(def.Id, def))
            throw new InvalidOperationException($"鉱石の ID が重複しています: {def.Id}");
    }
}
