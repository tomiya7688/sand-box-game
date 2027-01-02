namespace SandBox.Core;

/// <summary>左クリック・右クリックで行うこと。</summary>
public enum BlockEditKind
{
    None,
    /// <summary>何もせず、理由（Message）を出す。</summary>
    Message,
    /// <summary>ブロックを操作する（ドアの開閉など）。</summary>
    Interact,
    /// <summary>容器の中身を出し入れする。</summary>
    Container,
    /// <summary>Id を Facing で置く。</summary>
    Place,
    /// <summary>壊す。</summary>
    Break,
}

public readonly record struct BlockEdit(BlockEditKind Kind, WorldPos Pos = default, ushort Id = 0,
    Facing Facing = Facing.North, int Capacity = 0, string? Message = null);

/// <summary>
/// 左クリック（壊す）・右クリック（操作か設置）で何をするかの規則。デスクトップ（Godot）とブラウザが同じ規則を使う（#532）。
/// 世界は変えない。呼ぶ側が結果に従って SetBlock や Interact を行う。
/// </summary>
public static class BlockEditRules
{
    /// <param name="place">右クリックなら true、左クリックなら false。</param>
    /// <param name="hit">視線の先（何も当たらなければ null）。</param>
    /// <param name="selected">選んでいる設置ブロック。未選択なら null。</param>
    /// <param name="heldItem">持っているアイテム（interact_items の判定に使う）。</param>
    /// <param name="sneaking">しゃがみ中は、操作できるブロックの上でも設置する（#482）。</param>
    /// <param name="eye">目の位置。</param>
    /// <param name="look">視線の方向。置くブロックの向きを決める。</param>
    /// <param name="hidden">表示していないマス（断面）。そこには置かない。</param>
    public static BlockEdit Decide(bool place, World world, BehaviorEngine? engine, RayHit? hit, ushort? selected,
        ushort? heldItem, bool sneaking, Vec3 eye, Vec3 look, Func<WorldPos, bool>? hidden = null)
    {
        if (hit is not { } h) return default;

        // 行動定義が interact を宣言したブロックへの右クリックは設置ではなく操作（Interact）にする
        if (place && !sneaking && engine is not null && engine.AcceptsInteract(world.GetBlock(h.Block), heldItem))
        {
            // 容器（チェストなど）は右クリックで中身を 1 個出し入れする（#69）。それ以外は行動の操作
            if (world.ContainerCapacityAt(h.Block) is { } capacity)
                return new BlockEdit(BlockEditKind.Container, h.Block, Capacity: capacity);
            // 動作の対象外（有効集合に無い）のブロックは Interact が何もしないので、理由を出す（#108）
            return engine.IsActiveAt(h.Block)
                ? new BlockEdit(BlockEditKind.Interact, h.Block)
                : Say("この動きブロックは今は操作できません（動作の対象外）");
        }

        if (!place)
        {
            var at = h.Block;
            // 未読み込みチャンクや高さ範囲外への SetBlock は例外になるため、事前に確認する
            if (at.Y < 0 || at.Y >= Chunk.Height || world.GetChunk(at.Chunk) is null) return default;
            // 世界の底は壊せない。記録に残さず、理由だけを出す（保存の案内は呼ぶ側が出す）
            if (world.IsFloorLocked(at)) return Say("世界の底は壊せません");
            // 壊せないブロック（unbreakable）は記録に残さず、理由だけを出す
            if (world.IsUnbreakable(at)) return Say("このブロックは壊せません");
            return new BlockEdit(BlockEditKind.Break, at);
        }

        // 視点がブロック内（Adjacent == Block）の場合と、隠れた段には置かない。理由を一言出す（#101）
        if (h.Adjacent == h.Block || hidden?.Invoke(h.Adjacent) == true)
            return Say("ここには置けません（視点がブロックの中にあります）");
        // 設置ブロック未決定（初期値の登録なし）のときは置かない（空気を置かないため）
        if (selected is not { } id) return Say(InitialBlockChoice.NoSelectionNotice);
        // 予告と同じ規則（空気のマスだけ、範囲内、読み込み済み、自分の体と重ならない）
        var facing = FacingMath.FromLook(look.X, look.Z);
        if (SinglePlacement.Refusal(world, h.Adjacent, PlayerMotion.Body(eye), id, facing) is { } refusal)
            return Say($"置けません: {refusal}");
        return new BlockEdit(BlockEditKind.Place, h.Adjacent, id, facing);
    }

    private static BlockEdit Say(string message) => new(BlockEditKind.Message, Message: message);
}
