namespace SandBox.Core;

/// <summary>読み込んだ定義（バイオーム・worldgen・鉱石）から terrain-1 の設定を作る（設計 §4・§5.5）。
/// v1 はバイオームを平原 1 つに固定する（温度・湿度で選ぶのは terrain-3）。
/// 必要なバイオーム・worldgen・ブロックが無ければ InvalidOperationException。鉱石のブロックが無いだけなら、その鉱石を置かず warnings に理由を入れる。</summary>
public static class TerrainOneBuilder
{
    public const string BiomeId = "base:plains";
    public const string WorldGenId = "base:default";

    /// <summary>洞窟が掘ってよいブロック（caves.carve）を、登録済みの ID と名前で返す（spec 2026-12-28 §6）。
    /// 節が無い・空なら空の一覧。未登録のブロックと液体は warnings に理由を入れて外す。</summary>
    public static IReadOnlyList<(string Name, ushort Id)> CaveCarveBlocks(BlockRegistry blocks, WorldGenDefinition wg, List<string> warnings)
    {
        var result = new List<(string Name, ushort Id)>();
        if (wg.CaveCarve is null) return result;
        foreach (var name in wg.CaveCarve)
        {
            if (!blocks.TryIdOf(name, out var id))
            {
                warnings.Add($"洞窟の掘るブロック {name} が登録されていないため外します");
                continue;
            }
            if (blocks.Get(id).Liquid)
            {
                warnings.Add($"洞窟の掘るブロック {name} は液体のため外します");
                continue;
            }
            result.Add((name, id));
        }
        return result;
    }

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
        foreach (var o in PlaceableOres(blocks, ores, warnings)) // ID の序数順。先の鉱石が石を取る（ブロックは PlaceableOres で確認済み）
        {
            blocks.TryIdOf(o.Block, out var block);
            oreList.Add(new TerrainOre(block, o.MinY, o.MaxY, o.Attempts, o.Size));
        }

        return new TerrainOneSettings(
            Stone: Id(wg.Stone), Dirt: Id(biome.Filler), Grass: Id(biome.Top), Water: Id(wg.Water), Sand: Id(wg.WaterBed),
            BaseHeight: biome.BaseHeight, Amplitude: biome.Amplitude, NoiseCell: wg.NoiseCell, SeaLevel: wg.SeaLevel,
            FillerDepth: biome.FillerDepth, ShoreBand: wg.ShoreBand, Ores: oreList);
    }

    /// <summary>地形に置く鉱石（ID の序数順）。ブロックが登録されていない鉱石は外し、warnings に名前を入れる。
    /// Build と指紋（TerrainOneStart）は、この同じ一覧を使う（#485）。</summary>
    public static IReadOnlyList<OreDefinition> PlaceableOres(BlockRegistry blocks, OreRegistry ores, List<string> warnings)
    {
        var result = new List<OreDefinition>();
        foreach (var o in ores.All)
        {
            if (!blocks.TryIdOf(o.Block, out _))
            {
                warnings.Add($"鉱石 {o.Id} のブロック {o.Block} がないため置きません");
                continue;
            }
            result.Add(o);
        }
        return result;
    }
}
