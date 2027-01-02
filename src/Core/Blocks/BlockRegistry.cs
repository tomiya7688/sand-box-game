namespace SandBox.Core;

/// <summary>ブロックIDと定義を対応させるレジストリ。ID 0 は常に base:air。</summary>
public class BlockRegistry
{
    private readonly List<BlockDefinition> _definitions = new();
    private readonly Dictionary<string, ushort> _idsByName = new();
    // 絵の名前（"art:" を除いた名前）を最初に登録された順に並べる。重複なし。atlas のセル順と同じ。
    private readonly List<string> _artTextureNames = new();
    // 登録済みブロックの shape.group の集まり（when.neighbor_group の照合に使う）。
    private readonly HashSet<string> _groups = new(StringComparer.Ordinal);

    public BlockRegistry()
    {
        // 空気は常に ID 0。
        Register(new BlockDefinition("base:air", false, new Color32(0, 0, 0)));
    }

    /// <summary>
    /// 未登録の ID の代わりに描く・扱う定義（目立つ赤紫の立方体。#380）。登録簿には入らない。
    /// </summary>
    public static readonly BlockDefinition Missing =
        new("?missing", true, new Color32(255, 0, 255), Texture: "blocks");

    /// <summary>描画と世界の読み取り用。未登録の ID は <see cref="Missing"/> を返す（例外で描画が止まらないように。#380）。</summary>
    public BlockDefinition GetOrMissing(ushort id) => id < _definitions.Count ? _definitions[id] : Missing;

    /// <summary>登録済みブロック数。</summary>
    public int Count => _definitions.Count;

    /// <summary>
    /// 絵の名前の一覧（"art:" を除いた名前、最初に登録された順、重複なし）。
    /// ChunkMesher と AtlasTextureBuilder はこの並びをセル順として使う。
    /// </summary>
    public IReadOnlyList<string> ArtTextureNames => _artTextureNames;

    /// <summary>登録済みブロックの shape.group の集まり（形を持つブロックだけ）。</summary>
    public IReadOnlySet<string> Groups => _groups;

    /// <summary>光る（Light が 1 以上の）ブロックが 1 つでも登録されていれば真。</summary>
    public bool HasLightSources { get; private set; }

    /// <summary>定義を登録し、登録順に振ったIDを返す。</summary>
    public ushort Register(BlockDefinition def)
    {
        if (_idsByName.ContainsKey(def.Name))
            throw new InvalidOperationException($"ブロック名が重複しています: {def.Name}");
        // ID は 0 から始まるため、Count が ushort.MaxValue + 1 に達したら満杯。
        if (_definitions.Count > ushort.MaxValue)
            throw new InvalidOperationException("ブロック ID の上限を超えました。");

        // 絵の升が満杯なら、新しい絵の名前は 1 つも登録しない（例外で止め、何も変えない）。全か無か。
        var newArtNames = def.ArtNamesUsed().Where(name => !_artTextureNames.Contains(name)).ToList();
        if (_artTextureNames.Count + newArtNames.Count > TextureAtlasLayout.ArtCapacity)
            throw new InvalidOperationException(
                $"絵は全部で最大 {TextureAtlasLayout.ArtCapacity} 個です: {def.Name}");

        var id = (ushort)_definitions.Count;
        _definitions.Add(def);
        _idsByName[def.Name] = id;
        _artTextureNames.AddRange(newArtNames);
        if (def.Shape is { } shape) _groups.Add(shape.Group);
        if (def.Light > 0) HasLightSources = true;
        return id;
    }

    /// <summary>名前からIDを引く。未登録なら例外。</summary>
    public ushort IdOf(string name) =>
        _idsByName.TryGetValue(name, out var id)
            ? id
            : throw new InvalidOperationException($"未登録のブロック名です: {name}");

    /// <summary>名前からIDを引く。未登録なら false。</summary>
    public bool TryIdOf(string name, out ushort id) => _idsByName.TryGetValue(name, out id);

    /// <summary>
    /// IDから定義を引く。範囲外の ID は ArgumentOutOfRangeException（ParamName は id）。
    /// 無効な ID を air に化けさせて混入させないため、ItemRegistry.Get と同じ扱いにする（#151）。
    /// </summary>
    public BlockDefinition Get(ushort id)
    {
        if (id >= _definitions.Count)
            throw new ArgumentOutOfRangeException(nameof(id), id, $"範囲外のブロック ID です: {id}（登録数 {_definitions.Count}）");
        return _definitions[id];
    }

    /// <summary>
    /// 登録されているかを確かめて定義を引く。未登録（mod を外した後の保存データなど）は例外にせず false を返す（#380）。
    /// </summary>
    public bool TryGet(ushort id, out BlockDefinition definition)
    {
        if (id < _definitions.Count)
        {
            definition = _definitions[id];
            return true;
        }
        definition = null!;
        return false;
    }
}
