namespace SandBox.Core;

/// <summary>起動に使う生成器の名前を決める（設計 §5.1）。
/// 新しいワールド（world.json も保存済みチャンクも無い＝ Load が Missing を返した場合）だけ terrain-1。
/// 保存された Generator が terrain-1 なら terrain-1。それ以外（名前なし・flat・未知・読めない＝復旧待ち）は flat。
/// 注: terrain-1 は WorldGeneratorNames.IsKnown に入れていない。ゲームからはまだ選べない（Main は未接続）。</summary>
public static class WorldGenSelection
{
    public const string Terrain1 = "terrain-1";

    public static string Choose(WorldInfoLoadResult load) => load.Status switch
    {
        WorldInfoLoadStatus.Missing => Terrain1,
        WorldInfoLoadStatus.Ok when load.Info?.Generator == Terrain1 => Terrain1,
        _ => WorldGeneratorNames.Flat,
    };
}
