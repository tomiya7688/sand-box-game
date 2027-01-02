namespace SandBox.Core;

/// <summary>時間の進みの規則。デスクトップ（Godot）とブラウザが同じ規則を使う（#532）。</summary>
public static class GameProgress
{
    /// <summary>delta 秒進める。進んだティックごとに、数値の変化・死亡後の復帰カウント・日の時刻を 1 回ずつ進める。</summary>
    public static void Advance(TickScheduler ticks, double delta, PlayerState? player, DayCycle day)
    {
        var before = ticks.TickCount;
        ticks.Advance(delta);
        for (var t = before; t < ticks.TickCount; t++)
        {
            player?.AdvanceStatTicks(1);
            player?.TickRespawn();
            day.Advance(1);
        }
    }
}
