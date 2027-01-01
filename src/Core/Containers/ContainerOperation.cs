namespace SandBox.Core;

/// <summary>容器の上限値。</summary>
public static class ContainerLimits
{
    /// <summary>container.capacity の上限（中身の個数の合計）。</summary>
    public const int MaxCapacity = EffectLimits.MaxItemCount;
}

/// <summary>容器の右クリックの結果。Message はその場で画面に出す一言。</summary>
public sealed record ContainerResult(bool Changed, string Message);

/// <summary>
/// 容器（チェストなど）の出し入れ。Godot に依存しない。
/// 規則（#69 の決定）: 持ち物に選んでいる物が 1 個以上あれば、それを 1 個入れる（容量内のときだけ）。
/// 持っていなければ、中身のうち名前順で先頭の物を 1 個出す。どちらも 1 回の右クリックで 1 個だけ動く。
/// </summary>
public static class ContainerOperation
{
    /// <summary>
    /// 右クリックの操作を行う。持ち物と中身は、成功したときだけ変わる（失敗なら何も変えない）。
    /// heldItem は選んでいる持ち物のアイテム名（無ければ null）。capacity は容器の定義の容量。
    /// </summary>
    public static ContainerResult Interact(ContainerStore store, WorldPos pos, int capacity, PlayerState actor, string? heldItem)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(actor);
        int total = store.Total(pos);

        if (heldItem is not null && actor.Count(heldItem) > 0)
        {
            if (total >= capacity) return new ContainerResult(false, $"チェストは満杯です（{total}/{capacity}）");
            if (!store.TryDeposit(pos, heldItem, 1, capacity))
                return new ContainerResult(false, $"入れられません: {heldItem}（同じ物の上限に達しています）");
            actor.TryTake(heldItem, 1);
            return new ContainerResult(true, $"入れた: {heldItem} 1 個（{total + 1}/{capacity}）");
        }

        var contents = store.Contents(pos);
        if (contents.Count == 0) return new ContainerResult(false, "チェストは空です");
        var item = contents.Keys.OrderBy(k => k, StringComparer.Ordinal).First();
        if (actor.Count(item) >= EffectLimits.MaxItemCount)
            return new ContainerResult(false, $"持ち物が上限です: {item}");
        if (!store.TryWithdraw(pos, item, 1)) return new ContainerResult(false, "取り出せませんでした");
        actor.Add(item, 1);
        return new ContainerResult(true, $"取り出した: {item} 1 個（{total - 1}/{capacity}）");
    }

    /// <summary>
    /// 視線の先の容器に出す一言（画面の 1 行）。中身は名前順。空なら「空」と出す。
    /// </summary>
    public static string Describe(ContainerStore store, WorldPos pos, int capacity)
    {
        ArgumentNullException.ThrowIfNull(store);
        var total = store.Total(pos);
        var head = $"チェスト {total}/{capacity}";
        if (total == 0) return $"{head}（空）: 右クリックで持ち物を 1 個入れる";
        var parts = store.Contents(pos).OrderBy(kv => kv.Key, StringComparer.Ordinal).Select(kv => $"{kv.Key} × {kv.Value}");
        return $"{head}: {string.Join("、", parts)}（右クリックで入れる／持ち物が無ければ出す）";
    }
}
