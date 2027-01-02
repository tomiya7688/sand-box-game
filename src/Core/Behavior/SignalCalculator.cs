namespace SandBox.Core;

/// <summary>隣接ブロックからの受信信号を求める。</summary>
public static class SignalCalculator
{
    /// <summary>信号の最小値。</summary>
    public const int MinSignal = 0;

    /// <summary>信号の最大値。</summary>
    public const int MaxSignal = 15;

    /// <summary>
    /// 隣接 6 面（自分は含まない）の出力信号の最大値を返す。
    /// 隣が未読み込みチャンク、または高さ範囲外なら 0 とみなす。
    /// </summary>
    public static int ReceivedAt(World world, WorldPos pos, Func<WorldPos, int> emittedAt)
    {
        int max = 0;
        max = Math.Max(max, EmittedIfLoaded(world, pos with { X = pos.X + 1 }, emittedAt));
        max = Math.Max(max, EmittedIfLoaded(world, pos with { X = pos.X - 1 }, emittedAt));
        max = Math.Max(max, EmittedIfLoaded(world, pos with { Y = pos.Y + 1 }, emittedAt));
        max = Math.Max(max, EmittedIfLoaded(world, pos with { Y = pos.Y - 1 }, emittedAt));
        max = Math.Max(max, EmittedIfLoaded(world, pos with { Z = pos.Z + 1 }, emittedAt));
        max = Math.Max(max, EmittedIfLoaded(world, pos with { Z = pos.Z - 1 }, emittedAt));
        return max;
    }

    private static int EmittedIfLoaded(World world, WorldPos p, Func<WorldPos, int> emittedAt)
    {
        if (p.Y < 0 || p.Y >= Chunk.Height) return 0;
        if (world.GetChunk(p.Chunk) is null) return 0;
        // 範囲外の値は 0〜15 に丸める（エンジンは範囲外の値を受け付けない）
        return Math.Clamp(emittedAt(p), MinSignal, MaxSignal);
    }
}
