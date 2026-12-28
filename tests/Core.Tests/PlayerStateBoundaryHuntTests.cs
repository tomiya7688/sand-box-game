using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>
/// PlayerState の境界値のうち、current origin/main で失敗するものだけを残す。
/// 期待は「未知の数値 ID は分かるエラーで拒否する」「数値の死亡からも復帰する」。
/// </summary>
public class PlayerStateBoundaryHuntTests
{
    private static readonly WorldPos Spawn = new(8, 70, 8);

    private static StatRegistry DepletionDefs()
    {
        var defs = new StatRegistry();
        // 0 で倒れて 5 tick 後に戻る数値。
        defs.Register(new StatDefinition("t:air", "空気", 0, 10, 10, Array.Empty<StatChange>(), 5));
        return defs;
    }

    [Fact]
    public void AddStat_UnknownId_ThrowsClearError()
    {
        var player = new PlayerState(Spawn, statDefs: DepletionDefs());

        var ex = Assert.ThrowsAny<ArgumentException>(() => player.AddStat("t:unknown", -1));

        Assert.Contains("t:unknown", ex.Message);
    }

    [Fact]
    public void Stat_UnknownId_ThrowsClearError()
    {
        var player = new PlayerState(Spawn, statDefs: DepletionDefs());

        var ex = Assert.ThrowsAny<ArgumentException>(() => player.Stat("t:unknown"));

        Assert.Contains("t:unknown", ex.Message);
    }

    [Fact]
    public void StatDepletionDeath_RespawnsAfterRespawnAfterTicks()
    {
        var player = new PlayerState(Spawn, statDefs: DepletionDefs());

        player.AddStat("t:air", -10);
        Assert.True(player.IsDead);

        for (var i = 0; i < 5; i++)
        {
            player.TickRespawn();
        }

        Assert.False(player.IsDead);
        Assert.Equal(10, player.Stat("t:air"));
    }
}
