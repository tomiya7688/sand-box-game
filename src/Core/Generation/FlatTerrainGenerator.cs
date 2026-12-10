namespace SandBox.Core;

/// <summary>平らな地形を作る生成器。乱数を使わないためシードは無視する。base:stone と base:grass は読込済みレジストリから引く。</summary>
public sealed class FlatTerrainGenerator : IWorldGenerator
{
    private readonly int _surfaceY;
    private readonly ushort _stone;
    private readonly ushort _grass;

    public FlatTerrainGenerator(BlockRegistry registry, int surfaceY)
    {
        if (surfaceY < 0 || surfaceY >= Chunk.Height)
            throw new ArgumentOutOfRangeException(nameof(surfaceY));
        _surfaceY = surfaceY;
        _stone = Require(registry, "base:stone");
        _grass = Require(registry, "base:grass");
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
            for (int y = 0; y < _surfaceY; y++) chunk.Set(x, y, z, _stone);
            chunk.Set(x, _surfaceY, z, _grass);
        }
        return chunk;
    }
}
