using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>#532: 時間の進み（ティック・数値の変化・復帰・日の進み）は Core が持ち、Godot 版とブラウザ版が共用する。</summary>
public class GameProgressTests
{
    [Fact]
    public void Advance_RunsStatsRespawnAndDayOncePerTick()
    {
        var blocks = new BlockRegistry();
        var ticks = new TickScheduler(new World(blocks), blocks);
        var player = new PlayerState(new WorldPos(0, 0, 0));
        var day = new DayCycle(100);
        player.ReduceHealth(player.Health);

        GameProgress.Advance(ticks, 0.1, player, day);

        Assert.Equal(2, ticks.TickCount);
        Assert.Equal(102, day.TimeOfDay);
        Assert.Equal(PlayerState.RespawnDelayTicks - 2, player.RespawnCountdown);
    }
}
