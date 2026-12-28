namespace SandBox.Core;

/// <summary>平らな地形を作る生成器。乱数を使わないためシードは無視する。base:stone・base:dirt・base:grass は読込済みレジストリから引く。
/// 層: 地表（SurfaceY）が草、その下 3 層が土、さらに下が石。SurfaceY=8 なら y=0〜4 が石、y=5〜7 が土、y=8 が草。
/// 必須ブロックが欠けたときの代わり（Issue #366。空気は地面に使わない）:
///   草 → 土、次に石 ／ 土 → 石、次に草 ／ 石 → 土、次に草。
/// 代わりを使ったときは <see cref="LoadReport"/> に警告を残す。3 つとも無いときは起動できない（TryCreate は false）。</summary>
public sealed class FlatTerrainGenerator : IWorldGenerator
{
    /// <summary>地表の草の直下から石までの土の層の厚さ（SurfaceY=8 のとき y=5〜7）。</summary>
    private const int DirtDepth = 3;

    private readonly int _surfaceY;
    private readonly ushort _stone;
    private readonly ushort _dirt;
    private readonly ushort _grass;

    /// <summary>この生成器が必要とするブロック名と、欠けたときの代わりの順（Issue #366 の決まり）。</summary>
    private static readonly IReadOnlyList<(string Name, string[] Fallbacks)> RequiredBlocks = new (string, string[])[]
    {
        ("base:stone", new[] { "base:dirt", "base:grass" }),
        ("base:dirt", new[] { "base:stone", "base:grass" }),
        ("base:grass", new[] { "base:dirt", "base:stone" }),
    };

    /// <summary>
    /// 報告を省くと警告は書かない。必須ブロックが欠けても代わりで起動する。
    /// 3 つとも無いときだけ例外にする（TryCreate を使えば例外にならない）。
    /// </summary>
    public FlatTerrainGenerator(BlockRegistry registry, int surfaceY, LoadReport? report = null)
    {
        if (surfaceY < 0 || surfaceY >= Chunk.Height)
            throw new ArgumentOutOfRangeException(nameof(surfaceY));
        _surfaceY = surfaceY;
        _stone = Resolve(registry, "base:stone", report);
        _dirt = Resolve(registry, "base:dirt", report);
        _grass = Resolve(registry, "base:grass", report);
    }

    /// <summary>
    /// 生成器を作って true を返す。必須ブロックが 1 つでも代わりで埋まるなら起動し、代わりを使った旨を警告に書く。
    /// 1 つも代わりが無いブロックがあれば生成器を作らず false を返し、そのブロックごとに警告を書く。
    /// </summary>
    public static bool TryCreate(BlockRegistry registry, int surfaceY, LoadReport report, out FlatTerrainGenerator? generator)
    {
        generator = null;
        bool resolvable = true;
        foreach (var (name, fallbacks) in RequiredBlocks)
        {
            if (registry.TryIdOf(name, out _) || fallbacks.Any(f => registry.TryIdOf(f, out _))) continue;
            resolvable = false;
            report.Warn($"地形生成に必要なブロックが未登録で、代わりもありません: {name}（本体 mod の読込に失敗している可能性があります）");
        }
        if (!resolvable) return false;
        generator = new FlatTerrainGenerator(registry, surfaceY, report);
        return true;
    }

    /// <summary>名前のブロック ID を返す。無ければ決まった代わりを使い、報告があれば警告を書く。代わりも無ければ例外。</summary>
    private static ushort Resolve(BlockRegistry registry, string name, LoadReport? report)
    {
        if (registry.TryIdOf(name, out var id)) return id;
        foreach (var (required, fallbacks) in RequiredBlocks)
        {
            if (required != name) continue;
            foreach (var fallback in fallbacks)
            {
                if (!registry.TryIdOf(fallback, out id)) continue;
                report?.Warn($"地形生成に必要なブロック {name} が未登録のため、代わりに {fallback} を使います（本体 mod の読込に失敗している可能性があります）");
                return id;
            }
        }
        throw new InvalidOperationException($"地形生成に必要なブロックが未登録で、代わりもありません: {name}（本体 mod の読込に失敗している可能性があります）");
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
