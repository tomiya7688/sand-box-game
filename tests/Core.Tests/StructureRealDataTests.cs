using SandBox.Core;
using ModCheck;
using Xunit;

namespace Core.Tests;

/// <summary>実 mods/ の見本（base:cottage）と visual-check の台本を調べる。</summary>
public class StructureRealDataTests
{
    private static readonly WorldPos Origin90 = new(8, 9, 9);

    private static (World World, BlockRegistry Blocks, StructureLibrary Structures, LoadReport Report) Setup()
    {
        var (blocks, behaviors, structures, report) = StructureTestKit.LoadRealModsWithStructures();
        var (world, _) = StructureTestKit.NewWorld(blocks, behaviors, (0, 0));
        return (world, blocks, structures, report);
    }

    private static string BlockAt(World w, BlockRegistry blocks, WorldPos p) => blocks.Get(w.GetBlock(p)).Name;

    private static StructureTemplate Cottage(StructureLibrary lib)
    {
        Assert.True(lib.TryGet("base:cottage", out var e));
        return e.Template;
    }

    [Fact]
    public void RealMods_StructuresLoadWithoutWarnings()
    {
        var (_, _, _, report) = StructureTestKit.LoadRealModsWithStructures();
        Assert.Empty(report.Warnings);
    }

    [Fact]
    public void RealMods_CottageEntryIsBaseCottage()
    {
        var (_, _, lib, _) = StructureTestKit.LoadRealModsWithStructures();
        Assert.True(lib.TryGet("base:cottage", out var e));
        Assert.Equal(8, e.Template.Cells.Count);
        Assert.Equal(new StructureSize(4, 2, 3), e.Template.Size);
        Assert.True(e.IsReadOnly);
    }

    [Fact]
    public void RealMods_CottagePlacesAtOriginUnrotated()
    {
        var (w, blocks, lib, _) = Setup();
        var r = StructurePlacer.Place(w, Cottage(lib), 0, new WorldPos(4, 9, 4));
        Assert.Equal(8, r.PlacedCount);
        Assert.Equal("base:stone", BlockAt(w, blocks, new WorldPos(4, 9, 4)));
        Assert.Equal("base:stone", BlockAt(w, blocks, new WorldPos(7, 9, 4)));
        Assert.Equal("base:stairs", BlockAt(w, blocks, new WorldPos(7, 10, 4)));
        Assert.Equal(Facing.South, w.GetFacing(new WorldPos(7, 10, 4)));
        Assert.Equal("base:glass_pane", BlockAt(w, blocks, new WorldPos(4, 10, 5)));
    }

    [Fact]
    public void RealMods_CottageRotated90_SnapsMinCornerToOrigin()
    {
        var (w, blocks, lib, _) = Setup();
        var r = StructurePlacer.Place(w, Cottage(lib), 1, Origin90);
        Assert.Equal(8, r.PlacedCount);
        var expected = new (WorldPos P, string B)[]
        {
            (new WorldPos(10, 9, 9), "base:stone"),
            (new WorldPos(10, 9, 10), "base:stone"),
            (new WorldPos(10, 9, 11), "base:stone"),
            (new WorldPos(10, 9, 12), "base:stone"),
            (new WorldPos(8, 9, 9), "base:stone"),
            (new WorldPos(8, 9, 12), "base:stone"),
            (new WorldPos(10, 10, 12), "base:stairs"),
            (new WorldPos(9, 10, 9), "base:glass_pane"),
        };
        foreach (var (p, b) in expected) Assert.Equal(b, BlockAt(w, blocks, p));
    }

    [Fact]
    public void RealMods_CottageRotated90_StairFacesWest()
    {
        // 見本の階段は South。上から見て時計回りに 90 度回すと West（設計書: 回転 1 回で Facing が +1）。
        var (w, _, lib, _) = Setup();
        StructurePlacer.Place(w, Cottage(lib), 1, Origin90);
        Assert.Equal(Facing.West, w.GetFacing(new WorldPos(10, 10, 12)));
    }

    [Fact]
    public void RealMods_CottageBlockedByStone_RefusesWithoutChange()
    {
        var (w, blocks, lib, _) = Setup();
        var blocker = new WorldPos(10, 9, 11);
        Assert.True(blocks.TryIdOf("base:stone", out var stone));
        w.SetBlock(blocker, stone, Facing.North);

        var flagsBefore = w.LoadedChunks.ToDictionary(c => c.Pos, c => (c.MeshDirty, c.SaveDirty));

        var r = StructurePlacer.Place(w, Cottage(lib), 1, Origin90);
        Assert.Equal(PlaceReason.Blocked, r.Reason);
        Assert.Equal(0, r.PlacedCount);
        Assert.Equal("base:stone", BlockAt(w, blocks, blocker));
        foreach (var p in new[]
                 {
                     new WorldPos(10, 9, 9), new WorldPos(10, 9, 10), new WorldPos(10, 9, 12),
                     new WorldPos(8, 9, 9), new WorldPos(8, 9, 12), new WorldPos(10, 10, 12), new WorldPos(9, 10, 9),
                 })
            Assert.Equal("base:air", BlockAt(w, blocks, p));
        var flagsAfter = w.LoadedChunks.ToDictionary(c => c.Pos, c => (c.MeshDirty, c.SaveDirty));
        Assert.Equal(flagsBefore, flagsAfter);
    }

    [Theory]
    [InlineData("structure.json")]
    [InlineData("structure-refused.json")]
    public void Scenario_Structure_Parses(string file)
    {
        var path = Path.Combine(StructureTestKit.RepoRoot(), "tests", "visual", "scenarios", file);
        var scenario = ScenarioJson.Parse(File.ReadAllText(path), out var error);
        Assert.Equal("", error);
        Assert.NotNull(scenario);
    }

    [Fact]
    public void ModCheck_RealMods_ReturnsZero()
    {
        Assert.Equal(0, ModCheckRunner.Run(new[] { Path.Combine(StructureTestKit.RepoRoot(), "mods") }, new StringWriter()));
    }
}
