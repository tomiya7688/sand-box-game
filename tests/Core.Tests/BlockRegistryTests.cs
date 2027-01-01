using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class BlockRegistryTests
{
    [Fact]
    public void AirIsAlwaysIdZero()
    {
        var reg = new BlockRegistry();
        Assert.Equal((ushort)0, reg.IdOf("base:air"));
        Assert.False(reg.Get(0).IsOpaque);
    }

    // #151: 範囲外の ID は air を黙って返さず、ItemRegistry と同じく ID を名指しした例外にする
    [Fact]
    public void Get_out_of_range_id_throws_and_names_the_id_parameter()
    {
        var reg = new BlockRegistry();
        var ex = Assert.Throws<ArgumentOutOfRangeException>(() => reg.Get(999));
        Assert.Equal("id", ex.ParamName);
    }

    [Fact]
    public void Get_first_id_past_the_end_throws()
    {
        var reg = new BlockRegistry();
        reg.Register(new BlockDefinition("base:stone", true, new Color32(128, 128, 128)));
        Assert.Throws<ArgumentOutOfRangeException>(() => reg.Get((ushort)reg.Count));
    }

    [Fact]
    public void RegisterDuplicateName_Throws()
    {
        var reg = new BlockRegistry();
        reg.Register(new BlockDefinition("base:stone", true, new Color32(128, 128, 128)));
        Assert.Throws<InvalidOperationException>(() =>
            reg.Register(new BlockDefinition("base:stone", true, new Color32(0, 0, 0))));
    }

    [Fact]
    public void TryIdOf_UnknownName_ReturnsFalse()
    {
        var reg = new BlockRegistry();
        Assert.False(reg.TryIdOf("base:unknown", out _));
    }

    [Fact]
    public void IdOf_UnknownName_Throws()
    {
        var reg = new BlockRegistry();
        Assert.Throws<InvalidOperationException>(() => reg.IdOf("base:unknown"));
    }

    [Fact]
    public void Register_AssignsIdsInOrderFromOne()
    {
        var reg = new BlockRegistry();
        var a = reg.Register(new BlockDefinition("base:a", true, new Color32(1, 2, 3)));
        var b = reg.Register(new BlockDefinition("base:b", true, new Color32(4, 5, 6)));
        Assert.Equal((ushort)1, a);
        Assert.Equal((ushort)2, b);
        Assert.Equal("base:b", reg.Get(b).Name);
    }

    [Fact]
    public void Register_OverflowPastMaxId_Throws()
    {
        var reg = new BlockRegistry();
        // 0 は air で使用済み。残りの ID を使い切る。
        for (int i = 1; i <= ushort.MaxValue; i++)
            reg.Register(new BlockDefinition("t:" + i, true, new Color32(0, 0, 0)));
        Assert.Throws<InvalidOperationException>(() =>
            reg.Register(new BlockDefinition("t:over", true, new Color32(0, 0, 0))));
    }
}
