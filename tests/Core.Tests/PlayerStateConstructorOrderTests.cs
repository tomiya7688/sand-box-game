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
        // 初期値 10 は最大 20 と違う値にして、「丸めた値」と「初期値」を区別できるようにする。
        defs.Register(new StatDefinition("t:food", "空腹", 0, 20, 10, Array.Empty<StatChange>(), null));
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
        Assert.Equal(10, player.Stat("t:food"));
        Assert.Equal(spawn, player.WorldSpawn);
        Assert.Null(player.BedSpawn);
    }

    [Fact]
    public void PlanSignature_EachArgumentLandsInItsOwnSlot()
    {
        // inventory と savedStats は同じ型なので、入れ替えてもコンパイルは通る。値の中身で区別する。
        var spawn = new WorldPos(8, 70, 8);
        var bed = new WorldPos(3, 65, -4);
        var inventory = new Dictionary<string, int> { ["item:bread"] = 3 };
        var savedStats = new Dictionary<string, int> { ["t:food"] = 999 };

        var player = new PlayerState(spawn, inventory, TestDefs(), savedStats, bed);

        // inventory の値は個数としてそのまま読める（savedStats 側に入ると読めない）。
        Assert.Equal(3, player.Inventory["item:bread"]);
        Assert.False(player.Inventory.ContainsKey("t:food"));

        // savedStats の値は定義の最大 20 に丸められて読める（初期値 10 ではない）。
        Assert.Equal(20, player.Stat("t:food"));
        Assert.False(player.Stats.ContainsKey("item:bread"));

        // bedSpawn は非 null のとき、そのまま BedSpawn として読める。
        Assert.Equal(bed, player.BedSpawn);
        Assert.Equal(spawn, player.WorldSpawn);
    }
}
