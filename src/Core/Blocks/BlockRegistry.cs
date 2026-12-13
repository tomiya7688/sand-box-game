namespace SandBox.Core;

/// <summary>ブロックIDと定義を対応させるレジストリ。ID 0 は常に base:air。</summary>
public class BlockRegistry
{
    private readonly List<BlockDefinition> _definitions = new();
    private readonly Dictionary<string, ushort> _idsByName = new();
    // 絵の名前（"art:" を除いた名前）を最初に登録された順に並べる。重複なし。atlas のセル順と同じ。
    private readonly List<string> _artTextureNames = new();

    public BlockRegistry()
    {
        // 空気は常に ID 0。
        Register(new BlockDefinition("base:air", false, new Color32(0, 0, 0)));
    }

    /// <summary>登録済みブロック数。</summary>
    public int Count => _definitions.Count;

    /// <summary>
    /// 絵の名前の一覧（"art:" を除いた名前、最初に登録された順、重複なし）。
    /// ChunkMesher と AtlasTextureBuilder はこの並びをセル順として使う。
    /// </summary>
    public IReadOnlyList<string> ArtTextureNames => _artTextureNames;

    /// <summary>定義を登録し、登録順に振ったIDを返す。</summary>
    public ushort Register(BlockDefinition def)
    {
        if (_idsByName.ContainsKey(def.Name))
            throw new InvalidOperationException($"ブロック名が重複しています: {def.Name}");
        // ID は 0 から始まるため、Count が ushort.MaxValue + 1 に達したら満杯。
        if (_definitions.Count > ushort.MaxValue)
            throw new InvalidOperationException("ブロックIDの上限を超えました。");

        // 絵の升が満杯なら、新しい絵の名前は登録しない（例外で止め、何も変えない）。
        string? artName = ArtNameOf(def);
        if (artName is not null
            && !_artTextureNames.Contains(artName)
            && _artTextureNames.Count >= TextureAtlasLayout.ArtCapacity)
            throw new InvalidOperationException(
                $"絵の升は最大 {TextureAtlasLayout.ArtCapacity} 個です: {def.Name}");

        var id = (ushort)_definitions.Count;
        _definitions.Add(def);
        _idsByName[def.Name] = id;
        if (artName is not null && !_artTextureNames.Contains(artName))
            _artTextureNames.Add(artName);
        return id;
    }

    // 絵の名前を返す。絵でなければ null（"art:" の後ろが有効な名前のときだけ絵）。
    private static string? ArtNameOf(BlockDefinition def) =>
        def.IsArtTexture ? def.Texture!.Substring(TextureAtlasLayout.ArtPrefix.Length) : null;

    /// <summary>名前からIDを引く。未登録なら例外。</summary>
    public ushort IdOf(string name) =>
        _idsByName.TryGetValue(name, out var id)
            ? id
            : throw new InvalidOperationException($"未登録のブロック名です: {name}");

    /// <summary>名前からIDを引く。未登録なら false。</summary>
    public bool TryIdOf(string name, out ushort id) => _idsByName.TryGetValue(name, out id);

    /// <summary>IDから定義を引く。</summary>
    public BlockDefinition Get(ushort id) => _definitions[id];
}
