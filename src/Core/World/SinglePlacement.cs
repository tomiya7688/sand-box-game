namespace SandBox.Core;

/// <summary>
/// 単体ブロックを 1 マスに置けるかの判定。予告（赤・緑）と設置（右クリック）が同じ規則を使う。Godot 非依存。
/// 規則: 高さの範囲内で、チャンクが読込済みで、そのマスが空気（World.SetBlock で上書きできるのは空気だけ）。
/// 水や形のないガラスも空気ではないので置けない。構造物の置き方（StructurePlacer）と同じ「空気だけ」の規則。
/// </summary>
public static class SinglePlacement
{
    public static bool CanPlace(World world, WorldPos target)
    {
        if (target.Y < 0 || target.Y >= Chunk.Height) return false;
        if (world.GetChunk(target.Chunk) is not { ReadOnly: false }) return false;
        return world.GetBlock(target) == PlaceableSlots.AirId;
    }
}
