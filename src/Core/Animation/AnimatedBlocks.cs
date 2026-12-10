namespace SandBox.Core;

/// <summary>メッシュから外して AnimatedBlockNode で描くブロック ID を決める。</summary>
public static class AnimatedBlocks
{
    /// <summary>
    /// いずれかの状態に、登録済みのアニメーションを持つブロックを返す。
    /// これらはメッシュから外し、常に AnimatedBlockNode で描く（アニメーションの無い状態では最後の姿勢を保つ）。
    /// どの状態にも使えるアニメーションが無いブロックは含めず、通常どおりメッシュで描く。
    /// </summary>
    public static HashSet<ushort> Compute(
        IReadOnlyDictionary<ushort, BehaviorDefinition> behaviorByBlock,
        AnimationRegistry animations)
    {
        var ids = new HashSet<ushort>();
        foreach (var (blockId, def) in behaviorByBlock)
        {
            foreach (var state in def.States.Values)
                if (state.Animation is { } a && animations.TryGet(a, out _)) { ids.Add(blockId); break; }
        }
        return ids;
    }
}
