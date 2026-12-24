using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class MaterialCountTests
{
    private static (World World, BlockRegistry Blocks) Setup()
    {
        var (blocks, behaviors, _) = StructureTestKit.LoadRealMods();
        var (world, _) = StructureTestKit.NewWorld(blocks, behaviors, (0, 0));
        return (world, blocks);
    }

    [Fact]
    public void Count_EmptyBox_GivesEmptyList()
    {
        var (w, _) = Setup();
        var r = MaterialCount.Count(w, new WorldPos(1, 5, 1), new WorldPos(3, 6, 3));
        Assert.Equal(MaterialReason.Ok, r.Reason);
        Assert.Equal(0, r.Total);
        Assert.Empty(r.Entries);
    }

    [Fact]
    public void Count_DifferentBlocks_CountedPerId()
    {
        var (w, b) = Setup();
        var stone = b.IdOf("base:stone");
        var brick = b.IdOf("base:brick");
        w.SetBlock(new WorldPos(2, 5, 2), stone);
        w.SetBlock(new WorldPos(3, 5, 2), stone);
        w.SetBlock(new WorldPos(4, 5, 2), stone);
        w.SetBlock(new WorldPos(2, 5, 3), brick);
        w.SetBlock(new WorldPos(3, 5, 3), brick);

        var r = MaterialCount.Count(w, new WorldPos(2, 5, 2), new WorldPos(4, 5, 3));

        Assert.Equal(MaterialReason.Ok, r.Reason);
        Assert.Equal(5, r.Total);
        Assert.Equal(
            new[] { new MaterialEntry("base:stone", 3), new MaterialEntry("base:brick", 2) },
            r.Entries);
    }

    [Fact]
    public void Count_ExcludesAir()
    {
        var (w, b) = Setup();
        w.SetBlock(new WorldPos(2, 5, 2), b.IdOf("base:stone"));

        var r = MaterialCount.Count(w, new WorldPos(1, 5, 1), new WorldPos(3, 5, 3));

        Assert.Equal(MaterialReason.Ok, r.Reason);
        Assert.Equal(1, r.Total);
        Assert.Single(r.Entries);
        Assert.Equal(new MaterialEntry("base:stone", 1), r.Entries[0]);
        Assert.DoesNotContain(r.Entries, e => e.Block == "base:air");
    }

    [Fact]
    public void Count_VolumeOverFillLimit_Refused()
    {
        var (w, _) = Setup();
        // 32 × 16 × 65 = 33280 セル。FillLimits.MaxVolume（32768）を超える。
        var r = MaterialCount.Count(w, new WorldPos(0, 0, 0), new WorldPos(31, 15, 64));
        Assert.Equal(MaterialReason.TooLarge, r.Reason);
        Assert.Equal(0, r.Total);
        Assert.Empty(r.Entries);
    }
}
