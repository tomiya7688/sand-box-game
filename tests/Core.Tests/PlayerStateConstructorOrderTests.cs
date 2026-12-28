using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>
/// PlayerState の主コンストラクタは計画どおりの順序（worldSpawn, inventory, statDefs, savedStats, bedSpawn）。
/// 古い health / hunger の構築子は委譲で残す（判断: 2026-12-28 の差し戻しレビュー）。
/// </summary>
public class PlayerStateConstructorOrderTests
{
    private static StatRegistry TestDefs()
    {
        var defs = new StatRegistry();
        defs.Register(new StatDefinition("t:hp", "体力", 0, 20, 20, Array.Empty<StatChange>(), 60));
        defs.Register(new StatDefinition("t:food", "空腹", 0, 20, 20, Array.Empty<StatChange>(), null));
        return defs;
    }

    [Fact]
    public void PlanSignature_UsesStatDefaultsInPlanOrder()
    {
        var spawn = new WorldPos(8, 70, 8);
        IReadOnlyDictionary<string, int>? inventory = null;
        IReadOnlyDictionary<string, int>? savedStats = null;
        WorldPos? bedSpawn = null;

        var player = new PlayerState(spawn, inventory, TestDefs(), savedStats, bedSpawn);

        Assert.Equal(20, player.Stat("t:hp"));
        Assert.Equal(20, player.Stat("t:food"));
        Assert.Equal(spawn, player.WorldSpawn);
    }
}
