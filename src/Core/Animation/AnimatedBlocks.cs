namespace SandBox.Core;

/// <summary>メッシュから外して AnimatedBlockNode で描くブロック ID を決める。</summary>
public static class AnimatedBlocks
{
    /// <summary>
    /// 行動定義の全ての状態が、登録済みのアニメーションを持つブロックだけを返す。
    /// どの状態でもノードが必ず描けるブロックに限るので、メッシュから外しても消えない。
    /// 1 つでも状態にアニメーションが無い（または未登録）ブロックは含めず、通常どおりメッシュで描く。
    /// </summary>
    public static HashSet<ushort> Compute(
        IReadOnlyDictionary<ushort, BehaviorDefinition> behaviorByBlock,
        AnimationRegistry animations)
    {
        var ids = new HashSet<ushort>();
        foreach (var (blockId, def) in behaviorByBlock)
        {
            var all = def.States.Count > 0;
            foreach (var state in def.States.Values)
                if (state.Animation is not { } a || !animations.TryGet(a, out _)) { all = false; break; }
            if (all) ids.Add(blockId);
        }
        return ids;
    }
}
