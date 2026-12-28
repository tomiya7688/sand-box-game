using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>
/// 汎用の数値（stat）の定義と、PlayerState への保存。テスト用の定義は t:hp（0〜20、初期 20、RespawnAfter 60）と t:food（0〜20、初期 20）。
/// 古い体力・空腹の API（Health など）は、ライブの呼び出し元が使うので残している（Task 3/4 で削除）。
/// </summary>
public class PlayerStatTests
{
    private static StatRegistry TestDefs()
    {
        var defs = new StatRegistry();
        defs.Register(new StatDefinition("t:hp", "体力", 0, 20, 20, Array.Empty<StatChange>(), 60));
        defs.Register(new StatDefinition("t:food", "空腹", 0, 20, 20, Array.Empty<StatChange>(), null));
        return defs;
    }

    private static readonly WorldPos Spawn = new(8, 70, 8);

    [Fact]
    public void NewPlayer_UsesInitialValues()
    {
        var player = new PlayerState(Spawn, statDefs: TestDefs());

        Assert.Equal(20, player.Stat("t:hp"));
        Assert.Equal(20, player.Stat("t:food"));
    }

    [Fact]
    public void SavedStats_AreClampedAndUnknownKept()
    {
        var saved = new Dictionary<string, int> { ["t:hp"] = 99, ["t:food"] = -5, ["t:gone"] = 7 };
        var player = new PlayerState(Spawn, statDefs: TestDefs(), savedStats: saved);

        Assert.Equal(20, player.Stat("t:hp"));
        Assert.Equal(0, player.Stat("t:food"));
        Assert.Equal(7, player.Stat("t:gone"));
    }

    [Fact]
    public void AddStat_ClampsToRange()
    {
        var player = new PlayerState(Spawn, statDefs: TestDefs());

        player.AddStat("t:food", -30);
        Assert.Equal(0, player.Stat("t:food"));

        player.AddStat("t:food", 99);
        Assert.Equal(20, player.Stat("t:food"));
    }

    [Fact]
    public void AddStat_UnknownId_IsIgnored()
    {
        var player = new PlayerState(Spawn, statDefs: TestDefs());

        player.AddStat("t:none", 1);

        Assert.False(player.Stats.ContainsKey("t:none"));
    }

    [Fact]
    public void AddStat_WhileDead_IsIgnored()
    {
        var player = new PlayerState(Spawn, statDefs: TestDefs());

        player.AddStat("t:hp", -20);
        Assert.True(player.IsDead);

        player.AddStat("t:hp", 5);
        Assert.Equal(0, player.Stat("t:hp"));

        player.AddStat("t:food", 5);
        Assert.Equal(20, player.Stat("t:food"));
    }

    [Fact]
    public void Respawn_ResetsStatsKeepsInventory()
    {
        var inventory = new Dictionary<string, int> { ["base:stone_item"] = 3 };
        var player = new PlayerState(Spawn, inventory, statDefs: TestDefs());
        player.AddStat("t:hp", -20);
        player.AddStat("t:food", -10);
        player.Position = new WorldPos(100, 40, -30);

        player.Respawn();

        Assert.Equal(20, player.Stat("t:hp"));
        Assert.Equal(20, player.Stat("t:food"));
        Assert.Equal(3, player.Count("base:stone_item"));
        Assert.Equal(player.RespawnPosition, player.Position);
        Assert.False(player.IsDead);
    }

    [Fact]
    public void RespawnPosition_PrefersBedSpawn()
    {
        var player = new PlayerState(Spawn, statDefs: TestDefs());
        Assert.Equal(Spawn, player.RespawnPosition);

        var bed = new WorldPos(3, 10, 4);
        player.SetBedSpawn(bed);

        Assert.Equal(bed, player.BedSpawn);
        Assert.Equal(bed, player.RespawnPosition);
        Assert.Equal(Spawn, player.WorldSpawn);
    }

    [Fact]
    public void NoStatDefinitions_IsNotDead()
    {
        var player = new PlayerState(Spawn);

        Assert.False(player.IsDead);
        player.Respawn();
        Assert.False(player.IsDead);
    }
}
