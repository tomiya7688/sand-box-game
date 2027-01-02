namespace SandBox.Core;

/// <summary>
/// 単体ブロックを 1 マスに置けるかの判定。予告（赤・緑）と設置（右クリック）が同じ規則を使う。Godot 非依存。
/// 規則: 高さの範囲内で、チャンクが読み込み済みで、そのマスが空気（World.SetBlock で上書きできるのは空気だけ）。
/// 水や形のないガラスも空気ではないので置けない。body と block を渡すと、自分の体と重なる置き方も断る（#283）。構造物の置き方（StructurePlacer）と同じ「空気だけ」の規則。
/// </summary>
public static class SinglePlacement
{
    public static bool CanPlace(World world, WorldPos target, Aabb? body = null, ushort block = 0, Facing facing = Facing.North) =>
        Refusal(world, target, body, block, facing) is null;

    /// <summary>
    /// 置けない理由（画面に出す一文）。置けるなら null。CanPlace と同じ順に調べるので、両者は必ず一致する。
    /// </summary>
    public static string? Refusal(World world, WorldPos target, Aabb? body = null, ushort block = 0, Facing facing = Facing.North)
    {
        if (target.Y < 0 || target.Y >= Chunk.Height)
            return $"高さの範囲の外です（置けるのは高さ 0〜{Chunk.Height - 1}）";
        var chunk = world.GetChunk(target.Chunk);
        if (chunk is null) return "そこはまだ読み込まれていません（チャンクの端）";
        if (chunk.ReadOnly) return "そこは読み取り専用のため置けません";
        if (world.GetBlock(target) != PlaceableSlots.AirId) return "そこには既にブロックがあります";
        if (body is { } b && new BlockCollision(world).Overlaps(b, target, block, facing)) return "自分の体と重なるので置けません";
        return null;
    }
}
