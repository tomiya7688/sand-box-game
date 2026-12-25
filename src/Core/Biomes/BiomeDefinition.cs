namespace SandBox.Core;

/// <summary>
/// バイオーム定義（mods/&lt;ns&gt;/biomes/*.json）。ID はファイル名から作る（"ns:stem"）。
/// Top / Filler / Plants の ID は、この段階ではブロックと照合しない（地形生成で解決する）。
/// </summary>
public record BiomeDefinition(
    string Id,
    double Temperature,
    double Humidity,
    int BaseHeight,
    int Amplitude,
    string Top,
    string Filler,
    int FillerDepth,
    IReadOnlyList<string> Plants);

/// <summary>バイオームの ID 引きレジストリ。</summary>
public sealed class BiomeRegistry
{
    private readonly Dictionary<string, BiomeDefinition> _byId = new(StringComparer.Ordinal);

    public int Count => _byId.Count;

    public IEnumerable<BiomeDefinition> All => _byId.Values;

    /// <summary>登録する。ID が重複していれば例外。</summary>
    public void Register(BiomeDefinition def)
    {
        if (!_byId.TryAdd(def.Id, def))
            throw new InvalidOperationException($"バイオームの ID が重複しています: {def.Id}");
    }

    public bool TryGet(string id, out BiomeDefinition def) => _byId.TryGetValue(id, out def!);
}
