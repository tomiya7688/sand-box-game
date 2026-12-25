namespace SandBox.Core;

/// <summary>生成器の名前（<see cref="WorldGeneratorNames"/>）から生成器を作る。</summary>
public static class WorldGeneratorSelection
{
    /// <summary>terrain-1 の水面の高さ。開始位置の探索にも使う。</summary>
    public const int TerrainOneSeaLevel = 60;

    private static readonly string[] TerrainOneBlocks =
    {
        "base:stone", "base:dirt", "base:grass", "base:water", "base:sand",
        "base:copper_ore", "base:gold_ore", "base:iron_ore",
    };

    /// <summary>terrain-1 に必要なブロックが足りなければ flat を返し、warning に理由を入れる（他は null）。</summary>
    public static IWorldGenerator Create(string name, BlockRegistry registry, int surfaceY, out string? warning)
    {
        warning = null;
        if (name == WorldGeneratorNames.TerrainOne
            && TerrainOneBlocks.FirstOrDefault(b => !registry.TryIdOf(b, out _)) is { } missing)
        {
            warning = $"地形生成に必要なブロックが未登録のため flat で起動する: {missing}（本体 mod の読込に失敗している可能性があります）";
            name = WorldGeneratorNames.Flat;
        }
        return name switch
        {
            WorldGeneratorNames.Flat => new FlatTerrainGenerator(registry, surfaceY),
            WorldGeneratorNames.TerrainOne => CreateTerrainOne(registry),
            _ => throw new InvalidOperationException($"生成器「{name}」の作り方が未登録。"),
        };
    }

    /// <summary>terrain-1 を作る。値は設計書（world-generation-design §4・§5.5）のとおり。鉱石は順に置くので順序を変えない。</summary>
    private static TerrainOneGenerator CreateTerrainOne(BlockRegistry registry)
    {
        ushort Require(string name) => registry.IdOf(name);

        return new TerrainOneGenerator(new TerrainOneSettings(
            Stone: Require("base:stone"), Dirt: Require("base:dirt"), Grass: Require("base:grass"),
            Water: Require("base:water"), Sand: Require("base:sand"),
            BaseHeight: 64, Amplitude: 8, NoiseCell: 32, SeaLevel: TerrainOneSeaLevel, FillerDepth: 3, ShoreBand: 0,
            Ores: new[]
            {
                new TerrainOre(Require("base:copper_ore"), MinY: 20, MaxY: 55, Attempts: 10, Size: 6),
                new TerrainOre(Require("base:gold_ore"), MinY: 5, MaxY: 30, Attempts: 2, Size: 4),
                new TerrainOre(Require("base:iron_ore"), MinY: 5, MaxY: 50, Attempts: 8, Size: 6),
            }));
    }
}
