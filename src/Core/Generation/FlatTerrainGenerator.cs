namespace SandBox.Core;

/// <summary>平らな地形を作る生成器。乱数を使わないためシードは無視する。</summary>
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
        // 未登録なら基本ブロックを登録する（レジストリ単体でも動くようにする）
        _stone = EnsureRegistered(registry, "base:stone", new Color32(128, 128, 128));
        _grass = EnsureRegistered(registry, "base:grass", new Color32(60, 170, 60));
    }

    private static ushort EnsureRegistered(BlockRegistry registry, string name, Color32 color) =>
        registry.TryIdOf(name, out var id)
            ? id
            : registry.Register(new BlockDefinition(name, true, color));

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
