namespace SandBox.Core;

/// <summary>terrain-1 の起動に要るもの（設計 §5.2・§5.3）。
/// Fingerprint は world.json に書く値（保存値があればそのまま、無ければ今の定義の指紋）。Spawn は新しいワールドだけで使う。</summary>
public sealed record TerrainOneStart(TerrainOneGenerator Generator, string Fingerprint, SpawnPoint Spawn)
{
    /// <summary>定義から作る。必要な定義やブロックが無ければ InvalidOperationException。指紋の違いなどは warnings に入れる。</summary>
    /// version は WorldGenSelection.Terrain1（洞窟なし）か Terrain2（洞窟あり。spec 2026-12-28 §7）。
    /// terrain-2 のときだけ洞窟を作り、指紋に掘る一覧の名前を入れる。
    public static TerrainOneStart Create(BlockRegistry blocks, BiomeRegistry biomes, WorldGenRegistry worldGen, OreRegistry ores,
        long seed, string? storedFingerprint, List<string> warnings, string version = WorldGenSelection.Terrain1)
    {
        if (version is not (WorldGenSelection.Terrain1 or WorldGenSelection.Terrain2))
            throw new ArgumentException($"terrain-1 / terrain-2 以外の版です: {version}", nameof(version));

        var settings = TerrainOneBuilder.Build(blocks, biomes, worldGen, ores, warnings);
        // Build が成功していれば、下の 2 つは必ず引ける
        biomes.TryGet(TerrainOneBuilder.BiomeId, out var biome);
        worldGen.TryGet(TerrainOneBuilder.WorldGenId, out var wg);

        IEnumerable<string>? caveNames = null;
        if (version == WorldGenSelection.Terrain2)
        {
            var carve = TerrainOneBuilder.CaveCarveBlocks(blocks, wg, warnings);
            if (carve.Count > 0)
            {
                settings = settings with { Caves = new CaveSettings(carve.Select(c => c.Id).ToArray()) };
                caveNames = carve.Select(c => c.Name).ToArray();
            }
        }

        var generator = new TerrainOneGenerator(settings);
        // Build が警告を出し済み。指紋には、地形に実際に置く鉱石だけを入れる（#485）
        var placed = TerrainOneBuilder.PlaceableOres(blocks, ores, new List<string>());
        var current = GeneratorFingerprint.Compute(biome, wg, placed, caveNames);
        if (GeneratorFingerprint.Mismatch(storedFingerprint, current) is { } warning) warnings.Add(warning);
        return new TerrainOneStart(generator, storedFingerprint ?? current, SpawnFinder.Find(generator, seed));
    }
}
