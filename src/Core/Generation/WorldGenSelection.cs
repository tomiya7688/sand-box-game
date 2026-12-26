namespace SandBox.Core;

/// <summary>起動に使う生成器の名前を決める（設計 §5.1、spec 2026-12-28 §7）。
/// 新しいワールド（world.json も保存済みチャンクも無い＝ Load が Missing を返した場合）は terrain-2（洞窟あり）。
/// 保存された Generator が terrain-1 なら terrain-1（洞窟なし）、terrain-2 なら terrain-2。
/// それ以外（名前なし・flat・未知・読めない＝復旧待ち）は flat。</summary>
public static class WorldGenSelection
{
    public const string Terrain1 = "terrain-1";
    public const string Terrain2 = "terrain-2";

    public static string Choose(WorldInfoLoadResult load) => load.Status switch
    {
        WorldInfoLoadStatus.Missing => Terrain2,
        WorldInfoLoadStatus.Ok when load.Info?.Generator == Terrain1 => Terrain1,
        WorldInfoLoadStatus.Ok when load.Info?.Generator == Terrain2 => Terrain2,
        _ => WorldGeneratorNames.Flat,
    };
}
