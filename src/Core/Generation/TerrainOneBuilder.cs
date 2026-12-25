namespace SandBox.Core;

/// <summary>読み込んだ定義（バイオーム・worldgen・鉱石）から terrain-1 の設定を作る（設計 §4・§5.5）。
/// v1 はバイオームを平原 1 つに固定する（温度・湿度で選ぶのは terrain-3）。
/// 必要なバイオーム・worldgen・ブロックが無ければ InvalidOperationException。鉱石のブロックが無いだけなら、その鉱石を置かず warnings に理由を入れる。</summary>
public static class TerrainOneBuilder
{
    public const string BiomeId = "base:plains";
    public const string WorldGenId = "base:default";

    public static TerrainOneSettings Build(BlockRegistry blocks, BiomeRegistry biomes, WorldGenRegistry worldGen, OreRegistry ores,
        List<string> warnings, string biomeId = BiomeId, string worldGenId = WorldGenId)
    {
        if (!biomes.TryGet(biomeId, out var biome))
            throw new InvalidOperationException($"terrain-1 に必要なバイオームがありません: {biomeId}");
        if (!worldGen.TryGet(worldGenId, out var wg))
            throw new InvalidOperationException($"terrain-1 に必要な worldgen の定義がありません: {worldGenId}");

        ushort Id(string name) => blocks.TryIdOf(name, out var id)
            ? id
            : throw new InvalidOperationException($"terrain-1 に必要なブロックがありません: {name}");

        var oreList = new List<TerrainOre>();
        foreach (var o in ores.All) // ID の序数順。先の鉱石が石を取る
        {
            if (!blocks.TryIdOf(o.Block, out var block))
            {
                warnings.Add($"鉱石 {o.Id} のブロック {o.Block} がないため置きません");
                continue;
            }
            oreList.Add(new TerrainOre(block, o.MinY, o.MaxY, o.Attempts, o.Size));
        }

        return new TerrainOneSettings(
            Stone: Id(wg.Stone), Dirt: Id(biome.Filler), Grass: Id(biome.Top), Water: Id(wg.Water), Sand: Id(wg.WaterBed),
            BaseHeight: biome.BaseHeight, Amplitude: biome.Amplitude, NoiseCell: wg.NoiseCell, SeaLevel: wg.SeaLevel,
            FillerDepth: biome.FillerDepth, ShoreBand: wg.ShoreBand, Ores: oreList);
    }
}
