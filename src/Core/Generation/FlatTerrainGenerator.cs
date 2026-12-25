namespace SandBox.Core;

/// <summary>平らな地形を作る生成器。乱数を使わないためシードは無視する。base:stone・base:dirt・base:grass は読込済みレジストリから引く。
/// 層: 地表（SurfaceY）が草、その下 3 層が土、さらに下が石。SurfaceY=8 なら y=0〜4 が石、y=5〜7 が土、y=8 が草。</summary>
public sealed class FlatTerrainGenerator : IWorldGenerator
{
    /// <summary>地表の草の直下から石までの土の層の厚さ（SurfaceY=8 のとき y=5〜7）。</summary>
    private const int DirtDepth = 3;

    private readonly int _surfaceY;
    private readonly ushort _stone;
    private readonly ushort _dirt;
    private readonly ushort _grass;

    public FlatTerrainGenerator(BlockRegistry registry, int surfaceY)
    {
        if (surfaceY < 0 || surfaceY >= Chunk.Height)
            throw new ArgumentOutOfRangeException(nameof(surfaceY));
        _surfaceY = surfaceY;
        _stone = Require(registry, "base:stone");
        _dirt = Require(registry, "base:dirt");
        _grass = Require(registry, "base:grass");
    }

    /// <summary>この生成器が必要とするブロック名。</summary>
    private static readonly string[] RequiredBlocks = { "base:stone", "base:dirt", "base:grass" };

    /// <summary>
    /// 必須ブロックが揃っていれば生成器を作って true を返す。欠けていれば生成器を作らず false を返し、
    /// 欠けたブロックごとに警告を <paramref name="report"/> へ書く（例外では落とさない。Issue #366）。
    /// </summary>
    public static bool TryCreate(BlockRegistry registry, int surfaceY, LoadReport report, out FlatTerrainGenerator? generator)
    {
        generator = null;
        bool allPresent = true;
        foreach (var name in RequiredBlocks)
        {
            if (registry.TryIdOf(name, out _)) continue;
            allPresent = false;
            report.Warn($"地形生成に必要なブロックが未登録です: {name}（本体 mod の読込に失敗している可能性があります）");
        }
        if (!allPresent) return false;
        generator = new FlatTerrainGenerator(registry, surfaceY);
        return true;
    }

    // 本体 mod が読み込めていないと地形を作れないため、黙って 0 を使わずに明示的に失敗させる
    private static ushort Require(BlockRegistry registry, string name) =>
        registry.TryIdOf(name, out var id)
            ? id
            : throw new InvalidOperationException($"地形生成に必要なブロックが未登録です: {name}（本体 mod の読込に失敗している可能性があります）");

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
