namespace SandBox.Core;

/// <summary>terrain-1 の起動に要るもの（設計 §5.2・§5.3）。
/// Fingerprint は world.json に書く値（保存値があればそのまま、無ければ今の定義の指紋）。Spawn は新しいワールドだけで使う。</summary>
public sealed record TerrainOneStart(TerrainOneGenerator Generator, string Fingerprint, SpawnPoint Spawn)
{
    /// <summary>定義から作る。必要な定義やブロックが無ければ InvalidOperationException。指紋の違いなどは warnings に入れる。</summary>
    public static TerrainOneStart Create(BlockRegistry blocks, BiomeRegistry biomes, WorldGenRegistry worldGen, OreRegistry ores,
        long seed, string? storedFingerprint, List<string> warnings)
    {
        var generator = new TerrainOneGenerator(TerrainOneBuilder.Build(blocks, biomes, worldGen, ores, warnings));
        // Build が成功していれば、下の 2 つは必ず引ける。洞窟は無効なので指紋に含めない
        biomes.TryGet(TerrainOneBuilder.BiomeId, out var biome);
        worldGen.TryGet(TerrainOneBuilder.WorldGenId, out var wg);
        var current = GeneratorFingerprint.Compute(biome, wg, ores.All);
        if (GeneratorFingerprint.Mismatch(storedFingerprint, current) is { } warning) warnings.Add(warning);
        return new TerrainOneStart(generator, storedFingerprint ?? current, SpawnFinder.Find(generator, seed));
    }
}
