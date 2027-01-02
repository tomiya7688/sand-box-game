namespace SandBox.Core;

/// <summary>平らな地形を作る生成器。乱数を使わないためシードは無視する。石・土・草のブロック名は worldgen の surface 節から受け取り、読み込み済みレジストリから ID を引く（#530。C# に名前を書かない）。
/// 層: 地表（SurfaceY）が草、その下 3 層が土、さらに下が石。SurfaceY=8 なら y=0〜4 が石、y=5〜7 が土、y=8 が草。
/// 必須ブロックが欠けたときの代わりは mod の worldgen JSON（flat_substitutes）から受け取る（Issue #366。C# は ID を決めない）。
/// JSON に代わりが無ければ、その役割で起動できない旨を報告して例外にする（空気では埋めない）。
/// 代わりを使ったときは <see cref="Report"/> に警告を残す。</summary>
public sealed class FlatTerrainGenerator : IWorldGenerator
{
    /// <summary>地表の草の直下から石までの土の層の厚さ（SurfaceY=8 のとき y=5〜7）。</summary>
    private const int DirtDepth = 3;

    /// <summary>役割（flat_substitutes のキー）と、その役割のブロック名（worldgen の surface 節）。</summary>
    private static (string Role, string Name)[] Roles(SurfaceBlockNames names) =>
    [
        ("stone", names.Stone),
        ("dirt", names.Dirt),
        ("grass", names.Grass),
    ];

    private readonly int _surfaceY;
    private readonly ushort _stone;
    private readonly ushort _dirt;
    private readonly ushort _grass;

    /// <summary>代わりを使ったときの警告などを残す。報告を省いた直接構築でも、ここに残る（黙って代わりを使わない）。</summary>
    public LoadReport Report { get; }

    /// <summary>
    /// 必須ブロックを解決して生成器を作る。欠けたものは substitutes（役割 → 代わりの ID の順）で埋め、代わりを使った旨を <see cref="Report"/> に書く。
    /// 代わりも無い役割が 1 つでもあれば、欠けた役割をすべて挙げた例外を投げる（空気では起動しない）。
    /// </summary>
    public FlatTerrainGenerator(BlockRegistry registry, int surfaceY, SurfaceBlockNames names, IReadOnlyDictionary<string, IReadOnlyList<string>>? substitutes = null, LoadReport? report = null)
    {
        if (surfaceY < 0 || surfaceY >= Chunk.Height)
            throw new ArgumentOutOfRangeException(nameof(surfaceY));
        _surfaceY = surfaceY;
        Report = report ?? new LoadReport();

        var ids = new Dictionary<string, ushort>(StringComparer.Ordinal);
        var unresolved = new List<string>();
        foreach (var (role, name) in Roles(names))
        {
            if (TryResolve(registry, substitutes, role, name, Report, out var id)) ids[role] = id;
            else unresolved.Add(name);
        }
        if (unresolved.Count > 0)
            throw new InvalidOperationException(
                $"地形生成に必要なブロックが未登録で、代わりもありません: {string.Join("、", unresolved)}（本体 mod の読み込みに失敗している可能性があります。worldgen の flat_substitutes も確認してください）");

        _stone = ids["stone"];
        _dirt = ids["dirt"];
        _grass = ids["grass"];
    }

    /// <summary>
    /// 生成器を作って true を返す。欠けた役割が代わりで埋まるなら起動し、代わりを使った旨を警告に書く。
    /// 代わりも無い役割があれば生成器を作らず false を返し、その役割ごとに警告を書く（例外にしない）。
    /// </summary>
    public static bool TryCreate(BlockRegistry registry, int surfaceY, SurfaceBlockNames? names, IReadOnlyDictionary<string, IReadOnlyList<string>>? substitutes, LoadReport report, out FlatTerrainGenerator? generator)
    {
        generator = null;
        if (names is null)
        {
            report.Warn("地形生成に必要な石・土・草のブロック名（worldgen の surface 節）がありません");
            return false;
        }
        bool resolvable = true;
        foreach (var (role, name) in Roles(names))
        {
            if (TryResolve(registry, substitutes, role, name, null, out _)) continue;
            resolvable = false;
            report.Warn($"地形生成に必要なブロックが未登録で、代わりもありません: {name}（本体 mod の読み込みに失敗している可能性があります）");
        }
        if (!resolvable) return false;
        generator = new FlatTerrainGenerator(registry, surfaceY, names, substitutes, report);
        return true;
    }

    /// <summary>
    /// 役割の名前のブロック ID を返す。無ければ JSON の代わりの順に最初に登録済みのものを使う。
    /// 代わりを使うときは report に警告を書く（report が null なら書かない。TryCreate の事前確認用）。
    /// </summary>
    private static bool TryResolve(BlockRegistry registry, IReadOnlyDictionary<string, IReadOnlyList<string>>? substitutes,
        string role, string name, LoadReport? report, out ushort id)
    {
        if (registry.TryIdOf(name, out id)) return true;
        if (substitutes is not null && substitutes.TryGetValue(role, out var list))
        {
            foreach (var fallback in list)
            {
                if (!registry.TryIdOf(fallback, out id)) continue;
                report?.Warn($"地形生成に必要なブロック {name} が未登録のため、代わりに {fallback} を使います（本体 mod の読み込みに失敗している可能性があります）");
                return true;
            }
        }
        id = 0;
        return false;
    }

    public Chunk Generate(ChunkPos pos, long seed)
    {
        var chunk = new Chunk(pos);
        for (int z = 0; z < Chunk.SizeXZ; z++)
        for (int x = 0; x < Chunk.SizeXZ; x++)
        {
            int dirtFrom = Math.Max(0, _surfaceY - DirtDepth);
            for (int y = 0; y < dirtFrom; y++) chunk.Set(x, y, z, _stone);
            for (int y = dirtFrom; y < _surfaceY; y++) chunk.Set(x, y, z, _dirt);
            chunk.Set(x, _surfaceY, z, _grass);
        }
        return chunk;
    }
}
