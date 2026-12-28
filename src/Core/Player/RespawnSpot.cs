namespace SandBox.Core;

/// <summary>復帰位置の解決（Issue #492）。復帰位置が固体の中などのとき、立てる場所を選ぶ。</summary>
public static class RespawnSpot
{
    /// <summary>仮の実装（テストを先に赤くするための仮置き）。</summary>
    public static WorldPos? Resolve(World world, WorldPos p) => p;
}
